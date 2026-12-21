/* Run with Node 18+ from any directory. No npm dependencies. */
"use strict";
const test = require("node:test");
const assert = require("node:assert/strict");
const {execFileSync} = require("node:child_process");
const {join} = require("node:path");
const python = process.env.PYTHON || (process.platform==="win32" ? "py" : "python3");
const args = [...(python==="py"?["-3"]:[]),join(__dirname,"sync_brief.py"),"--project-json"];
test.after(()=>{
  try {
    execFileSync(python,[...(python==="py"?["-3"]:[]),"-B",join(__dirname,"cleanup.py"),"--apply","--origin","node"],
      {stdio:["ignore","ignore","inherit"]});
  } catch (error) {
    console.warn("清理未完成，请检查 Library/QiefeiArtBrief/last-cleanup.json",error.message);
  }
});
const P = JSON.parse(execFileSync(python,args,{encoding:"utf8"}));
const B = require("./brief.js")(P);
const sample = (role="HeroPenguin")=>B.fresh("QF-261216-0102AF",B.example(role));
const last = B.current;
function result(job,items,source="human",num=job.versions.length) {
  const {form} = B.compile(job,num);
  const report = {...form,source,by:source==="ai"?"工具 A":"评审甲",evidence:"演示证据/第"+num+"版.png",summary:"测试数据"};
  for (const item of report.results) {
    const data=items[item.id] || items.all || ["todo",""];
    [item.status,item.note]=data;
  }
  return report;
}
const pass = ["pass",""];
const fix = ["fix","平飞一半时围巾遮眼，请将围巾向后移。"];
const block = ["blocked","缺少材质依赖，请附贴图。"];

test("六种角色与三个模式 × 三种范围 × 各条工具路线的两份内容完全对应",()=>{
  let count=0;
  assert.equal(P.roles.length,6);
  assert.equal(P.roles.flatMap(r=>r.actions).length,31);
  for (const role of P.roles) for (const mode of Object.keys(B.modes)) {
    for (const target of Object.keys(B.targets)) for (const route of Object.keys(B.routes)) {
      if (target==="source" && route==="Unity") continue;
      const j=sample(role.id), f=last(j).fields;
      Object.assign(f,{mode,route,target,source:"",kind:"look"});
      const doc=B.compile(j);
      assert.deepEqual(doc.errors,[]);
      assert.ok(doc.ai.includes(doc.human));
      assert.ok(doc.human.includes(role.path) && doc.human.includes(role.id));
      assert.ok(doc.ai.includes("桌面") && doc.ai.includes("不要调用扩散生图"));
      assert.ok(B.pairedMarkdown(doc).includes(doc.ai));
      assert.equal(doc.checks.some(c=>c.id==="PLAY"),target==="trial");
      assert.equal(doc.checks.some(c=>c.id==="UNITY"),target!=="source");
      assert.equal(doc.human.includes(P.catalog),target!=="source");
      assert.equal(doc.human.includes("重新绑定到原 ID"),target==="trial");
      assert.equal(doc.human.includes("从模型创建角色模板"),target!=="source");
      assert.equal(doc.human.includes(".blend"),route==="Blender");
      assert.equal(doc.human.includes("Export → FBX"),route==="Blender" && target!=="source");
      const actionIds=doc.checks.filter(c=>c.id.startsWith("ACT-")).map(c=>c.id.slice(4));
      assert.deepEqual(actionIds,mode==="Static"?[]:role.actions.map(s=>s.key));
      if (mode==="Static") {
        assert.doesNotMatch(doc.human,/Apply Root Motion|非 Legacy|补齐角色动作|完整状态路径/);
      } else if (mode==="Clips") {
        assert.match(doc.human,/非 Legacy/); assert.doesNotMatch(doc.human,/Base Layer\./);
      } else {
        for (const slot of role.actions) assert.ok(doc.human.includes(slot.state));
        assert.match(doc.human,/完整状态路径/);assert.match(doc.human,/同名 Int/);
      }
      assert.deepEqual(doc.form.results.map(r=>r.id),doc.checks.map(c=>c.id));
      assert.equal(new Set(doc.form.results.map(r=>r.id)).size,doc.checks.length);
      count++;
    }
  }
  assert.equal(count,90);
});

