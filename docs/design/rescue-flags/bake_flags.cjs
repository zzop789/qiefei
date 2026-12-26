// Run with Node + Playwright. An explicit output directory keeps hand-edited art safe.
// Optional CHROME_BIN selects the local browser. All drawing uses vector paths offline.
const fs = require("node:fs"), path = require("node:path");
const { chromium } = require("playwright");
async function bake() {
  const out = process.argv[2];
  if (!out) throw Error("Pass an empty output directory for the PNG sources.");
  fs.mkdirSync(out, {recursive:true});
  if (fs.readdirSync(out).some(f=>f.endsWith(".png"))) throw Error("Existing art is protected. Use an empty directory.");
  const browser = await chromium.launch({executablePath:process.env.CHROME_BIN,headless:true});
  try {
    const page = await browser.newPage({offline:true});
    const art = await page.evaluate(()=>{
      const canvas = document.createElement("canvas"), g = canvas.getContext("2d"), result = {};
      const outline="#14334c", paper="#fffced";
      function draw(p, fill, width = 0, edge = outline) {
        const shape = new Path2D(p);
        if (fill) { g.fillStyle = fill; g.fill(shape); }
        if (width) { g.strokeStyle=edge; g.lineWidth=width; g.stroke(shape); }
        return shape;
      }
      function blob(x,y,rx,ry,color,angle=0) {
        g.beginPath(); g.ellipse(x,y,rx,ry,angle,0,Math.PI*2);g.fillStyle=color;g.fill();
      }
      function init(w,h) {
        canvas.width=w;canvas.height=h;g.lineJoin="round";g.lineCap="round";
      }
      function put(name) { result[name] = canvas.toDataURL().split(",")[1]; }
      // 每级以主色、轮廓和块状徽记三项区分。在面板小尺寸下优先保持轮廓。
      const swatches = [
        ["#ff7451","#f44342","#af2141"],["#6bffcb","#12cfac","#117c8a"],
        ["#ffe671","#ffb520","#da6022"],["#edb0ff","#ac65ff","#6539ad"],
        ["#b8f8ff","#40bbfd","#2962cb"],["#ffafca","#ff509b","#ab286d"],
        ["#daff75","#96d433","#498f37"],["#ffe6b5","#ff9656","#cf4243"],
        ["#81fdff","#1ccdec","#105996"],["#fcffd1","#e7cb72","#a5794a"],
        ["#c7d8ff","#879bff","#3646ad"],["#fcfff3","#bbf0ff","#6395b3"],
        ["#ffeff3","#fa7591","#cc2941"],["#fff9ab","#ffd631","#d26f00"]
      ];
      const silhouettes=[
        "M6 20 C65 1 118 46 185 60 C132 75 60 107 6 126 Z",
        "M6 23 C62 1 120 56 184 24 L152 71 L184 112 C119 151 71 89 6 124 Z",
        "M6 21 Q46 7 98 28 Q144 44 181 23 L171 112 Q137 133 95 116 Q43 97 6 125 Z",
        "M6 22 Q54 6 95 29 Q143 50 184 25 L159 67 L185 89 L142 122 Q110 129 88 115 Q48 91 6 125 Z"
      ];
      const glyphs = [
        "M39 39 L95 64 L39 96 L55 66 Z",
        "M69 32 Q76 56 107 63 Q77 70 69 101 Q62 72 32 63 Q60 57 69 32 Z",
        "M33 47 L56 62 L74 33 L91 65 L116 50 L103 91 Q73 81 43 85 Z",
        "M72 31 L83 55 L111 59 L89 79 L93 105 L69 90 L43 99 L48 72 L30 52 L58 54 Z"
      ];
      swatches.forEach(([light,base,dark],i)=>{
        init(192,144);
        const type = i%4, p = silhouettes[type];
        const grad = g.createLinearGradient(0,16,0,122);
        grad.addColorStop(0,light);grad.addColorStop(.48,base);grad.addColorStop(1,dark);
        const shape=draw(p,grad);
        g.save();g.clip(shape);
        draw("M93 4 C125 65 53 74 76 136 L143 142 Q103 110 137 12 Z","#172f5729");
        draw("M10 18 Q61 5 108 30 T202 13 L202 23 Q156 61 103 39 T10 32 Z","#fffced99");
        draw("M5 112 Q49 86 94 103 T187 95 L188 142 H5 Z","#70125230");
        draw("M14 13 L14 128",null,6,"#fff3bfbb");
        if (i>=4) draw("M135 12 Q117 60 134 132 L145 132 Q128 63 148 14 Z",paper);
        if (i>=8) draw("M113 7 Q92 69 114 137 L123 137 Q103 69 124 10 Z","#fff5a7");
        g.save();g.translate(1,4);draw(glyphs[type],"#12365370");g.restore();
        draw(glyphs[type], i==11?outline:paper);
        if(type===2)draw("M44 93 Q76 90 102 99",null,6,paper);
        g.restore();
        draw(p,null,7);
        put("Rank"+String(i+1).padStart(2,"0")+".png");
      });
      init(160,160);
      // 救援点使用倒栽的橙脚和雪堆，不与高阶旗的轮廓混淆。
      blob(80,101,66,39,outline);
      blob(80,101,58,32,"#68d6f3");
      g.save();g.translate(80,96);g.rotate(-.42);
      draw("M-44 5 Q-51 -53 -15 -61 Q34 -72 41 -8 L38 25 L-42 12 Z",outline);
      blob(11,-18,23,37,paper,.1);
      draw("M-39 -20 Q-72 -65 -66 -30 Q-64 -12 -44 1 Z",outline);
      draw("M37 -20 Q74 -63 65 -28 Q61 -8 39 1 Z",outline);
      draw("M-30 -50 Q-65 -89 -42 -90 Q-20 -88 -8 -61 L-9 -48 Z","#ff9731",7);
      draw("M3 -58 Q7 -93 35 -95 Q60 -91 25 -51 Z","#ffb332",7);
      g.restore();
      draw("M11 111 Q13 86 37 96 Q53 89 63 105 Q77 96 89 110 Q99 85 116 93 Q135 72 145 105 Q146 131 83 148 Q28 142 11 111 Z","#fff",8);
      draw("M24 110 Q71 149 131 109 Q82 159 24 110","#b7eaff");
      put("Rescue.png");
      return result;
    });
    for(const [file,data] of Object.entries(art)) fs.writeFileSync(path.join(out,file),Buffer.from(data,"base64"));
  } finally {await browser.close();}
}
bake().catch(err=>{console.error(err);process.exitCode=1;});
