"""Pack the measured Unity exports into a portable, randomised two-alternative listening session."""
import base64, csv, json
from pathlib import Path

ROOT=Path(__file__).resolve().parent
records=list(csv.DictReader((ROOT/"evidence/spectra.csv").open()))
audio={r["clip"]:{"url":"data:audio/wav;base64,"+base64.b64encode((ROOT/"evidence"/(r["clip"]+".wav")).read_bytes()).decode(),"rms":float(r["rms_dBFS"])} for r in records}
names={"steady":"稳飞","roll":"翻滚","rise":"加速","brake":"减速"}
page="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>大飞企鹅 · 飞行风声盲听</title>
<style>*{box-sizing:border-box}body{margin:auto;padding:clamp(20px,5vw,70px);max-width:920px;color:#103036;background:#f0f6f4;font:16px/1.65 system-ui,sans-serif}h1,h2{line-height:1.2}h1{font-size:clamp(32px,6vw,56px);margin:0 0 16px}section,details{background:white;padding:clamp(16px,3vw,32px);margin:20px 0;border:1px solid #c2d5d0;border-radius:8px}button,select{font:inherit;color:inherit;padding:8px 14px;border:1px solid #8ba8a2;border-radius:5px;background:white;cursor:pointer;margin:4px}.play{background:#0b6566;color:white}td,th{padding:7px;border-bottom:1px solid #ddd;text-align:left}.scroll{overflow-x:auto}audio{width:100%;max-width:450px;vertical-align:middle}label{display:inline-block;margin-right:12px}[hidden]{display:none!important}output{font-weight:bold}small{color:#456361}</style>
<h1>飞行风声盲听</h1><p>Unity 录制的四段 48 kHz 立体声，每段两秒。先做原混音，再做电平匹配。后一轮把四段降至相同 RMS，用来检查音色与节奏本身能否传达状态。</p>
<section><label>听辨目标 <select id="pair"><option value="steady,roll">稳飞与翻滚</option><option value="rise,brake">加速与减速</option></select></label><label>播放方式 <select id="level"><option value="native">原混音</option><option value="match">RMS 匹配</option></select></label><button id="begin">开始十题</button>
<div id="panel" hidden><p id="count"></p><button class="play" id="listen">播放当前片段</button><div id="choices"></div></div><p aria-live="polite"><output id="status"></output></p><button id="save" hidden>保存听辨记录</button></section>
<details><summary>调音对照与原始片段</summary><p>盲听结束后再打开。频带值是 20–8000 Hz 内的功率占比。RMS 和样本峰值单位为 dBFS。</p><div class="scroll"><table><thead><tr><th>状态<th>RMS<th>峰值<th>20–300 Hz<th>300–2000 Hz<th>2–8 kHz</tr></thead><tbody>ROWS</tbody></table></div><div id="clips"></div></details>
<p><small>每组十题含两种状态各五题，顺序现场随机。可重听当前片段。完成后显示正确率与逐题结果，初验目标为每组至少八题正确。所有数据保存在本机。</small></p>
<script>
const clips=CLIPS, names={steady:"稳飞",roll:"翻滚",rise:"加速",brake:"减速"}, el=id=>document.getElementById(id);
const sound=new Audio(),quiet=Math.min(...Object.values(clips).map(c=>c.rms));
let order=[],idx=0,answers=[],played=false;
function shuffle(a){for(let i=a.length-1;i>0;i--){const j=Math.floor(crypto.getRandomValues(new Uint32Array(1))[0]/4294967296*(i+1));[a[i],a[j]]=[a[j],a[i]];}return a;}
function refresh(){sound.pause();played=false;el("count").textContent="第 "+(idx+1)+" / 10 题";for(const b of el("choices").children)b.disabled=true;}
el("begin").onclick=()=>{const pair=el("pair").value.split(",");order=shuffle(Array(5).fill(pair).flat());idx=0;answers=[];el("status").textContent="";el("save").hidden=true;el("panel").hidden=false;el("level").disabled=el("pair").disabled=true;el("choices").replaceChildren();
for(const key of pair){const b=document.createElement("button");b.textContent=names[key];b.onclick=()=>answer(key);el("choices").append(b);}refresh();};
el("listen").onclick=async()=>{const c=clips[order[idx]];sound.src=c.url;sound.volume=el("level").value==="match"?10**((quiet-c.rms)/20):1;try{await sound.play();played=true;for(const b of el("choices").children)b.disabled=false;}catch(e){el("status").textContent=e.message;}};
function answer(key){if(!played)return;answers.push({truth:order[idx],response:key});idx++;if(idx<10){refresh();return;}sound.pause();el("panel").hidden=true;el("save").hidden=false;el("pair").disabled=el("level").disabled=false;el("status").textContent="答对 "+answers.filter(a=>a.truth===a.response).length+" / 10";last={mode:el("level").value,pair:el("pair").value,answers};}
let last;el("save").onclick=()=>{const a=document.createElement("a");const url=URL.createObjectURL(new Blob([JSON.stringify(last,null,2)],{type:"application/json"}));a.href=url;a.download="wind-listening.json";a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);};
for(const k of Object.keys(names)){const p=document.createElement("p");p.append(names[k]+" ");const a=document.createElement("audio");a.controls=true;a.preload="none";a.src=clips[k].url;p.append(a);el("clips").append(p);}
</script></html>"""
rows="".join("<tr>"+"".join("<td>"+str(v)+"</td>" for v in [names[r["clip"]],r["rms_dBFS"],r["peak_dBFS"],r["20_300_pct"]+"%",r["300_2000_pct"]+"%",r["2000_8000_pct"]+"%"])+"</tr>" for r in records)
(ROOT/"飞行风声盲听.html").write_text(page.replace("ROWS",rows).replace("CLIPS",json.dumps(audio)),encoding="utf8")