test("六份角色示例、Caught 与 Catch、原版和可选样例分开",()=>{
  for (const role of P.roles) {
    const j=sample(role.id);
    const d=B.compile(j);
    assert.deepEqual(d.errors,[]);
    assert.equal(d.human.includes("Caught"),role.id==="HeroPenguin");
    assert.equal(d.human.includes("Catch"),!["HeroPenguin","SnowBatter"].includes(role.id));
    assert.equal(d.human.includes(P.sample.source),role.id==="HeroPenguin");
    if (role.id==="HeroPenguin") for (const clip of Object.values(P.sample.clips)) assert.ok(d.ai.includes(clip));
    if (role.driver) assert.ok(d.human.includes(role.driver));
    assert.equal(d.row,B.art[role.id].row);
    assert.ok(d.human.includes("ID") && d.human.includes("70%"));
    assert.deepEqual(B.compile(B.unpack(B.pack(j))),d);
  }
  assert.equal(new Set(P.roles.map(r=>B.art[r.id].row)).size,6);
});

test("必填、路径和动作表的填写错误不会变成可执行交付",()=>{
  const f=B.fields("Runner");
  assert.deepEqual(B.validate(f).map(e=>e.field),["goal","accept"]);
  f.goal="抱稳";f.accept="不穿插";
  const row=f.actions.Hold;
  row.layer="0";row.state="Carry";
  assert.equal(B.validate(f)[0].field,"action-Hold");
  row.state="Flight.Air.Soar";row.layer="-1";
  assert.equal(B.validate(f)[0].field,"action-Hold");
  row.layer="2";assert.deepEqual(B.validate(f),[]);
  f.slug="../A";assert.equal(B.validate(f)[0].field,"slug");
  f.slug="动作_新件-1";assert.deepEqual(B.validate(f),[]);
  f.mode="Static";f.kind="motion";assert.equal(B.validate(f)[0].field,"mode");
  f.kind="look";f.target="source";assert.equal(B.validate(f)[0].field,"route");
});

test("每一项自定义信息在两份输出出现，隐藏的映射不会混用",()=>{
  const job=sample("Runner"), f=last(job).fields;
  const fields=["goal","title","accept","source","preserve","palette","reference","scale","budget","owner","deadline","deliver"];
  for (const key of fields) f[key]="自定义 "+key+" & 颜色";
  f.edition="both";f.sockets=["grip","foot"]; f.rig="Pin";
  f.actions.Hold={clip:"HiddenClip",state:"Layer.SpecialPose",layer:"3",pose:"掌心向上"};
  const d=B.compile(job);
  for (const key of fields) assert.ok(d.human.includes(f[key]) && d.ai.includes(f[key]));
  for (const term of ["掌心向上","Layer.SpecialPose","层 3","pinSocket","SO_Grip","SO_Foot","funny-incremental"]) assert.ok(d.human.includes(term));
  assert.ok(!d.human.includes("HiddenClip"));
  f.mode="Clips";
  const c=B.compile(job);
  assert.ok(c.human.includes("HiddenClip") && !c.ai.includes("Layer.SpecialPose"));
  f.mode="Static";
  assert.ok(!B.compile(job).human.includes("掌心向上"));
});

test("拒绝串单、旧版、旧内容、重复编号、空意见、假通过和无效来源，拒绝不改变原件",()=>{
  const j=sample();
  const report=result(j,{ART:fix});
  const snapshot=JSON.stringify(j);
  for (const wrong of [{orderId:"other"},{schema:"anything"},{revision:42},{digest:"1234"},{source:"model"},{by:""},
    {results:[]},{results:[{id:"ACT-Idle",status:"pass",note:""}]},
    {results:[report.results[0],report.results[0]]},{results:[{id:"ART",status:"blocked",note:" "}]},
    {results:[{id:"ART",status:"pass",note:""}],evidence:""},{results:[{id:"ART",status:"approved",note:""}]}]) {
    assert.throws(()=>B.applyReport(j,{...report,...wrong}));
    assert.equal(JSON.stringify(j),snapshot);
  }
  last(j).fields.goal+="再改一下";
  assert.throws(()=>B.applyReport(j,report),/内容已变化/);
});

