"""Publish the validated M2 captures locally, with M1 before/after controls."""
from pathlib import Path
import csv,json,shutil,sys,re,html,hashlib
w,d=map(Path,sys.argv[-2:])
dest=d/'review'
old=w/'Tools/Blender/ch8/garden/M1'
qa=json.loads((dest/'QA.json').read_text());assert qa['pass']
checks=(dest/'test.tsv').read_text().splitlines()
assert len(checks)==64 and all('\tPASS\t' in x for x in checks)
inv=json.loads((d/'Inventory.json').read_text())
faces=sum(x['faces'] for x in inv['meshes'])
assert faces==sum(x.get('triangles',0) for x in qa['results'])
warnings=sum(len(x['warnings']) for x in qa['results'])
heights=json.loads((dest/'heights.json').read_text())
assert heights['sha256']==inv['collision']
m1=json.loads((w/'Assets/_Project/Art/GardenM1/GardenM1.json').read_text())
m2=json.loads((d/'art/GardenM2.json').read_text())
assert m1['paths']==m2['paths'] and m1['boxes']==m2['boxes']
for file in (old/'review').glob('*.jpg'):shutil.copy(file,dest)
names=['门楼与前庭','石孔近看','花窗','廊下低路','上层回廊','桥头切口','岸边侧视','月门','书斋','窗槛']
frames=json.loads((d/'art/Views.json').read_text())
for v in frames['shots'][:10]:
    name=v['name']+'.png'
    shutil.copy(old/'review'/name,dest/('before_'+name))
def match(r,key):return re.search('_'+key+'_',r['name'])
with (d/'M2.csv').open('w',encoding='utf-8-sig') as f:
    out=csv.writer(f);out.writerow(['编号','对象','文件','网格数','三角面','材质标识','状态'])
    for line in list(csv.reader((old/'M1.csv').open(encoding='utf-8-sig')))[1:]:
        k=line[0]
        if k not in 'A01 A02 A03 A04 A05 C01 C02 C03 D01 D02 D03 D04'.split():continue
        meshes=[r for r in inv['meshes'] if match(r,k)]
        assert meshes
        out.writerow([k,line[4],'、'.join(sorted(set(m['group']+'.fbx' for m in meshes))),len(meshes),sum(m['faces'] for m in meshes),'、'.join(sorted(set(m['tone'] for m in meshes))),'M2 样板待评审'])
assert len((d/'M2.csv').read_text().splitlines())==13
def img(file,caption,large=False):
    return f'<figure><a href="{file}"><img loading="{"eager" if large else "lazy"}" alt="{caption}" src="{file}"></a><figcaption>{caption}</figcaption></figure>'
