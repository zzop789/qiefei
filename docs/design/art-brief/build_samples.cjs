/* Exercise the same generator as the editor. No DOM, personal orders or browser installation. */
"use strict";
const fs = require("node:fs");
const {join} = require("node:path");
const assert = require("node:assert/strict");
const {Script} = require("node:vm");
const Sheet = require("./shared.js");
const [page, dest] = process.argv.slice(2);
const html = fs.readFileSync(page,"utf8");
const P = JSON.parse(html.match(/<script id="project" type="application\/json">([\s\S]*?)<\/script>/)[1]);
const theme = html.match(/<style id="theme">([\s\S]*?)<\/style>/)[1];
const shared = html.match(/<script id="shared">([\s\S]*?)<\/script>/)[1];
for (const [,code] of html.matchAll(/<script(?: id="shared")?>([\s\S]*?)<\/script>/g)) new Script(code);
const B = require("./brief.js")(P);
for (const role of [...P.roles,{id:"Standalone"}]) {
  assert.ok(B.art[role.id], "缺少角色指引 "+role.id);
  const job = B.fresh("QF-261221-F00123",B.example(role.id));
  const doc = B.compile(job);
  assert.deepEqual(doc.errors,[]);
  assert.ok(doc.ai.includes(doc.human) && !doc.human.includes("undefined"));
  assert.equal(B.compile(B.unpack(B.pack(job))).form.digest,doc.form.digest);
}
const fields = B.example("HeroPenguin");
if (P.sample.available) fields.images.push({name:"glide.png",src:P.sourcePose,note:"标准企鹅原始平飞姿势。参考体型、扣子及喙的朝向，颜色以本单要求为准。"});
fields.title="海蓝围巾企鹅（示例）";
fields.deliver="附平飞正反两侧和受击回弹的画面对照。本单用于展示填写与返修流程。";
const draft = B.fresh("QF-261221-DE00A1",fields);
draft.updated = Date.UTC(2026,11,21);
B.current(draft).issued = true;
const first = B.compile(draft);
const backup = B.pack(draft);
const feedback = {...first.form,source:"human",by:"美术评审（模拟）",summary:"仅演示返修流程，尚未进行实际制作或实机验收。"};
const hasGlide=feedback.results.some(r=>r.id==="ACT-Glide");
feedback.results = feedback.results.map(r=>r.id===(hasGlide?"ACT-Glide":"ART") ? {...r,status:"fix",
  note:hasGlide?"模拟反馈　平飞中段围巾遮眼。把末端向后收，保持白边可见，附同角度前后对照。":
      "模拟反馈　侧视围巾遮眼。把末端向后收，附同角度前后对照。"} : r);
const restored = B.unpack(backup);
B.applyReport(restored,feedback);
const second = B.compile(restored);
assert.equal(second.form.revision,2);
assert.ok(second.human.includes("模拟反馈") && !first.human.includes("模拟反馈"));
function write(name, value) {
  fs.writeFileSync(join(dest,name),typeof value==="string"?value:JSON.stringify(value,null,2));
}
function paired(name,doc) {
  const md=B.pairedMarkdown(doc), page=Sheet.portable(doc,theme,shared);
  assert.ok(md.includes(doc.ai) && doc.ai.includes(doc.human));
  assert.ok(page.includes(Sheet.esc(doc.ai)) && !page.includes("indexedDB"));
  write(name+".html",page);
  write(name+".md",md);
}
paired("01-海蓝围巾-交付单-v01",first);
write("02-海蓝围巾-需求备份-v01.json",backup);
write("03-模拟美术回执-v01.json",feedback);
paired("04-海蓝围巾-返修单-v02",second);