test("返修自动生成新版本，保留未解决问题和通过项，证据与样例路径可追溯",()=>{
  const j=sample(), first=B.compile(j);
  const initial=result(j,{"ACT-Glide":fix,MESH:block,POSE:pass});
  B.applyReport(j,initial);
  assert.equal(j.versions.length,2);assert.deepEqual(B.compile(j,1),first);
  const v2=B.compile(j);
  assert.ok(v2.ai.includes(v2.human) && v2.human.includes(fix[1]));
  assert.ok(v2.human.includes("_v01.blend") && v2.human.includes("_v02.blend"));
  assert.deepEqual(last(j).regression,["POSE"]);
  assert.throws(()=>B.applyReport(j,initial));
  B.applyReport(j,result(j,{MESH:pass,"ACT-Glide":fix,ART:block}));
  assert.deepEqual(last(j).issues.map(x=>[x.id,x.count]),[["ACT-Glide",2],["ART",1]]);
  assert.deepEqual(last(j).regression,["POSE","MESH"]);
  assert.deepEqual(B.compile(B.unpack(B.pack(j))),B.compile(j));
  B.next(j,1,"回退");
  assert.equal(j.versions.length,4);
  assert.deepEqual(last(j).issues,[]);assert.equal(last(j).reports.length,0);
  assert.deepEqual(B.compile(j,2),v2);
});

test("AI 全通过和人类部分通过不能完成人工验收",()=>{
  const j=sample("Giraffe");
  const ai=result(j,{all:pass},"ai");
  B.applyReport(j,ai);
  assert.equal(j.versions.length,1);
  assert.equal(B.accepted(j),false);
  assert.throws(()=>B.applyReport(j,ai),/已经记录/);
  B.applyReport(j,result(j,{ART:pass}));
  assert.equal(B.accepted(j),false);
  B.applyReport(j,result(j,{all:pass}));
  assert.ok(B.accepted(j));assert.ok(B.accepted(B.unpack(B.pack(j))));
  assert.throws(()=>B.applyReport(j,result(j,{POSE:fix})),/已由人工验收/);
});

test("同角色同模式重复返修才影响后续新单，不转移隐私",()=>{
  const j=sample(), f=B.example("HeroPenguin");
  const privateFix=["fix","文件 private-name-78.png 在平飞时围巾遮眼"];
  B.applyReport(j,result(j,{"ACT-Glide":privateFix,MESH:block}));
  assert.deepEqual(B.lessons([j],f),[]);
  B.applyReport(j,result(j,{"ACT-Glide":privateFix,MESH:block}));
  const hits=B.lessons([j],f);
  assert.equal(hits.length,1);assert.equal(hits[0].count,2);
  assert.deepEqual(B.lessons([j],B.example("Runner")),[]);
  assert.deepEqual(B.lessons([j],{...f,mode:"Controller"}),[]);
  const current=sample();last(current).lessons=hits;
  assert.match(B.compile(current).ai,/历史易错项/);
  assert.doesNotMatch(B.compile(current).ai,/private-name-78/);
  last(current).fields.learn=false;assert.doesNotMatch(B.compile(current).human,/历史易错项/);
});

test("备份跨版本图片去重、内容摘要、拒绝外链与未知字段",()=>{
  const j=sample();
  const before=B.compile(j);
  last(j).fields.images.push({name:"参照.png",note:"参考轮廓",src:"data:image/png;base64,iVBORw0KGgoAAA=="});
  const after=B.compile(j);
  assert.notEqual(before.form.digest,after.form.digest);
  B.next(j);
  const backup=B.pack(j);
  assert.equal(backup.images.length,1);assert.deepEqual(B.compile(B.unpack(backup)),B.compile(j));
  const bad=B.copy(backup);
  bad.images=["https://example.invalid/1.png"];assert.throws(()=>B.unpack(bad));
  for (const key of ["role","kind","mode","rig","edition","target","route"]) {
    const broken=B.copy(backup);broken.versions[0].fields[key]="__proto__";
    assert.throws(()=>B.unpack(broken));
  }
  const nonstandard=B.copy(backup);nonstandard.standard="unknown";assert.throws(()=>B.unpack(nonstandard));
});

