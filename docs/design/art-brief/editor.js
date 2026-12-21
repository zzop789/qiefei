/* Editor only. The portable handoff has no database or project editor code. */
(() => {
  "use strict";
  const $ = id => document.getElementById(id);
  const P = JSON.parse($("project").textContent);
  if (window!==window.top && location.hash==="#qf-check-revision") {
    window.parent.postMessage({qfBriefRelease:P.release},"*");
    return;
  }
  const B = createBrief(P);
  const {esc,icon,message,copy,download} = Sheet;
  const jobs = new Map();
  const archives = new Map();
  let catalog;
  const v = () => B.current(job);
  const f = () => v().fields;
  const lessonsFor = fields=>B.lessons([...jobs.values(),...archives.values()],fields);
  const ver = n => "v"+B.pad(n);
  let job, doc, db, activeTab = "creative", lastReviewDoc, writes=0;
  const now = () => new Date().toLocaleTimeString("zh-CN",{hour:"2-digit",minute:"2-digit",second:"2-digit",hour12:false});
  const options = map=>Object.entries(map).map(([k,value])=>`<option value="${esc(k)}">${esc(value)}</option>`).join("");
  const button = (name,label,id="",cls="")=>`<button class="${cls}" ${id?`id="${id}"`:""}>${icon(name,16)}${label}</button>`;

  function idForNewOrder() {
    const d = new Date();
    const date = [d.getFullYear()%100,d.getMonth()+1,d.getDate()].map(B.pad).join("");
    let id;
    do {
      const nonce = Array.from(crypto.getRandomValues(new Uint8Array(3)),x=>x.toString(16).padStart(2,"0")).join("").toUpperCase();
      id = "QF-"+date+"-"+nonce;
    } while(jobs.has(id) || archives.has(id));
    return id;
  }

  // One IndexedDB record per order. Writes happen on edit, not on unload or on a network service.
  function storage(text,warn=false) {
    $("storage").textContent = text;
    $("storage").classList.toggle("error-text",warn);
  }
  function unavailable() { storage("自动保存不可用，请用“备份 JSON”保留需求。",true); }
  // Hiding a reminder is local to this precise set of project facts. Never change the order.
  function reminderKey(raw) {
    const version=Array.isArray(raw.versions)?raw.versions.at(-1):null;
    const facts=version?.fields && B.roleOf(version.fields.role)?B.basis(version.fields):null;
    return JSON.stringify([raw.updated,raw.standard,P.stamp,B.impact(raw),facts]);
  }
  function pending(raw) {
    try {return localStorage.getItem("qf-brief-noted-"+raw.id)!==reminderKey(raw);}
    catch {return true;}
  }
  function refreshReminders() {
    const count=[...archives.values()].filter(pending).length;
    $("affected").hidden=!count;
    $("affected-text").textContent=count+" 份旧需求需要复核，原单和回执已保留。";
    $("check-affected").onclick=()=>showLibrary(true);
  }
  async function openLibrary() {
    db=await new Promise((resolve,reject)=>{
      const open = indexedDB.open("qiefei-art-brief",1);
      open.onupgradeneeded=()=>open.result.createObjectStore("orders",{keyPath:"id"});
      open.onsuccess=()=>resolve(open.result);
      open.onerror=()=>reject(open.error);
      open.onblocked=()=>reject(new Error("存储被占用"));
    });
    const records = await new Promise((resolve,reject)=>{
      const req=db.transaction("orders").objectStore("orders").getAll();
      req.onsuccess=()=>resolve(req.result);req.onerror=()=>reject(req.error);
    });
    for (const data of records) {
      try {const item = B.unpack(data); jobs.set(item.id,item);}
      catch {
        if (data?.schema===B.schema && /^QF-[0-9]{6}-[A-Z0-9]{6}$/.test(data.id)) archives.set(data.id,data);
      }
    }
    refreshReminders();
    storage("仅保存在当前浏览器");
  }

  function save() {
    job.updated=Date.now();
    jobs.set(job.id,job);
    if (!db) return unavailable();
    try {
      const ticket=++writes;
      const tx=db.transaction("orders","readwrite");
      tx.objectStore("orders").put(B.pack(job));
      storage("正在保存…");
      tx.oncomplete=()=>{if (ticket===writes) storage("已保存到此浏览器 · "+now());};
      tx.onabort=tx.onerror=unavailable;
    } catch { unavailable(); }
  }

  function newest() { return [...jobs.values()].sort((a,b)=>b.updated-a.updated); }
  function startNew(fields,write=true) {
    job = B.fresh(idForNewOrder(),fields);
    v().lessons=lessonsFor(fields);
    if (write) save();
    showOrder();
  }
  function switchOrder(item) {
    job=item; closeModal(); showOrder();
  }
  function showOrder() {
    lastReviewDoc=null;
    $("visual").open=!!f().images.length;
    $("motion-fold").open=$("socket-fold").open=false;
    updateForm();
    go("creative",false);
    window.scrollTo(0,0);
  }
  function ensureEditable() {
    if (v().issued || v().reports.length) {
      const prev=job.versions.length;
      B.next(job);
      message("已保留 "+ver(prev)+"，现在编辑 "+ver(prev+1)+"。");
    }
    v().automatic=false;
  }
  function markIssued() {
    if (!v().issued) {v().issued=true;save();updateHeader();}
  }

  function go(name,scroll=true) {
    activeTab=name;
    updateHeader();
    for (const tab of document.querySelectorAll("[data-tab]")) {
      $(tab.dataset.tab).hidden = tab.dataset.tab!==name;
      tab.setAttribute("aria-pressed",String(tab.dataset.tab===name));
    }
    if (name==="revision" && lastReviewDoc!==doc.form.digest) renderRevision();
    if (scroll) document.querySelector(".editor").scrollIntoView({block:"start"});
  }
  function showModal(title,html,wide=false,actions="") {
    $("modal-title").textContent=title;
    $("modal-body").innerHTML=html;
    $("modal").classList.toggle("wide",wide);
    $("modal-actions").innerHTML=actions;
    if (!$("modal").open) $("modal").showModal();
    $("modal-body").scrollTop=0;
  }
  function closeModal() { $("modal").close(); }
  function readBoth(packet=doc) {
    showModal("两份全文",`<div class="reader">${Sheet.full(packet)}</div>`,true,
      `<button data-jump="human-sheet">美术需求</button><button data-jump="ai-sheet">AI 提示词</button>`+
      (packet.errors.length?"":button("save","导出 HTML","export-view","primary")));
    for (const el of $("modal-body").querySelectorAll("[data-sheet]")) {
      el.disabled=!!packet.errors.length;
      el.onclick=()=>deliver(el.dataset.sheet,packet);
    }
    Sheet.setupReferenceView($("modal-body"));
    for (const el of document.querySelectorAll("[data-jump]")) el.onclick=()=>$(el.dataset.jump).scrollIntoView({block:"start"});
    if ($("export-view")) $("export-view").onclick=()=>deliver("html",packet);
  }
  function deliver(format,packet=doc) {
    if (packet.errors.length) return focusError(packet.errors[0]);
    if (format==="html") download(packet.name+".html","text/html",Sheet.portable(packet));
    if (format==="markdown") download(packet.name+".md","text/markdown",B.pairedMarkdown(packet));
    if (format==="ai" || format==="human") copy(packet[format],(format==="ai"?"完整 AI 提示词":"美术需求单")+(packet.images.length?"，请同时附上参考图":""));
    if (packet.form.digest===doc.form.digest) markIssued();
    if (format==="html" || format==="markdown") message("已生成两份同版内容，请在下载目录查看。");
  }
  function backup(item=job) {
    download(item.id+"-"+ver(item.versions.length)+"-draft.json","application/json",JSON.stringify(B.pack(item),null,2));
    message("备份包含本单所有版本、回执和参考图。");
  }

  function initControls() {
    $("brand").innerHTML=Sheet.brand+"大飞企鹅";
    document.querySelectorAll("[data-icon]").forEach(el=>el.insertAdjacentHTML("afterbegin",icon(el.dataset.icon,17)));
    $("standard").textContent="Unity "+P.unity+" · 清单 "+P.inventory;
    catalog=createProjectPanel(P,B,{fields:f,showModal,closeModal,changeSettings,go});
    // A long brief must scroll far enough to reach export buttons even on a short screen.
    if (window.ResizeObserver) new ResizeObserver(entries=>{
      $("preview").style.setProperty("--panel-height",Math.ceil(entries[0].target.offsetHeight)+"px");
    }).observe($("preview"));
    $("roles").innerHTML=P.roles.map(role=>`<button class="role" data-role="${role.id}" aria-pressed="false" title="${role.id}">
      <span class="sprite" style="--row:${B.art[role.id].row}" aria-hidden="true"></span><span>${esc(role.name)}</span>
      <i>${icon("tick",13)}</i></button>`).join("");
    $("assetType").innerHTML=options(B.assetTypes);
    $("mode").innerHTML = options(Object.fromEntries(Object.entries(B.modes).map(([k,val])=>[k,val+" · "+k])));
    $("route").innerHTML = options(B.routes);
    $("edition").innerHTML = options(B.editions);
    $("rig").innerHTML = options({auto:"按原版核对 · 不指定新增",Pin:"Pin · 单点贴合",Aim:"Aim · 对准目标",TwoLinks:"TwoLinks · 两段弯曲",Neck:"Neck · 颈部随动"});
    $("sockets").innerHTML=Object.entries(B.socketLabels).map(([key,label])=>`<label>
      <input type="checkbox" data-socket="${key}"><span>${label}<small>${key}</small></span></label>`).join("");
    document.querySelectorAll("[data-field]").forEach(el=>{
      el.addEventListener(el.tagName==="SELECT"?"change":"input",()=>editField(el));
    });
    document.querySelectorAll("[data-role]").forEach(el=>el.onclick=()=>chooseRole(el.dataset.role));
    $("choose-actor").onclick=()=>{if (B.independent(f())) chooseRole("HeroPenguin");};
    $("choose-asset").onclick=()=>chooseRole("Standalone");
    document.querySelectorAll("[data-socket]").forEach(el=>el.onchange=()=>{
      ensureEditable();
      f().sockets=[...document.querySelectorAll("[data-socket]:checked")].map(x=>x.dataset.socket);
      modified();
    });
    document.querySelectorAll("[data-tab],[data-go]").forEach(el=>el.onclick=()=>go(el.dataset.tab||el.dataset.go));
    $("example").onclick=()=>{
      const role = f().role;
      const example=B.example(role);
      if (role==="HeroPenguin" && P.sample.available) example.images.push(sampleImage());
      startNew(example);
      message("已另建"+B.roleOf(role).name+"示例，可直接改写。");
    };
    $("suggest").onclick=()=>{
      const f0 = f();
      const suggested=B.independent(f0)?B.assetPlacement(f0):B.animated(f0)?B.art[f0.role].focus:"正、侧、背面比例与原版相符，关键轮廓清晰，无破面或缺失材质。";
      if (f0.accept.includes(suggested)) return message("这条检查点已经在验收标准中。");
      ensureEditable();
      f().accept=(f().accept.trim()+"\n"+suggested).trim().slice(0,4000);
      $("accept").value=f().accept;modified();$("accept").focus();
    };
    $("use-penguin").onclick=()=>{
      const actions=B.copy(f().actions);
      for (const [key,clip] of Object.entries(P.sample.clips)) if (actions[key]) actions[key].clip=clip;
      const images=f().images.length?f().images:[sampleImage()];
      changeSettings({route:"Blender",source:P.sample.source,mode:"Clips",actions,images});
      message("已选择标准企鹅 Blender 源文件和六个 Clips 映射。");
    };
    $("add-color").onclick=()=>{
      const code=$("color").value.toUpperCase();
      const next=[f().palette.trim(),code].filter(Boolean).join(" ");
      if (f().palette.toUpperCase().includes(code)) return message("这个色号已经在配色里了。");
      if (next.length>$("palette").maxLength) return message("配色说明已达到长度上限。",true);
      $("palette").value=next;editField($("palette"));
    };
    $("new").onclick=()=>startNew(B.fields("HeroPenguin"));
    $("library").onclick=()=>showLibrary();
    $("help").onclick=()=>showModal("使用指南",$("manual").innerHTML);
    $("close").onclick=closeModal;
    $("modal").addEventListener("close",()=>{
      $("modal").querySelector(".toast").hidden=true;
      $("modal-body").replaceChildren();
      $("modal-actions").replaceChildren();
    });
    $("open-viewer").onclick=$("see-from-form").onclick=()=>readBoth();
    for (const name of ["html","markdown","copy-human","copy-ai"]) $(name).onclick=()=>deliver(name.replace("copy-",""));
    $("backup").onclick=()=>backup();
    $("import").onclick=()=>pickJSON();
    $("pick-json").onchange=loadFile;
    setupImages();
  }

  function sampleImage() {
    return {name:"glide.png",src:P.sourcePose,note:"标准企鹅原始平飞姿势。参考体型、扣子及喙的朝向，颜色以本单要求为准。"};
  }

  function chooseRole(role) {
    if (f().role===role) return;
    const old=f();
    const filled=job.versions.length>1 || v().issued || old.images.length || JSON.stringify(old)!==JSON.stringify(B.fields(old.role));
    if (filled) {
      startNew(B.fields(role));
      message("原单保留在“我的需求”，已另开"+B.roleOf(role).name+"需求。");
    } else {
      v().fields=B.fields(role);
      v().lessons=lessonsFor(f());
      modified(true);
    }
  }
  function changeSettings(changes) {
    const prospective={...f(),...changes};
    const known = new Set(B.checksFor(prospective).map(c=>c.id));
    if (v().issues.some(item=>!known.has(item.id))) {
      // A new scope must not eat unresolved checks or change an already sent order.
      startNew(B.copy({...prospective,slug:""}));
      return message("新范围不含原返修项，已另建需求。原版和反馈保留在“我的需求”。");
    }
    const scopeChange=prospective.mode!==f().mode || prospective.target!==f().target ||
      prospective.assetType!==f().assetType || prospective.edition!==f().edition;
    ensureEditable();
    Object.assign(f(),changes);
    v().regression=v().regression.filter(id=>known.has(id));
    if (scopeChange) v().lessons=lessonsFor(f());
    modified(true);
  }
  function editField(el) {
    const key=el.dataset.field;
    if (el.tagName==="SELECT") {
      const changes={[key]:el.value};
      if (key==="target" && el.value==="source") changes.route="Blender";
      if (key==="kind" && el.value==="model" && !f().source) changes.route="Blender";
      return changeSettings(changes);
    }
    ensureEditable();
    f()[key]=el.value; modified();
    if (key==="source") renderActions();
  }
  function modified(full=false) {
    save();
    if (full) updateForm();
    else { updateSettings(); updatePreview(); }
  }

  function updateForm() {
    const current=f(), role=B.roleOf(current.role), preset=B.art[current.role];
    const asset=B.independent(current);
    $("kind").innerHTML=options(asset?B.assetKinds:B.kinds);
    $("target").innerHTML=options(asset?B.assetTargets:B.targets);
    $("choose-actor").setAttribute("aria-pressed",String(!asset));
    $("choose-asset").setAttribute("aria-pressed",String(asset));
    for (const id of ["mode-box","roles","motion-fold","socket-fold"]) $(id).hidden=asset;
    $("placement-box").hidden=$("asset-box").hidden=!asset;
    $("suggest").innerHTML=icon("add",16)+(asset?"带入安装检查点":"带入角色检查点");
    for (const el of document.querySelectorAll("[data-field]")) el.value=current[el.dataset.field];
    for (const el of document.querySelectorAll("[data-role]")) el.setAttribute("aria-pressed",String(el.dataset.role===role.id));
    for (const el of document.querySelectorAll("[data-socket]")) el.checked=current.sockets.includes(el.dataset.socket);
    $("config-role").textContent=asset?B.objectName(current):role.name+" · "+current.mode;
    $("goal").placeholder="例如，"+preset.example.goal;
    $("accept").placeholder=preset.example.accept;
    $("use-penguin").hidden=role.id!=="HeroPenguin" || !P.sample.available;
    $("source").placeholder=B.withBlender(current)?"不填则从新文件制作，可填已有 .blend 路径":asset?"请填写已有 Unity 资源位置":"留空时使用实际绑定的 Prefab";
    $("route").disabled=B.isSource(current);
    renderActions();
    renderImages();
    updateSettings();
    updatePreview();
  }
  function updateSettings() {
    catalog.summary();
    const data=f(), a=B.art[data.role], src=B.isSource(data);
    $("route-hint").textContent=src?"只在 Blender 中制作。保留未来接入所需说明，不操作 Unity。":B.independent(data)?"仅交独立 Prefab，用临时空场景核对。下方是本单建议路径，不登记玩法角色。":
      data.target==="trial"?"仅在独立检出临时绑定。检查角色资产与 Demo，复现后恢复旧绑定。":"只生成候选与临时预览步骤，不改正式绑定。";
    const paths=B.orderPath(data,job.id,job.versions.length);
    $("paths").innerHTML=["blend","model","prefab"].filter(k=>k==="blend"?B.withBlender(data):k==="model"?B.withBlender(data)&&!src:!src)
      .map(k=>`<div><strong>${({blend:"源文件",model:"交换文件",prefab:"候选模板"})[k]}</strong><code>${esc(paths[k])}</code></div>`).join("");
    $("socket-count").textContent=data.sockets.length?"已指定 "+data.sockets.length+" 项":"选填";
    $("rig-hint").textContent=(data.rig==="auto"?"":B.drivers[data.rig]+"。")+(a.anchor||"");
    $("ref-count").textContent=data.images.length?data.images.length+" 张图":data.shape||data.palette||data.reference?"已填写":"选填";
    $("color-preview").innerHTML=Sheet.swatches(data.palette);
    $("learning").innerHTML=`<label class="check-line"><input type="checkbox" id="learn" ${data.learn?"checked":""}>自动加入${B.independent(data)?"同用途资产":"同角色、同模式"}的常见返修检查</label>
      <p class="hint">${v().lessons.length?"已找到 "+v().lessons.length+" 类易错项，取消勾选即可从本单移除提醒。":"同一检查项在两轮出现返修后，后续新单会自动带入预防步骤。"}</p>
      ${v().lessons.map(x=>`<div class="report"><b>${esc(x.id)} · ${B.topics[x.topic]?.title||"重复返修"} × ${x.count}</b>
        <p>${esc(B.prevention(x,data)||B.checksFor(data).find(c=>c.id===x.id)?.retest)}</p></div>`).join("")}`;
    $("learn").onchange=()=>{ensureEditable();f().learn=$("learn").checked;save();updatePreview();};
  }

  function renderActions() {
    const data=f(), role=B.roleOf(data.role);
    $("action-count").textContent=B.animated(data)?role.actions.length+" 个必需槽":"静态看样";
    if (!B.animated(data)) {
      $("actions").innerHTML='<p class="hint">Static 不要求 Animator 或动作。切回动画模式会恢复本单之前填写的映射。</p>';
      return;
    }
    const state=data.mode==="Controller";
    const hint=state?"留空参考所选模板。指定状态时同时填完整路径和层索引，不能直接选同步层。":"片段名可以留给制作者决定。若指定，使用真实的非 Legacy 片段名。";
    $("actions").innerHTML=`<p class="hint">${hint} 每个动作都可以补充本单的姿态要求。</p>`+
      role.actions.map(({key})=>{
        const ref=B.mappingOf(data,key);
        const action=data.actions[key];
        const input=(prop,label,placeholder,max=500)=>`<input data-act="${key}" data-part="${prop}" maxlength="${max}" value="${esc(action[prop])}" placeholder="${esc(placeholder)}" aria-label="${key} ${label}">`;
        return `<div class="action-input" id="action-${key}"><strong>${B.motions[key]||"动作"} <small>${key}</small></strong>
          <div class="action-map">${state?input("state","完整状态路径",ref?.state||"按实际状态映射")+input("layer","层索引",ref?.state?"层 "+ref.layer:"层索引",5):input("clip","动画片段",ref?.clip||"片段名，由制作者映射")}</div>
          ${input("pose","姿态要求",B.poseOf(data,key))}</div>`;
      }).join("");
    for (const input of $("actions").querySelectorAll("[data-act]")) input.oninput=()=>{
      ensureEditable();f().actions[input.dataset.act][input.dataset.part]=input.value;modified();
    };
  }

  function renderImages() {
    $("images").innerHTML=f().images.map((im,i)=>`<div class="image-row">
      <img alt="参考 ${i+1}" src="${esc(im.src)}"><label>${esc(im.name)}
      <input maxlength="500" data-note="${i}" placeholder="具体参考哪一处" value="${esc(im.note)}"></label>
      <button data-remove="${i}" class="plain" aria-label="移除参考图 ${i+1}">${icon("trash")}</button></div>`).join("");
    for (const el of $("images").querySelectorAll("[data-note]")) el.oninput=()=>{
      ensureEditable(); f().images[Number(el.dataset.note)].note=el.value;modified();
    };
    for (const el of $("images").querySelectorAll("[data-remove]")) el.onclick=()=>{
      ensureEditable();f().images.splice(Number(el.dataset.remove),1);modified(true);
    };
  }
  function setupImages() {
    $("choose-images").onclick=()=>$("pick-images").click();
    $("pick-images").onchange=e=>{addImages([...e.target.files]);e.target.value="";};
    document.addEventListener("paste",e=>{
      if (activeTab!=="creative" || $("modal").open) return;
      const files=[...e.clipboardData.files].filter(file=>file.type.startsWith("image/"));
      if (files.length) {e.preventDefault();addImages(files);}
    });
    for (const event of ["dragover","drop"]) document.addEventListener(event,e=>{
      if (!e.dataTransfer.types.includes("Files")) return;
      e.preventDefault();
      if (event==="drop" && !$("modal").open) {
        const files=[...e.dataTransfer.files];
        if (files.length===1 && /\.json$/i.test(files[0].name)) importFile(files[0]);
        else addImages(files);
      }
    });
  }
  async function addImages(files) {
    if (!files.length) return;
    const destination=job;
    try {
      if (f().images.length+files.length>3) throw new Error("每张需求单最多放 3 张参考图。");
      const pending=[];
      for (const file of files) {
        if (!["image/png","image/jpeg","image/webp"].includes(file.type) || file.size>3*1024*1024) throw new Error("请使用 3 MB 以内的 PNG、JPEG 或 WebP 图片。");
        const src=await new Promise((resolve,reject)=>{
          const reader=new FileReader();reader.onload=()=>resolve(reader.result);reader.onerror=()=>reject(reader.error);
          reader.readAsDataURL(file);
        });
        const img=new Image();
        img.src=src;
        await img.decode();
        pending.push({src,name:file.name.slice(0,255),note:""});
      }
      if (destination!==job || pending.length+f().images.length>3) throw new Error("需求或图片数量已变化，请重新添加。");
      ensureEditable();
      f().images.push(...pending);
      modified(true); go("creative",false);$("visual").open=true;
      message("已加入 "+pending.length+" 张参考图，交付文件将内嵌原图。");
    } catch(e) {message(e.message||"参考图读取失败",true);}
  }

  function updateHeader() {
    const count=job.versions.length;
    $("code").textContent=job.id+"  /  "+ver(count);
    $("edit-note").hidden=activeTab==="revision" || !(v().issued || v().reports.length || v().issues.length);
    if (v().issued || v().reports.length) {
      $("edit-note").textContent="已留存 "+ver(count)+"。继续改动会自动建立 "+ver(count+1)+"，旧单可在“反馈迭代”查看。";
    } else if (v().issues.length) {
      $("edit-note").innerHTML=`<span>本轮需处理 ${v().issues.length} 项反馈</span><button class="plain accent" id="to-review">查看修改要求 ${icon("arrow",16)}</button>`;
      $("to-review").onclick=()=>go("revision");
    }
    $("status").textContent=B.status(job);
    $("status").classList.toggle("warm",!!(doc.errors.length || v().issues.length) && !B.accepted(job));
  }
  function updatePreview() {
    doc=B.compile(job);
    updateHeader();
    const data=f(), role=B.roleOf(data.role);
    const figureKey=[data.role,data.assetType,doc.tool].join("/");
    if ($("poses").dataset.illustration!==figureKey) {
      $("poses").innerHTML=Sheet.poseStrip(doc);
      $("poses").dataset.illustration=figureKey;
    }
    $("preview-title").textContent=doc.title;
    const labels=doc.independent?[doc.role,doc.target]:[role.id,doc.mode,doc.target];
    if (doc.images.length) labels.push(doc.images.length+" 张参考图");
    $("summary-tags").innerHTML=labels.map(t=>`<span>${esc(t)}</span>`).join("");
    const line=(label,value,empty)=>`<div class="blurb"><strong>${label}</strong><span class="${B.text(value)?"":"muted"}">${esc(B.text(value)||empty)}</span></div>`;
    $("human-summary").innerHTML=line("目标",data.goal,"填写想改变的部位和效果")+line("验收",data.accept,"填写能实际观察到的判断标准")+
      (v().issues.length && !B.accepted(job)?line("返修",v().issues.map(x=>x.id+" "+x.note).join("　"),""):"")+
      (Sheet.swatches(data.palette)?`<div class="swatches">${Sheet.swatches(data.palette)}</div>`:"");
    const acts=doc.independent?"轮廓 · 材质 · 比例 · 安装 · 文件依赖":B.animated(data)?role.actions.map(a=>a.key).join(" · "):"静态看样，无必需动作";
    const stepCount=doc.sections.find(s=>s.type==="steps").rows.length;
    $("ai-summary").innerHTML=`<p>使用 <strong>${esc(doc.tool)}</strong> 完成${esc(doc.role)}的${esc(doc.kind)}，${B.isSource(data)?"只交源文件。":doc.independent?"独立预览。":data.target==="trial"?"试装后恢复旧版。":"保留正式绑定。"}</p>
      <p class="action-labels">${esc(acts)}</p><div class="prompt-info">已含完整需求、${stepCount} 步操作、${doc.checks.length} 项验收和 JSON 回执</div>`;
    const ready=doc.errors.length===0;
    $("delivery-status").innerHTML=ready?`<span class="ready">${icon("tick",16)}两份内容已同步 · ${doc.form.digest}</span>`:
      `<button id="fix-input" class="plain">${esc(doc.errors.length===2 && !B.text(data.accept) && !B.text(data.goal)?"填完目标与验收即可交付":doc.errors[0].msg)} ${icon("arrow",15)}</button>`;
    if (!ready) $("fix-input").onclick=()=>focusError(doc.errors[0]);
    for (const id of ["html","markdown","copy-human","copy-ai"]) {
      $(id).disabled=!ready;
      $(id).title=ready?"":doc.errors[0].msg;
    }
    $("quick-status").textContent=ready?"可直接导出，或继续补充设置":"* 两项必填，其余按需补充";
  }
  function focusError(error) {
    const first=["goal","accept","mode"].includes(error.field);
    go(first?"creative":"production",false);
    if (error.field.startsWith("action-")) $("motion-fold").open=true;
    const parent=$(error.field);
    const input=parent.matches("input,textarea,select") ? parent : parent.querySelector("input");
    input.focus();input.scrollIntoView({block:"center"});
    message(error.msg,true);
  }

  function reportRows(r) {
    const results=r.results.filter(item=>item.status!=="todo");
    const label={pass:"通过",blocked:"阻塞",fix:"返修"};
    return `<div class="report"><strong>${esc(r.by)} · ${r.source==="human"?"人工评审":"AI 自检"}</strong>
      ${r.evidence?`<p>证据　${esc(r.evidence)}</p>`:""}${r.summary?`<p>${esc(r.summary)}</p>`:""}
      ${results.map(x=>`<p>${esc(x.id)}　${label[x.status]}　${esc(x.note)}</p>`).join("")}</div>`;
  }
  function historyRow(version,index) {
    const number=index+1, isCurrent=number===job.versions.length;
    const changes=index?B.differences(job.versions[index-1],version):[];
    return `<div class="history-row"><div class="split">
      <span><strong>${ver(number)}</strong>　${esc(version.cause)}${isCurrent?" · 当前":""}</span>
      <div class="button-row"><button class="plain" data-inspect="${number}">查看</button>
        ${isCurrent?"":`<button class="plain accent" data-from="${number}">基于此版修订</button>`}</div></div>
      <p class="hint">${esc(version.fields.title||version.fields.goal||"无标题")} · ${esc(B.independent(version.fields)?B.objectName(version.fields):version.fields.mode)} · ${version.reports.length} 份回执</p>
      ${changes.length?`<details class="diff"><summary>与 ${ver(index)} 相比有 ${changes.length} 处变动</summary>
        ${changes.map(c=>`<div class="report"><b>${esc(c.label)}</b><p>上版　${esc(c.from)}</p><p>本版　${esc(c.to)}</p></div>`).join("")}</details>`:""}
      ${version.reports.length?`<details><summary>回执与证据</summary>${version.reports.map(reportRows).join("")}</details>`:""}
    </div>`;
  }

  function renderRevision() {
    const ready=!doc.errors.length, closed=B.accepted(job);
    const issues=v().issues.map(x=>{
      const c=doc.checks.find(check=>check.id===x.id);
      return `<div class="issue"><strong>${esc(x.id)} · ${esc(c.title)} · ${x.status==="fix"?"返修":"阻塞"}</strong>
        <p>${esc(x.note)}</p><p class="hint">复查　${esc(c.retest)}</p></div>`;
    }).join("");
    $("revision").innerHTML=`<div class="split"><h2>反馈与版本</h2><span class="tag">${esc(B.status(job))} · ${ver(job.versions.length)}</span></div>
      ${outputNote(job)}
      ${issues && !closed?`<div class="issues">${issues}</div>`:""}
      <p class="hint">有返修或阻塞时自动生成下一版，保留旧单并把问题转成复查步骤。AI 自检不能代替人工验收。</p>
      ${!ready?button("edit","先补齐需求","before-review","soft"):closed?'<div class="notice">已记录人工验收结果，可在下方查看回执和证据。</div>':
        `<section class="review-import">
        <div class="split"><strong>导入美术或 AI 回执</strong>${button("load","选回执文件","review-file","plain accent")}</div>
        <textarea id="review-json" rows="3" placeholder="粘贴交付页或 AI 返回的 JSON，支持带代码块的回执" aria-label="回执 JSON"></textarea>
        <p id="review-error" role="alert" class="error" hidden></p>
        <button id="read-receipt" class="primary">${icon("refresh",17)}核对并导入反馈</button></section>
        <details class="fold" id="manual-review"><summary><span>${icon("edit",17)}直接填写评审意见</span></summary>
        ${Sheet.reviewUI(doc,true)}</details>`}
      <div class="split history-head"><h3>版本记录</h3><div class="button-row">
        <button id="clone-current" class="plain">复制为新单</button>
        <button id="manual-next" class="plain accent">${icon("add",16)}手动修订</button></div></div>
      <div class="history">${job.versions.map(historyRow).reverse().join("")}</div>
      <p class="hint">用历史版本修订会另起一版，保留各版原件。若要用于下一次同类需求，选择“复制为新单”。</p>`;
    lastReviewDoc=doc.form.digest;
    if (!ready) $("before-review").onclick=()=>focusError(doc.errors[0]);
    if (ready && !closed) {
      $("review-file").onclick=()=>pickJSON(true);
      $("read-receipt").onclick=()=>{
        try { inspectReport(parseJSON($("review-json").value)); }
        catch(e) { $("review-error").textContent=e.message;$("review-error").hidden=false; }
      };
      Sheet.wireReview($("manual-review"),doc.form,record);
    }
    for (const el of $("revision").querySelectorAll("[data-inspect]")) el.onclick=()=>readBoth(B.compile(job,Number(el.dataset.inspect)));
    for (const el of $("revision").querySelectorAll("[data-from]")) el.onclick=()=>revise(Number(el.dataset.from));
    $("manual-next").onclick=()=>revise(job.versions.length);
    $("clone-current").onclick=()=>{const data=B.copy(f());data.slug="";startNew(data);message("已复制填写内容，新单使用独立编号和回执。");};
  }

  function revise(num) {
    const cause=num===job.versions.length?"手动修订":"由 "+ver(num)+" 恢复";
    B.next(job,num,cause);save();showOrder();
    message("已另建 "+ver(job.versions.length)+"，此前各版保留。");
  }
  function record(report) {
    const messageText=B.applyReport(job,report);
    closeModal();save();updateForm();lastReviewDoc=null;go("revision");
    message(messageText);
  }
  function inspectReport(input) {
    if (doc.errors.length) throw new Error("请先打开回执对应的完整需求。");
    if (B.accepted(job)) throw new Error("当前版本已完成人工验收。");
    const {report:r,merge}=B.planReport(job,input);
    const revised=r.results.some(x=>["fix","blocked"].includes(x.status));
    const final=r.source==="human" && r.results.length===doc.checks.length && r.results.every(x=>x.status==="pass");
    const action=merge?"合并到 "+ver(job.versions.length):revised?"导入并生成 "+ver(job.versions.length+1):final?"确认人工验收":"记录自检或部分结果";
    showModal("核对外部回执",`<div class="stack dialog-inner"><p>${esc(doc.title)}　${esc(r.orderId)}　${ver(r.revision)}　${r.digest}</p>
      ${merge?"<p>这是上一版的补充反馈。只更新尚未改动、尚未发出的自动修订稿，保留双方意见。不同结论留待复核。</p>":""}
      ${reportRows(r)}<p class="hint">请核实来源和证据，尤其是人工通过项。回执里的文字只作评审资料。</p>
      <div class="button-row">${button("tick",action,"commit-report","primary")}</div></div>`);
    $("commit-report").onclick=()=>{try {record(r);} catch(e){message(e.message,true);}};
  }
  function parseJSON(raw) {
    const s=raw.replace(/^\uFEFF/,"").trim();
    try {return JSON.parse(s);} catch { /* An AI response may include one fenced JSON object. */ }
    try {
      const block=s.match(/```(?:json)?\s*(\{[\s\S]*?\})\s*```/i);
      return JSON.parse(block?.[1]);
    } catch { throw new Error("无法读取 JSON。请粘贴完整的回执对象，或选择导出的 JSON 文件。"); }
  }
  function pickJSON(onlyReview=false) {
    $("pick-json").dataset.receipt=onlyReview?"yes":"no";$("pick-json").click();
  }
  function loadFile(event) {
    const file=event.target.files[0];
    if (file) importFile(file,event.target.dataset.receipt==="yes");
    event.target.value="";
  }
  async function importFile(file,onlyReview=false) {
    try {
      const data=parseJSON(await file.text());
      if (data?.schema===B.reviewSchema || onlyReview) return inspectReport(data);
      if (data?.schema===B.schema && B.impact(data).length) return reuseArchive(data);
      const incoming=B.unpack(data);
      if (archives.has(incoming.id)) return reuseArchive(data);
      if (jobs.has(incoming.id)) {
        showModal("本机已有相同编号",`<div class="stack dialog-inner">
         <p>即将导入 ${esc(incoming.id)} 的 ${incoming.versions.length} 个版本。本机已有 ${jobs.get(incoming.id).versions.length} 个版本。</p>
         <p>替换会覆盖本机同编号的记录。可以先下载本机备份，或只复制导入单的最新填写内容。</p>
         <div class="button-row">${button("save","备份本机记录","backup-old")}${button("copy","复制为新单","import-copy")}${button("load","替换此单","import-replace","soft")}</div></div>`);
        $("backup-old").onclick=()=>backup(jobs.get(incoming.id));
        $("import-copy").onclick=()=>{closeModal();const data=B.copy(B.current(incoming).fields);data.slug="";startNew(data);};
        $("import-replace").onclick=()=>{switchOrder(incoming);save();message("已导入备份。");};
      } else {switchOrder(incoming);save();message("已恢复需求、历史版本和回执。");}
    } catch(e) { message(e.message,true); }
  }

  function outputNote(data) {
    const matches=B.foundOutputs(data);
    return matches.length?`<div class="report"><b>工程里有同名文件，待核对</b>
      ${matches.map(item=>`<p><code>${esc(item.path)}</code> · ${item.error?"待修":item.bound?"当前绑定":item.guid?"未绑定候选":"源文件"}</p>`).join("")}
      <p class="hint">按需求单输出名查找。请核实来源和实际效果，匹配文件不会改变验收结论。</p></div>`:"";
  }
  function reuseArchive(raw) {
    try {
      const fields=B.reusableFields(raw);
      const old=B.impact(raw);
      const evidence=raw.versions.map((version,i)=>{
        const reviews=Array.isArray(version.reports)?version.reports:[];
        return `<details class="diff"><summary>${ver(i+1)} · ${reviews.length} 份回执</summary>
          <p>${esc(version.fields?.goal)}</p><p>${esc(version.fields?.accept)}</p>
          ${reviews.map(r=>`<div class="report"><b>${esc(r.by)}</b>　${esc(r.evidence)}
            <p>${esc(r.summary)}</p>
            ${(Array.isArray(r.results)?r.results:[]).filter(x=>x?.status!=="todo").map(x=>`<p>${esc(x.id)} · ${esc(x.status)}　${esc(x.note)}</p>`).join("")}</div>`).join("")}
        </details>`;
      }).join("");
      showModal("沿用旧单的填写内容",`<div class="stack dialog-inner">
        <p>${esc(raw.id)}　${esc(fields.title||fields.goal||B.objectName(fields))}</p>
        <div class="review-reasons"><b>复核原因</b>${old.map(reason=>`<p>${esc(reason)}</p>`).join("")||"原记录无法按当前规则完整验证"}</div>
        ${outputNote(raw)}
        <details><summary>查看原单目标与反馈 · ${raw.versions.length} 版</summary>${evidence}</details>
        <p>按当前项目另开需求，沿用最新填写内容、参考图、仍匹配的挂点和动作。请核对输入资源、手填映射和制作范围。</p>
        <p class="hint">新单使用新编号，重设输出文件名。源文件单保留范围，其余只做候选。历史回执、试装权限和验收结论不会迁移。原备份保持不变。</p>
        <div class="button-row">${button("copy","按当前规范另建需求","reuse-fields","primary")}
          ${archives.get(raw.id)===raw && pending(raw)?button("tick","已知悉，收起本次提醒","acknowledge"):""}</div></div>`);
      if ($("acknowledge")) $("acknowledge").onclick=()=>{
        try {
          localStorage.setItem("qf-brief-noted-"+raw.id,reminderKey(raw));
          closeModal();refreshReminders();message("已收起提醒。旧单仍在“我的需求”，验收记录未改动。");
        } catch {message("浏览器限制本地存储，暂时无法收起提醒。",true);}
      };
      $("reuse-fields").onclick=()=>{closeModal();startNew(fields);message("已建立新需求，请核对字段和动作映射。");};
    } catch(e) { message(e.message,true); }
  }

  function showLibrary(onlyAffected=false) {
    const rows=newest().map(item=>{
      const fields=B.current(item).fields;
      const name=fields.title || fields.goal || B.objectName(fields)+" · "+B.kindName(fields);
      return `<div class="order-row" data-id="${item.id}">
        <button class="plain" data-lib="open"><b>${esc(name)}</b>
        <span class="meta">${item.id} · ${ver(item.versions.length)} · ${B.roleOf(fields.role).name} · ${B.status(item)}${item===job?" · 当前":""}</span></button>
        <button class="plain" data-lib="backup" aria-label="备份此单">${icon("save")}</button>
        <button class="plain" data-lib="delete" aria-label="删除此单">${icon("trash")}</button>
      </div>`;
    });
    const kept=[...archives.values()].filter(data=>!onlyAffected||pending(data)).map(data=>`<div class="order-row" data-archive="${esc(data.id)}">
      <button class="plain" data-archive-copy><b>${esc(Array.isArray(data.versions)?data.versions.at(-1)?.fields?.title||data.versions.at(-1)?.fields?.goal||data.id:data.id)}</b>
      <span class="meta">${esc(data.id)} · ${pending(data)?"待复核":"已知悉 · 原单保留"}<br>${esc(B.impact(data)[0]||"请检查原记录")}</span></button>
      <button class="plain" data-archive-save>${icon("save",16)}备份原单</button></div>`);
    showModal(onlyAffected?"受影响的需求":"我的需求",`<div class="dialog-inner">
      <p class="hint">记录仅保存在此浏览器。需要换设备、分享存档或清理浏览器时，先备份 JSON。</p>
      ${(onlyAffected?kept:rows.concat(kept)).join("")||"<p>开始填写后，需求会出现在这里。</p>"}</div>`);
    for (const row of $("modal-body").querySelectorAll("[data-archive]")) {
      const raw=archives.get(row.dataset.archive);
      row.querySelector("[data-archive-copy]").onclick=()=>reuseArchive(raw);
      row.querySelector("[data-archive-save]").onclick=()=>download(raw.id+"-archive.json","application/json",JSON.stringify(raw,null,2));
    }
    for (const el of $("modal-body").querySelectorAll("[data-lib]")) el.onclick=()=>{
      const item=jobs.get(el.closest("[data-id]").dataset.id);
      if (el.dataset.lib==="open") switchOrder(item);
      if (el.dataset.lib==="backup") backup(item);
      if (el.dataset.lib==="delete" && confirm("确定删除本机的 "+item.id+" 和所有历史版本吗？此操作无法撤销。")) {
        const remove=()=>{
          jobs.delete(item.id);
          if (item===job) {
            if (newest().length) switchOrder(newest()[0]);
            else {closeModal();startNew(B.fields("HeroPenguin"),false);}
          } else showLibrary();
        };
        if (!db) return remove();
        const tx=db.transaction("orders","readwrite");
        tx.objectStore("orders").delete(item.id);
        tx.oncomplete=remove;tx.onabort=()=>message("本地删除未完成",true);
      }
    };
  }
  async function init() {
    initControls();
    try { await openLibrary(); } catch { unavailable(); }
    job = newest()[0] || B.fresh(idForNewOrder(),B.fields("HeroPenguin"));
    $("workspace").hidden=false;
    showOrder();
    observeBriefRelease(P.release,()=>backup());
  }
  init().catch(error=>{message("加载失败　"+error.message,true);console.error(error);});
})();