page="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>借景 · M2 定质评审</title>
<style>
:root{--paper:#f6f4ed;--ink:#203c39;--rule:#c9cec4;--gold:#b78343}*{box-sizing:border-box}body{font:16px/1.7 "PingFang SC",sans-serif;margin:0;background:var(--paper);color:var(--ink)}main{width:min(94vw,1450px);margin:auto;padding-bottom:90px}nav,header,.row{display:flex;align-items:center;justify-content:space-between;gap:18px;flex-wrap:wrap}header{padding:24px 0;border-bottom:1px solid var(--rule)}a{color:inherit;text-underline-offset:5px}header a{text-decoration:none}a:hover{color:var(--gold)}h1,h2{font-family:"Songti SC","STSong",serif;font-weight:600;line-height:1.2;margin:0}h1{font-size:clamp(40px,6vw,86px)}h2{font-size:34px;margin-top:14px}h3{font-size:19px;margin:0 0 12px}small,b{letter-spacing:.13em;color:#936532;font:14px monospace}p{margin:10px 0 20px;max-width:50em}.intro{padding:42px 0 22px;align-items:flex-end}.intro p{margin:0;max-width:34em}.pair{display:grid;grid-template-columns:1.76fr 1fr;gap:1.4vw;align-items:end}.tri,.two{display:grid;grid-template-columns:repeat(3,1fr);gap:1.35vw}.two{grid-template-columns:repeat(2,1fr)}figure{margin:0}img,video{display:block;width:100%;background:#d6dacf}figcaption{font-size:14px;color:#48605a;padding:8px 0 13px}.pair aside{padding:10px 0}.pair+ .pair,section{margin-top:34px;border-top:1px solid var(--rule);padding-top:35px}.pair aside>figure img{aspect-ratio:16/9;object-fit:contain;background:#1d2d30}button,select{padding:9px 14px;border:1px solid var(--rule);color:inherit;background:transparent;font:inherit;cursor:pointer}button:hover{background:#deded1}.wipe{position:relative;overflow:hidden}.wipe .front{position:absolute;inset:0;clip-path:inset(0 0 0 var(--v,50%))}.wipe:after{position:absolute;top:0;height:100%;width:2px;background:#fff;content:"";left:var(--v,50%)}input{width:100%;accent-color:#9d753d}details{margin:18px 0}pre{background:#e9ebe3;overflow:auto;padding:20px}summary{cursor:pointer}.controls{margin:12px 0}.proof{font-size:15px}footer{border-top:1px solid var(--rule);padding-top:20px;margin-top:36px} @media(max-width:760px){.pair,.tri,.two{grid-template-columns:1fr}.pair aside{padding:0}.intro{padding-top:25px}header,nav{gap:13px}h2{font-size:27px}small{font-size:12px}}
</style><main><header><b>NULL SPACE　 /　 C8　 ·　 M2</b><nav><a href="#views">三个机位</a><a href="#compare">对比 M1</a><a href="#surfaces">材质</a><a href="#walk">走查</a><a href="#proof">验收</a></nav></header>
<div class="row intro" id="views"><h1>借景</h1><p>三张主图取自 Unity 试玩包，眼高 1.65 米，垂直视场角 75°。右侧是第五章的美术参照。点图可看原尺寸。</p></div>"""
for i,(name,title,ref,review) in enumerate([
('court','雨庭近景','1of3_close','三孔贯通。先看石头的轮廓，再看叶缘缺口和湿石反光。'),
('arch','桥下中景','3of3','外拱逐块留缝，拱顶用旧铜标出。留意阴影里的石缝和出口亮度。'),
('loft','高廊全景','1of3','从东侧方亭回望近岸。栏杆压住湖面下缘，观察桥头能否一眼认出。')],1):
    page+='<div class="pair">'+img(name+'.png','Unity　/　1600 × 900',True)+f'<aside><small>0{i}　 /　 F{i}</small><h2>{title}</h2><p>{review}</p>'+img('crescent_day_'+ref+'.jpg','第五章　/　美术参照')+'</aside></div>'
page+='<section id="compare"><small>VIEWPOINTS</small><h2>同一个位置，看两版</h2><div class="row controls"><select id="pick">'+''.join(f'<option value="{v["name"]}">{i+1:02}　{names[i]}</option>' for i,v in enumerate(frames['shots'][:10]))+"""</select><nav><button id="left">全看 M1</button><button id="mid">各一半</button><button id="right">全看 M2</button></nav></div>
<div class="wipe" id="wipe"><img id="before" src="before_C8_entry_sill.png" alt="M1"><img id="after" class="front" src="C8_entry_sill.png" alt="M2"></div>
<input type="range" value="50" id="pos" aria-label="分割线位置"><div class="row"><span>左侧　M1 纯色样板</span><span>拖动滑杆</span><span>右侧　M2 材质样板</span></div>
<script>
const byId=id=>document.getElementById(id);
const move=n=>{byId('pos').value=n;byId('wipe').style.setProperty('--v',n+'%')};
byId('pos').oninput=e=>move(e.target.value);
byId('pick').onchange=e=>{byId('before').src='before_'+e.target.value+'.png';byId('after').src=e.target.value+'.png';move(50)};
['left','mid','right'].forEach((id,i)=>byId(id).onclick=()=>move(100-50*i));
</script></section>
<section id="surfaces"><small>MATERIAL STUDIES</small><h2>五种表面</h2><p>从左往右依次为湿石、粉墙、深木、瓦檐和旧铜。球面看反光，底座看平铺。此处为 Blender Cycles 的中性灯光测试。</p>"""+img('Surfaces.png','Cycles　/　同一套光源')+'<div class="tri">'+''.join(img('Cycles_'+n+'.png',t) for n,t in [('court','雨庭'),('arch','拱腹'),('loft','高廊')])+'</div></section>'
page+='<section id="walk"><small>PLAYER MOTOR</small><h2>沿两条路走一遍</h2><p>脚本驱动项目玩家，画面取自 Mac 试玩包。不同区域之间有切镜，片段只演示局部路线和动作。</p><div class="tri">'
for i,(name,poster) in enumerate([('靠近叶片，回望门楼','C8_rock_leaf'),('错位、接桥、从廊上回看','align'),('转环、跨窗、原路返回','summit')],1):
    page+=f'<figure><video controls playsinline preload="none" src="Walk{i}.mp4" poster="{poster}.png"></video><figcaption>{name}</figcaption></figure>'
page+='</div><div class="two">'+img('screen.png','F4　/　从右侧看滑窗')+img('promenade.png','高廊　/　沿檐看向转角')+img('loftLow.png','东侧方亭　/　眼高降至 1.60 米')+img('inlet.png','湖岸　/　前后两截桥')+'</div></section>'
page+=f"""<section id="proof"><small>CHECKS</small><h2>交付记录</h2><p>本轮重新导出的三个 FBX 合计 {faces:,} 个三角面，包含断开、接通两种互斥状态。碰撞盒和路线沿用 M1。抽查 14 处，最大高差 {max(r['mm'] for r in heights['samples']):g} 毫米。</p>
<p class="proof"><a href="../M2.csv">12 组资产清单</a>　<a href="sections.svg">俯视与剖面</a>　<a href="heights.json">高差</a>　<a href="QA.json">Blender 检查与 {warnings} 条警告</a>　<a href="test.tsv">Unity 测试</a></p>
<details><summary>展开 {len(checks)} 项实机记录</summary><pre>{html.escape(chr(10).join(checks))}</pre></details></section><footer><a href="../HANDOFF.md">操作与复现</a>　<a href="../Garden_V5_M2.blend">Blender 全景</a>　<a href="../A04_Sculpt.blend">太湖石高低模</a></footer></main></html>"""
(dest/'index.html').write_text(page)
print(faces,warnings)