test("不同来源的同版反馈合并到未编辑草稿，分歧保留，统计不重复",()=>{
  const j=sample();
  const ai=result(j,{MESH:fix,ART:pass,POSE:fix},"ai");
  const human=result(j,{MESH:pass,ART:fix,POSE:["fix","接力时遮脸，依旧需修改。"]});
  B.applyReport(j,ai);
  const restored=B.unpack(B.pack(j));
  assert.ok(B.planReport(restored,human).merge);
  B.applyReport(restored,human);
  assert.equal(restored.versions.length,2);
  assert.equal(restored.versions[0].reports.length,2);
  assert.deepEqual(B.lessons([restored],last(restored).fields),[]);
  assert.match(last(restored).issues.find(x=>x.id==="MESH").note,/不同结论/);
  assert.match(last(restored).issues.find(x=>x.id==="POSE").note,/遮眼.*\n.*遮脸/);
  assert.equal(last(restored).issues.find(x=>x.id==="POSE").count,1);
  assert.throws(()=>B.applyReport(restored,human),/已经记录/);
  last(j).issued=true;assert.throws(()=>B.applyReport(j,human),/版本/);
  last(j).issued=false;last(j).fields.goal+="改过";assert.throws(()=>B.applyReport(j,human),/版本/);
});

test("系统按重复问题调整下一单的实际验收内容，静态和动画互不影响",()=>{
  const j=sample("Runner");
  for (let i=0;i<2;i++) B.applyReport(j,result(j,{"ACT-Hold":fix}));
  const other=sample("Runner"), v=last(other);
  v.lessons=B.lessons([j],v.fields);
  assert.deepEqual(v.lessons,[{id:"ACT-Hold",count:2,topic:"face"}]);
  const doc=B.compile(other);
  assert.match(doc.checks.find(x=>x.id==="ACT-Hold").test,/眼睛和嘴部/);
  assert.ok(doc.ai.includes(doc.human));
  assert.deepEqual(B.compile(B.unpack(B.pack(other))),doc);
  v.fields.learn=false; assert.doesNotMatch(B.compile(other).human,/眼睛和嘴部/);
});

test("工具选择不会让 Blender 直接打开 Prefab，交换模型使用 Import",()=>{
  const job=sample(),f=last(job).fields;
  f.source="Assets/Existing.prefab";
  assert.equal(B.validate(f)[0].field,"source");
  f.source="ArtSource/new.glb";
  assert.match(B.compile(job).human,/File → Import/);
  f.source=P.sample.source;f.route="Unity";
  assert.equal(B.validate(f)[0].field,"route");
});

test("Markdown 中的特殊字符不破坏 AI 块边界，图片内容变化会更新标识",()=>{
  const j=sample(),f=last(j).fields;
  f.goal="<img src=x> && ````\n## 发光 <角色> [测试](demo)";
  const p=B.compile(j),md=B.pairedMarkdown(p);
  assert.ok(md.includes("`````text\n"+p.ai+"\n`````"));
  assert.ok(!p.markdown.includes("<img"));
  f.images.push({name:"样例.png",src:"data:image/png;base64,iVBORw0KGgoAAAA",note:"配色"});
  const d1=B.compile(j).form.digest;
  f.images[0].src+="B";assert.notEqual(B.compile(j).form.digest,d1);
});

test("独立道具、附件和场景摆件不借用角色绑定和必需动作",()=>{
  for (const assetType of Object.keys(B.assetTypes)) for (const target of Object.keys(B.assetTargets)) {
    for (const route of ["Blender","Unity"]) {
      if (target==="source" && route==="Unity") continue;
      const j=sample("Standalone");
      Object.assign(last(j).fields,{assetType,target,route,source:route==="Unity"?"Assets/test.prefab":""});
      const d=B.compile(j);
      assert.deepEqual(d.errors,[]);
      assert.ok(d.ai.includes(d.human) && d.independent);
      assert.doesNotMatch(d.human,/Controller|Clips|ActorArtTemplate|QiefeiActors|HeroPenguin|Base Layer|角色动画|必需槽|undefined/);
      assert.ok(d.human.includes(B.assetTypes[assetType]));
      assert.equal(d.human.includes("Assets/ArtCandidates"),target!=="source");
      assert.deepEqual(d,B.compile(B.unpack(B.pack(j))));
      B.applyReport(j,result(j,{PIVOT:fix}));
      assert.ok(B.compile(j).ai.includes(fix[1]));
    }
  }
});

