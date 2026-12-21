/* The list is read-only. Choosing an input only edits the local brief. */
function createProjectPanel(P,B,ui) {
  "use strict";
  const {esc,icon,message}=Sheet;
  const $=id=>document.getElementById(id);
  const name=row=>row.path.split("/").at(-1);
  const resources=[...P.templates,...P.sources];
  const keys=P.roles.flatMap(r=>r.actions).length;
  const problems=P.templates.filter(t=>t.error);
  const status=row=>row.error?"待修":row.bound?"当前绑定":row.sample?"未绑定样例":row.guid?"未绑定候选":"源文件";
  const actionLabel=a=>a.state?a.state+" · 层 "+a.layer:a.clip;
  const relevant=(item,f)=>B.independent(f)?!item.role:item.role===f.role;
  function summary() {
    const f=ui.fields(), source=B.inputOf(f);
    $("catalog-summary").textContent=P.roles.length+" 个角色 · "+P.templates.length+" 个模板 · "+keys+" 个动作槽"+
      (problems.length?" · "+problems.length+" 个待修":"");
    $("catalog-open").classList.toggle("warning",!!problems.length);
    $("input-info").hidden=!source;
    $("input-info").textContent=source ? status(source)+" · "+(source.error||[source.mode,source.revision].filter(Boolean).join(" · ")):"";
    $("input-info").classList.toggle("error-text",!!source?.error);
  }
  function item(row, f) {
    const supported=relevant(row,f) && !row.error && (!B.isSource(f) || !row.guid);
    const active=B.inputOf(f)===row;
    const mapping=(row.actions||[]).map(a=>`<dt>${esc(a.key)}</dt><dd>${esc(actionLabel(a))}</dd>`).join("");
    const points=(row.sockets||[]).map(s=>`<dt>${esc(s.key)}</dt><dd>${esc(s.path)}</dd>`).join("");
    const label=row.guid?"用此模板":"用此文件";
    return `<article class="catalog-item${active?" selected":""}">
      <div class="split">
        <strong>${esc(name(row))}</strong>
        <span class="tag ${row.error?"warm":""}">${status(row)}</span>
      </div>
      <code>${esc(row.path)}</code>
      <div class="catalog-info">
        <span>${esc([row.mode,row.driver,row.actions?.length?row.actions.length+" 条映射":"",row.guid?row.sockets.length+" 个挂点":"",row.revision].filter(Boolean).join(" · "))}</span>
        ${supported?`<button type="button" class="soft" data-use-resource="${resources.indexOf(row)}" ${active?"disabled":""}>${active?"本单输入":label}</button>`:""}
      </div>
      ${row.error?`<p class="error-text">校验未通过　${esc(row.error)}</p>`:""}
      ${row.guid?`<details><summary>映射与挂点</summary>
        <dl><dt>GUID</dt><dd>${esc(row.guid)}</dd>${mapping}${points}</dl>
      </details>`:""}
    </article>`;
  }
  function show() {
    const f=ui.fields();
    const groups=[...P.roles.map(r=>({id:r.id,name:r.name+" · "+r.id})),{id:"",name:"其他模型与待归类资源"}];
    const options=groups.map(g=>`<option value="${esc(g.id)}">${esc(g.name)}</option>`).join("");
    ui.showModal("工程清单",`<div class="catalog-body">
      <div class="catalog-meta"><b>Unity ${esc(P.unity)}</b><span>清单 ${P.inventory} · 规范 ${P.stamp}</span></div>
      <p class="hint">同步时已核对 ${P.roles.length} 个正式绑定，发现 ${P.templates.length-P.roles.length} 个未绑定模板。模板检查不含人工观感。源文件只核对路径和版本。</p>
      <p class="hint">在 Unity 保存并完成导入后自动更新。也可用 Qiefei → 角色动画 → 同步美术需求单。转发出去的副本保留导出时的内容。</p>
      <label for="catalog-filter">查看角色</label>
      <select id="catalog-filter"><option value="*">全部资源</option>${options}${problems.length?`<option value="!">仅看待修模板（${problems.length}）</option>`:""}</select>
      <p class="hint">本单为${esc(B.objectName(f))}。${B.isSource(f)?"当前只交源文件，可选模型源文件。":"同角色可用模板会带入动画模式和参考映射。"}手填映射优先，原资源和游戏绑定保持不变。</p>
      <div id="catalog-list"></div>
    </div>`);
    const filter=$("catalog-filter"), list=$("catalog-list");
    filter.value=B.independent(f)?"*":f.role;
    function draw() {
      const selected=filter.value;
      list.innerHTML=groups.map(g=>{
        if (selected!=="*" && selected!=="!" && g.id!==selected) return "";
        const rows=resources.filter(r=>(g.id?r.role===g.id:!P.roles.some(role=>role.id===r.role)) &&
          (selected!=="!" || r.error)).sort((a,b)=>Number(!!b.bound)-Number(!!a.bound));
        if (!rows.length) return "";
        return `<h3>${esc(g.name)}</h3>`+rows.map(row=>item(row,f)).join("");
      }).join("") || '<p class="hint">该组没有可显示的资源。</p>';
      for (const el of list.querySelectorAll("[data-use-resource]")) el.onclick=()=>{
        const row=resources[Number(el.dataset.useResource)];
        const changes={source:row.path,route:row.guid || (!B.isSource(f) && row.path.startsWith("Assets/"))?"Unity":"Blender"};
        if (row.mode) changes.mode=row.mode;
        ui.closeModal();
        ui.changeSettings(changes);
        ui.go("production");
        message("已选 "+name(row)+"。请核对手填映射和交付范围。");
      };
    }
    filter.onchange=draw;
    draw();
  }
  $("catalog-open").onclick=$("choose-input").onclick=show;
  return {summary};
}

// Local files cannot fetch one another on many browsers. A sandboxed, storage-free copy
// of this same file returns only its release id. Never reload over an active form.
function observeBriefRelease(release, backup) {
  if (location.protocol!=="file:" || window!==window.top) return;
  let probe, expiry, lastCheck=0;
  const cleanup=()=>{clearTimeout(expiry);probe?.remove();probe=null;};
  function check() {
    if (document.hidden || probe || Date.now()-lastCheck<1500) return;
    lastCheck=Date.now();
    const url=new URL(location.href);
    url.hash="qf-check-revision";
    url.search="?qf="+lastCheck;
    probe=document.createElement("iframe");
    probe.hidden=true;
    probe.title="检查本机文件版本";
    probe.setAttribute("sandbox","allow-scripts");
    probe.src=url.href;
    document.body.append(probe);
    expiry=setTimeout(cleanup,7000);
  }
  window.addEventListener("message",e=>{
    if (!probe || e.source!==probe.contentWindow || !/^[0-9a-f]{12}$/.test(e.data?.qfBriefRelease)) return;
    $("new-build").hidden=e.data.qfBriefRelease===release;
    cleanup();
  });
  const $=id=>document.getElementById(id);
  $("before-reload").onclick=backup;
  $("load-build").onclick=()=>location.reload();
  window.addEventListener("focus",check);
  document.addEventListener("visibilitychange",check);
  setInterval(check,30000);
}
