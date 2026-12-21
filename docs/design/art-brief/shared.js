/* Presentation and receipt controls. Only this script, the stylesheet and the requested
   version are included in a handoff. A recipient never receives the local order library. */
const Sheet = (() => {
  "use strict";
  const esc = s => String(s ?? "").replace(/[&<>"']/g,c=>({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[c]));
  const paths = {
    add:'M12 5v14M5 12h14',
    copy:'M9 9h11v12H9z M15 6V3H4v12h2',
    save:'M12 3v12m-5-5 5 5 5-5M4 15v5h16v-5',
    load:'M12 16V3m-5 5 5-5 5 5M4 15v5h16v-5',
    book:'M12 6Q7 3 2 5v14q5-2 10 1 5-3 10-1V5q-5-2-10 1Zm0 0v14',
    list:'M8 5h13M8 12h13M8 19h13M3 5h.3M3 12h.3M3 19h.3',
    history:'M3 5v5h5M3 10a9 9 0 1 1 2 8M12 7v5l3 2',
    edit:'M3 21l5-1L21 7l-4-4L4 16z M14 6l4 4',
    cube:'M12 2 3 7v10l9 5 9-5V7zM3 7l9 5 9-5m-9 5v10m-4-18 9 5',
    user:'M16 8a4 4 0 1 1-8 0 4 4 0 1 1 8 0ZM4 21v-2q0-5 8-5t8 5v2',
    screen:'M2 4h20v13H2zM12 17v4m-4 0h8M6 8l3 2.5L6 13m6 0h4',
    open:'M8 5H4v15h15v-4M12 12 21 3m-7 0h7v7',
    arrow:'M4 12h16m-6-6 6 6-6 6',
    tick:'M4 12l5 5 11-11',
    close:'M6 6l12 12M6 18 18 6',
    eye:'M2 12q10-15 20 0-10 15-20 0ZM15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0',
    image:'M3 4h18v16H3ZM3 16l5-5 4 4 4-5 5 5M15 8h.1',
    sheet:'M5 3h10l4 4v14H5zM14 3v5h5m-10 4h6m-6 4h6',
    print:'M6 8V3h12v5M6 17H3V8h18v9h-3M6 13h12v8H6zm11-2h.2',
    sample:'M4 4h8v8H4zM4 16h4v4H4zM16 16h4v4h-4zM16 4h4v4h-4z',
    refresh:'M5 5v5h5M19 19v-5h-5M5 10Q8 0 18 6M19 14Q16 24 6 18',
    trash:'M3 6h18M9 6V3h6v3M6 6l1 15h10l1-15m-8 4v7m4-7v7',
    chevron:'M6 9l6 6 6-6',
    box:'M4 8h16v13H4zM2 3h20v5H2zM9 12h6'
  };
  const icon = (name,size=18) => `<svg class="ico" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${paths[name]||""}"></path></svg>`;
  const brand = `<svg aria-hidden="true" class="logo" viewBox="0 0 46 46"><rect width="46" height="46" rx="14" fill="#14384a"/><path d="M10 32C13 27 13 10 24 9c7-1 12 4 12 11l-1 11-8 7-13-2Z" fill="#f4fcff"/><path d="M8 28C12 16 11 7 24 7c7 0 10 4 12 8-9-3-15 0-17 9l-1 10Z" fill="#205873"/><path d="M32 18l10 4-10 3Z" fill="#ffb543"/><circle cx="28" cy="17.5" r="2" fill="#123447"/><path d="M10 27q13 5 25 0l-1 5q-10 4-22 0l-5 5-3-4Z" fill="#fb7653"/></svg>`;
  let timer;
  function message(s,warning=false) {
    for (const old of document.querySelectorAll(".toast")) old.hidden=true;
    const box = document.querySelector("dialog[open] .toast") || document.getElementById("toast");
    if (!box) return;
    box.textContent = s;
    box.hidden = false;
    box.classList.toggle("warning",warning);
    clearTimeout(timer);
    timer = setTimeout(()=>{box.hidden=true;},warning?6800:3200);
  }

  async function copy(s,what) {
    try {
      await navigator.clipboard.writeText(s);
    } catch {
      const area = document.createElement("textarea");
      area.value = s;
      area.className = "clipboard";
      (document.querySelector("dialog[open]")||document.body).append(area);
      area.focus(); area.select();
      let ok=false;
      try {ok=document.execCommand("copy");} catch { /* Manual copy remains available. */ }
      if (!ok) {
        area.setAttribute("aria-label","手动复制全文");
        area.className = "manual-copy";
        area.select();
        area.addEventListener("blur",()=>area.remove(),{once:true});
        message("请按 Ctrl+C 复制选中的全文。",true);
        return;
      }
      area.remove();
    }
    message("已复制"+what);
  }
  function download(name,type,content) {
    const a = document.createElement("a");
    const url = URL.createObjectURL(new Blob([content],{type:type+";charset=utf-8"}));
    a.href=url; a.download=name;
    document.body.append(a); a.click(); a.remove();
    setTimeout(()=>URL.revokeObjectURL(url),30000);
  }
  function poseStrip(doc) {
    if (doc.independent) return `<figure class="poses">
      <figcaption><span>${esc(doc.role)}</span><span>独立制作 · 不接入游戏</span></figcaption>
      <div class="tool-flow"><span>${icon("cube",25)}${esc(doc.tool)}</span>${icon("arrow",19)}
      <span>${icon("eye",25)}核对尺寸与安装</span>${icon("arrow",19)}<span>${icon("box",25)}${esc(doc.tool==="Blender"?"源文件":"独立 Prefab")}</span></div>
    </figure>`;
    return `<figure class="poses" aria-label="${esc(doc.role)}原版动作参考">
      <figcaption><span>${esc(doc.role)}<b> / </b>${esc(doc.pose)}</span><span>原版动作参考</span></figcaption>
      <div class="frames">${["0%","50%","100%"].map((label,i)=>`<div class="sprite" style="--row:${doc.row};--frame:${i}"><span>${label}</span></div>`).join("")}</div>
    </figure>`;
  }
  function swatches(text) {
    const codes=new Set((text.match(/#(?:[a-f0-9]{6}|[a-f0-9]{3})(?![a-f0-9])/gi)||[]).map(c=>c.toUpperCase()));
    return [...codes].slice(0,16).map(code=>`<span class="swatch"><i style="background:${code}"></i>${code}</span>`).join("");
  }
  function artRows(section,i) {
    return `<section id="brief-block-${i}" class="sheet-block ${section.type}"><h3>${esc(section.title)}</h3>
      ${section.rows.map(([label,value],i)=>`<div class="fact">
        ${section.type==="steps"?`<span class="step-num">${i+1}</span>`:""}
        <strong>${esc(label)}</strong><div>${esc(value)}${label==="风格与材质"&&swatches(value)?`<div class="swatches">${swatches(value)}</div>`:""}</div></div>`).join("")}</section>`;
  }
  function full(doc) {
    const pics = doc.images.length ? `<div class="sheet-pics">${doc.images.map((im,i)=>`<figure>
        <img alt="参考图 ${i+1}" role="button" tabindex="0" title="放大查看" src="${esc(im.src)}"><figcaption>${i+1}　${esc(im.name)}<br>${esc(im.note)}</figcaption>
        </figure>`).join("")}</div>`:"";
    return `<div class="reader-head"><div>
      <span class="eyebrow">大飞企鹅　/　3D 美术需求</span><h1>${esc(doc.title)}</h1>
      <div class="meta">${esc(doc.first)}<br>内容标识 ${doc.form.digest}</div></div>${poseStrip(doc)}</div>
      <article id="human-sheet" class="paper"><header class="split"><h2>${icon("user",21)} 美术需求单</h2>
        <button data-sheet="human">${icon("copy",16)}复制需求</button></header>
        <nav class="paper-links" aria-label="跳到需求章节">${doc.sections.map((s,i)=>`<a href="#brief-block-${i}">${esc(s.title)}</a>`).join("")}</nav>
        ${doc.sections.map((s,i)=>artRows(s,i)+(s.type==="creative"?pics:"")).join("")}</article>
      <article id="ai-sheet" class="paper"><header class="split"><h2>${icon("screen",22)} 电脑操作 AI 提示词</h2>
        <button data-sheet="ai">${icon("copy",16)}复制完整提示词</button></header>
        <p class="hint">以下提示词包含上方全部需求和回执格式，可直接交给有桌面操作能力的 AI。${pics?"请同时交付本页，方便核对附图。":""}</p>
        <pre tabindex="0" class="prompt">${esc(doc.ai)}</pre></article>`;
  }
  function setupCopy(root,human,ai) {
    root.querySelector('[data-sheet="human"]').onclick = ()=>copy(human,"美术需求单");
    root.querySelector('[data-sheet="ai"]').onclick = ()=>copy(ai,"完整的电脑操作 AI 提示词");
  }
  function setupReferenceView(root) {
    for (const link of root.querySelectorAll(".paper-links a")) link.onclick=e=>{
      e.preventDefault();
      root.querySelector(link.getAttribute("href")).scrollIntoView({block:"start"});
    };
    for (const img of root.querySelectorAll(".sheet-pics img")) {
      img.onclick=()=>{
        const popup=document.createElement("dialog");
        popup.className="photo";
        popup.setAttribute("aria-label",img.alt);
        popup.innerHTML=`<header class="split"><strong>${esc(img.parentElement.querySelector("figcaption").innerText)}</strong>
          <button class="plain">${icon("close")}关闭</button></header><div><img alt="${esc(img.alt)}" src="${esc(img.src)}" title="点图切换原始尺寸"></div>`;
        document.body.append(popup);popup.showModal();
        popup.querySelector("button").onclick=()=>popup.close();
        popup.querySelector("img").onclick=e=>e.target.classList.toggle("actual-size");
        popup.addEventListener("close",()=>{popup.remove();img.focus();},{once:true});
      };
      img.onkeydown=e=>{if(e.key==="Enter"||e.key===" "){e.preventDefault();img.click();}};
    }
  }

  // Both the artist's offline handoff and the coordinator's editor use the same JSON format.
  function reviewUI(doc,local) {
    return `<div class="review-entry">
      <div class="cols2">
        <label>反馈人<input data-r="by" maxlength="100" placeholder="姓名或工具名"></label>
        <label>结果来源<select data-r="source"><option value="human">人工评审</option><option value="ai">AI 自检</option></select></label>
      </div>
      <label>证据或实际文件路径<input data-r="evidence" maxlength="4000" placeholder="有通过项时填写，建议带上截图路径或版本"></label>
      <label>补充说明<textarea data-r="summary" maxlength="4000" rows="2" placeholder="本次实际交了什么，哪些部分还没验证"></textarea></label>
      <div class="split"><strong>逐项反馈</strong><button type="button" class="plain" data-r="all">余下项标为通过</button></div>
      <div class="review-list">${doc.checks.map(c=>`<div class="review-row" data-check="${esc(c.id)}">
        <label><span>${esc(c.title)} <small>${esc(c.id)}</small></span>
          <select aria-label="${esc(c.id)} 结论"><option value="todo">未检查</option><option value="pass">通过</option>
          <option value="fix">需返修</option><option value="blocked">有阻塞</option></select></label>
        <p class="hint">${esc(c.test)}${c.id==="ART"?`<br>${esc(doc.sections[0].rows.find(r=>r[0]==="验收画面")[1])}`:""}</p><textarea rows="2" maxlength="1500" aria-label="${esc(c.id)} 修改意见" placeholder="写清问题、发生时刻和希望的改法" hidden></textarea></div>`).join("")}</div>
      <p class="hint">未检查项可留空。返修和阻塞项会写进新一版。全部通过并有证据的人工回执才能完成验收。</p>
      <p data-r="error" role="alert" class="error" hidden></p>
      <div class="button-row">${local?`<button class="primary" data-r="apply">${icon("refresh")}提交反馈并自动更新</button>`:
        `<button class="primary" data-r="download">${icon("save")}下载回执 JSON</button><button data-r="copy">${icon("copy")}复制回执</button>`}
      </div></div>`;
  }

  function wireReview(root,form,submit) {
    const get = key=>root.querySelector('[data-r="'+key+'"]');
    const rows = [...root.querySelectorAll("[data-check]")];
    function update(row) {
      const status = row.querySelector("select").value;
      row.dataset.status=status;
      row.querySelector("textarea").hidden = !["fix","blocked"].includes(status);
    }
    for (const row of rows) row.querySelector("select").onchange = ()=>update(row);
    get("all").onclick=()=>{
      for (const row of rows) {
        const s = row.querySelector("select");
        if (s.value==="todo") s.value="pass";
        update(row);
      }
    };
    function collect(send) {
      const fault = get("error");
      fault.hidden=true;
      try {
        const report = {...form};
        for (const key of ["source","by","evidence","summary"]) report[key]=get(key).value.trim();
        report.results=rows.map(row=>{
          const status=row.querySelector("select").value;
          const note=["fix","blocked"].includes(status)?row.querySelector("textarea").value.trim():"";
          return {id:row.dataset.check,status,note};
        });
        if (!report.by) throw new Error("请写反馈人或执行工具名");
        if (!report.results.some(r=>r.status!=="todo")) throw new Error("请至少评一项");
        for (const r of report.results) {
          if (r.status==="pass" && !report.evidence) throw new Error("通过项请附证据路径或可复查的记录");
          if (["fix","blocked"].includes(r.status) && !r.note) throw new Error("请写 "+r.id+" 的具体现象和修改要求");
        }
        send(report);
      } catch (e) {fault.textContent=e.message;fault.hidden=false;}
    }
    if (submit) get("apply").onclick=()=>collect(submit);
    else {
      get("copy").onclick=()=>collect(report=>copy(JSON.stringify(report,null,2),"回执 JSON"));
      get("download").onclick=()=>collect(report=>download(form.orderId+"-v"+form.revision+"-review.json","application/json",JSON.stringify(report,null,2)));
    }
  }

  function portable(doc, theme=document.getElementById("theme").textContent,
                    shared=document.getElementById("shared").textContent) {
    const data = JSON.stringify({human:doc.human,form:doc.form}).replace(/</g,"\\u003c");
    return `<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
<title>${esc(doc.title)} · ${esc(doc.name)}</title><style>${theme}</style></head><body class="handoff">
<nav class="reader-nav"><div class="wrap"><span class="wordmark">${brand} 大飞企鹅</span>
<a href="#human-sheet">美术需求</a><a href="#ai-sheet">AI 提示词</a><a href="#feedback">填写回执</a>
<button id="print">${icon("print")}打印</button></div></nav>
<main class="reader">${full(doc)}
<article id="feedback" class="paper"><h2>${icon("history",21)} 反馈回执</h2>
<p class="hint">填写后把回执 JSON 交回发起人，在需求单的“反馈迭代”中导入。此文件不会联网发送，关闭前请下载或复制回执。</p>
${reviewUI(doc,false)}</article></main><div role="status" class="toast" id="toast" hidden></div>
<script type="application/json" id="payload">${data}<\/script><script>${shared}<\/script></body></html>`;
  }
  return {esc,icon,brand,message,copy,download,poseStrip,swatches,full,setupCopy,setupReferenceView,reviewUI,wireReview,portable};
})();

if (typeof module!=="undefined" && module.exports) module.exports=Sheet;
else if (document.body.classList.contains("handoff")) {
  const payload = JSON.parse(document.getElementById("payload").textContent);
  Sheet.setupCopy(document,payload.human,document.querySelector(".prompt").textContent);
  Sheet.setupReferenceView(document);
  Sheet.wireReview(document.getElementById("feedback"),payload.form);
  document.getElementById("print").onclick=()=>window.print();
}