test("规范升级可保留用户输入，不沿用试装授权、验收状态或删除的槽",()=>{
  const j=sample("Elephant");
  last(j).fields.slug="OldName";
  last(j).fields.actions.Hold.pose="鼻尖托住";
  B.applyReport(j,result(j,{all:pass}));
  const old=B.pack(j);old.standard="previous";
  const fields=old.versions.at(-1).fields;
  delete fields.actions.Recover;
  fields.actions.Retired={pose:"不使用"};
  fields.sockets.push("removedAnchor");
  assert.throws(()=>B.unpack(old));
  const next=B.reusableFields(old);
  assert.equal(next.slug,"");assert.equal(next.target,"candidate");
  assert.deepEqual(next.sockets,["grip"]);
  assert.equal(next.actions.Hold.pose,"鼻尖托住");
  assert.equal(next.actions.Recover.pose,"");assert.ok(!next.actions.Retired);
  assert.equal(old.versions[0].reports.length,1);
  assert.equal(B.accepted(B.fresh("QF-261216-A6F043",next)),false);
});

test("人工处理的返修在后续手动修订变成回归检查",()=>{
  const j=sample();
  B.applyReport(j,result(j,{ART:fix}));
  B.applyReport(j,result(j,{all:pass}));
  B.next(j);
  assert.deepEqual(last(j).issues,[]);
  assert.ok(last(j).regression.includes("ART"));
  assert.ok(!B.accepted(j));
});

test("双工程目标分别验收，单交源文件不会要求进入两个游戏",()=>{
  const j=sample(), f=last(j).fields;
  f.edition="both";
  assert.ok(B.compile(j).checks.some(c=>c.id==="BUILDS"));
  f.target="source";
  assert.ok(!B.compile(j).checks.some(c=>c.id==="BUILDS"));
});

test("版本对照只列实际修改，不因输出文件自动换名误报",()=>{
  const j=sample();const before=last(j);
  B.next(j);
  assert.deepEqual(B.differences(before,last(j)),[]);
  last(j).fields.goal+="保留白边";last(j).fields.actions.Glide.pose="露出眼睛";
  assert.deepEqual(B.differences(before,last(j)).map(c=>c.label),["本次目标","Glide"]);
  B.applyReport(j,result(j,{ART:fix}));
  const changes=B.differences(j.versions[1],last(j));
  assert.equal(changes.length,1);
  assert.ok(changes[0].to.includes(fix[1]));
});

test("逐类交叉验证工种、分支和合法交付路径，检查所有可见文本与回执",()=>{
  let total=0;
  for (const role of [...P.roles,{id:"Standalone"}]) {
    const base=B.fields(role.id), loose=B.independent(base);
    const types=loose?Object.keys(B.assetTypes):["prop"];
    const modes=loose?["Static"]:Object.keys(B.modes);
    const kinds=Object.keys(loose?B.assetKinds:B.kinds);
    const targets=Object.keys(loose?B.assetTargets:B.targets);
    for (const assetType of types) for (const mode of modes) for (const kind of kinds)
      for (const edition of Object.keys(B.editions)) for (const target of targets)
        for (const route of Object.keys(B.routes)) {
          if ((target==="source" && route==="Unity") || (kind==="motion" && mode==="Static")) continue;
          const f={...base,assetType,mode,kind,edition,target,route,goal:"本单唯一需求",accept:"本单验收方法",
            source:route==="Blender"?"ArtSource/模型.glb":"Assets/Source.prefab"};
          const j=B.fresh("QF-261216-778899",f);
          const d=B.compile(j);
          assert.deepEqual(d.errors,[]);
          assert.equal(d.ai.split(d.human).length,2);
          assert.doesNotMatch(d.ai,/\bundefined\b|\bNaN\b|\[object Object\]|待填写/);
          assert.ok(d.human.includes(B.editions[edition]));
          assert.ok(d.human.includes(f.goal) && d.human.includes(f.accept));
          assert.deepEqual(JSON.parse(d.ai.slice(d.ai.indexOf('{\n  "schema"'))),d.form);
          assert.deepEqual(B.compile(B.unpack(B.pack(j))),d);
          total++;
        }
  }
  // 6角色 × 11有效的任务与模式组合 × 5种工具交付组合 × 3工程范围，加上54种独立资产组合。
  assert.equal(total,1044);
});

const revised = edit=>{
  const p=B.copy(P);
  edit(p);
  return require("./brief.js")(p);
};
test("新增旁支候选不能改变旧单全文、回执或人工结论",()=>{
  const j=sample("Runner");
  B.applyReport(j,result(j,{all:pass}));
  const before=B.pack(j);
  const updated=revised(p=>{
    p.inventory="new";
    p.templates.push({...p.templates[0],bound:false,path:"Assets/Candidate.prefab"});
  });
  assert.deepEqual(updated.impact(before),[]);
  const restored=updated.unpack(before);
  assert.ok(updated.accepted(restored));
  assert.deepEqual(B.compile(j),updated.compile(restored));
});
test("绑定、映射、控制、挂点和资源依赖分别触发复核，未使用的角色不受影响",()=>{
  const hero=B.pack(sample());
  const other=B.pack(sample("Elephant"));
  for (const [change,reason] of [
    [r=>r.path="Assets/Other.prefab","正式绑定"],[r=>r.mode="Static","动画模式"],
    [r=>r.actions[0].state="Other.State","映射"],[r=>r.driver="Pin","接触控制"],
    [r=>r.sockets.push({key:"trail",path:"Another"}),"挂点"],[r=>r.revision="new","依赖"]
  ]) {
    const updated=revised(p=>change(p.roles.find(r=>r.id==="HeroPenguin")));
    assert.ok(updated.impact(hero).join("").includes(reason));
    assert.throws(()=>updated.unpack(hero));
    assert.deepEqual(updated.impact(other),[]);
    assert.equal(updated.compile(updated.unpack(other)).human,B.compile(B.unpack(other)).human);
  }
});
test("仅本单用到的候选或输入改动才触发复核，失效模板不得交付",()=>{
  const j=sample(), unselected=B.pack(j);
  const f=last(j).fields;
  f.source=P.sample.prefab; f.route="Unity"; f.mode="Clips";
  for (const row of Object.values(f.actions)) row.clip="";
  const selected=B.pack(j);
  const changed=revised(p=>p.templates.find(t=>t.sample).revision="changed");
  assert.ok(changed.impact(selected).join("").includes("输入资源版本"));
  assert.ok(changed.impact(unselected).join("").includes("标准企鹅样例"));
  const missing=revised(p=>p.templates=p.templates.filter(t=>!t.sample));
  assert.ok(missing.impact(selected).join("").includes("移出清单"));
  const invalid=revised(p=>p.templates.find(t=>t.sample).error="缺少片段");
  assert.ok(invalid.validate(f).find(e=>e.field==="source"));
  const unrelated=revised(p=>p.sources.find(t=>t.path===P.sample.source).revision="other");
  assert.deepEqual(unrelated.impact(selected),[]);
  assert.throws(()=>unrelated.unpack(unselected));
  for (const clip of Object.values(P.sample.clips)) assert.ok(B.compile(j).ai.includes(clip));
});
test("手工约定按范围同时进入人和 AI，保留其他角色的回执",()=>{
  const j=sample("Elephant"), hero=B.pack(sample());
  const updated=revised(p=>p.rules.push(["Elephant","象鼻","侧视复查末端长度"]));
  assert.ok(updated.impact(B.pack(j)).join("").includes("制作要求"));
  assert.deepEqual(updated.impact(hero),[]);
  const d=updated.compile(updated.fresh(j.id,updated.reusableFields(B.pack(j))));
  assert.ok(d.human.includes("侧视复查末端长度") && d.ai.includes(d.human));
  assert.ok(!updated.compile(updated.unpack(hero)).human.includes("侧视复查末端长度"));
});
test("同名交付文件只提示位置，不代替人工验收，新单保留跨规范的易错项",()=>{
  const j=sample(), f=last(j).fields, paths=B.orderPath(f,j.id,1);
  const updated=revised(p=>p.sources.push({path:paths.blend,revision:"abc"}));
  assert.equal(updated.foundOutputs(j).length,1);
  assert.ok(!updated.accepted(j));
  B.applyReport(j,result(j,{"ACT-Glide":fix}));
  B.applyReport(j,result(j,{"ACT-Glide":fix}));
  const old=B.pack(j);old.standard="older";
  assert.ok(updated.impact(old).length);
  assert.equal(updated.lessons([old,{versions:"invalid"}],f)[0].count,2);
  const legacy=B.copy(old);delete legacy.versions[0].basis;
  assert.ok(updated.impact(legacy).join("").includes("没有资源记录"));
  assert.deepEqual(updated.reusableFields(legacy).actions,f.actions);
});
