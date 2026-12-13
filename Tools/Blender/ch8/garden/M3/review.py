"""Publish the validated M3 captures locally, with M2 before/after controls."""
from pathlib import Path
import csv,json,shutil,sys,re,html,hashlib
w,d=map(Path,sys.argv[-2:])
dest=d/'review'
old=w/'Tools/Blender/ch8/garden/M2'
qa=json.loads((dest/'QA.json').read_text());assert qa['pass']
checks=(dest/'test.tsv').read_text().splitlines()
assert len(checks)==91 and all('\tPASS\t' in x for x in checks)
inv=json.loads((d/'Inventory.json').read_text())
faces=sum(x['faces'] for x in inv['meshes'])
assert faces==sum(x.get('triangles',0) for x in qa['results'])
warnings=sum(len(x['warnings']) for x in qa['results'])
heights=json.loads((dest/'heights.json').read_text())
assert heights['sha256']==inv['collision']
data=json.loads((d/'art/GardenM3.json').read_text()) if (d/'art').exists() else json.loads((w/'Assets/_Project/Art/GardenM3/GardenM3.json').read_text())
assert len(data['paths'])==12
frames=json.loads((w/'Assets/_Project/Art/GardenM2/Views.json').read_text())
current=json.loads(((d/'art' if (d/'art').exists() else w/'Assets/_Project/Art/GardenM3')/'Views.json').read_text())
compare=['C8_entry_sill','outer','C8_slide','screen','C8_under','C8_over','promenade','loft','C8_bank','inlet']
names=['入门','园外','花窗','竹院','廊下','上层','折角','方亭','湖岸','水榭']
for key in compare:
    assert next(v for v in frames['shots'] if v['name']==key)==next(v for v in current['shots'] if v['name']==key)
    shutil.copy(old/'review'/(key+'.png'),dest/('before_'+key+'.png'))
with (d/'M3.csv').open('w',encoding='utf-8-sig') as f:
    out=csv.writer(f);out.writerow(['编号','对象','文件','网格数','三角面','材质标识','状态'])
    for line in csv.reader((w/'Documentation/GDD/c8/C8_Assets.csv').open(encoding='utf-8-sig')):
        if line[1]!='M3':continue
        k=line[0]
        meshes=[r for r in inv['meshes'] if '_'+k+'_' in r['name'] and r['group']!='Garden']
        assert meshes
        out.writerow([k,line[4],'、'.join(sorted(set(m['group']+'.fbx' for m in meshes))),len(meshes),sum(m['faces'] for m in meshes),'、'.join(sorted(set(m['tone'] for m in meshes))),'M3 待评审'])
assert len((d/'M3.csv').read_text().splitlines())==12
def img(file,caption,large=False):
    return f'<figure><a href="{file}"><img loading="{"eager" if large else "lazy"}" alt="{caption}" src="{file}"></a><figcaption>{caption}</figcaption></figure>'
page="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>借景 · M3 铺园评审</title>
<style>
:root{--paper:#f6f4ed;--ink:#203c39;--rule:#c9cec4;--gold:#b78343}*{box-sizing:border-box}body{font:16px/1.7 "PingFang SC",sans-serif;margin:0;background:var(--paper);color:var(--ink)}main{width:min(94vw,1450px);margin:auto;padding-bottom:90px}nav,header,.row{display:flex;align-items:center;justify-content:space-between;gap:18px;flex-wrap:wrap}header{padding:24px 0;border-bottom:1px solid var(--rule)}a{color:inherit;text-underline-offset:5px}header a{text-decoration:none}a:hover{color:var(--gold)}h1,h2{font-family:"Songti SC","STSong",serif;font-weight:600;line-height:1.2;margin:0}h1{font-size:clamp(40px,6vw,86px)}h2{font-size:34px;margin-top:14px}h3{font-size:19px;margin:0 0 12px}small,b{letter-spacing:.13em;color:#936532;font:14px monospace}p{margin:10px 0 20px;max-width:50em}.intro{padding:42px 0 22px;align-items:flex-end}.intro p{margin:0;max-width:34em}.pair{display:grid;grid-template-columns:1.76fr 1fr;gap:1.4vw;align-items:end}.tri,.two{display:grid;grid-template-columns:repeat(3,1fr);gap:1.35vw}.two{grid-template-columns:repeat(2,1fr)}figure{margin:0}img,video{display:block;width:100%;background:#d6dacf}figcaption{font-size:14px;color:#48605a;padding:8px 0 13px}.pair aside{padding:10px 0}.pair+ .pair,section{margin-top:34px;border-top:1px solid var(--rule);padding-top:35px}.pair aside>figure img{aspect-ratio:16/9;object-fit:contain;background:#1d2d30}button,select{padding:9px 14px;border:1px solid var(--rule);color:inherit;background:transparent;font:inherit;cursor:pointer}button:hover{background:#deded1}.wipe{position:relative;overflow:hidden}.wipe .front{position:absolute;inset:0;clip-path:inset(0 0 0 var(--v,50%))}.wipe:after{position:absolute;top:0;height:100%;width:2px;background:#fff;content:"";left:var(--v,50%)}input{width:100%;accent-color:#9d753d}details{margin:18px 0}pre{background:#e9ebe3;overflow:auto;padding:20px}summary{cursor:pointer}.controls{margin:12px 0}.proof{font-size:15px}footer{border-top:1px solid var(--rule);padding-top:20px;margin-top:36px} @media(max-width:760px){.pair,.tri,.two{grid-template-columns:1fr}.pair aside{padding:0}.intro{padding-top:25px}header,nav{gap:13px}h2{font-size:27px}small{font-size:12px}}
</style><main><header><b>NULL SPACE　 /　 C8　 ·　 M3</b><nav><a href="#views">入园</a><a href="#walk">走查</a><a href="#compare">对比 M2</a><a href="#proof">验收</a></nav></header>
<div class="row intro"><h1>借景　铺园</h1><p>从白墙外走进竹院，隔着海棠窗看亭子。穿过廊下暗道，再到湖边回头看，找一找刚走过的石拱。</p></div>"""
page+=img('Axon.png','主园　/　Blender 正交图，桥已接通。图中隐藏了园外、远山、夜园与山谷。',True)
page+='<section id="views"><small>01　/　THRESHOLD</small><h2>墙外一圈，门内三扇窗</h2><p>从门外看不到高廊。过门后向右移，扇窗里的竹枝先让开，山亭才落入海棠窗。以下画面取自 Unity 试玩包，点击可看原图。</p>'
for a,b,title,desc in [
    ('fret','borrow','竹院','F2 看三扇花窗，F3 走近山亭。亭子和山石都在窗后，横移时能看到侧面。'),
    ('turn','passage','折廊','F6 在檐下辨认转角，F5 沿暗道折返。两侧的石座、柱脚和嵌板都给行人留出了空间。'),
    ('teahouse','bench','水榭','F7 从接好的桥上看六角顶，F8 进亭回望。东侧两根柱子让出通往栈道的路。')]:
    page+='<div class="pair">'+img(a+'.png',title,True)+'<aside><h2>'+title+'</h2><p>'+desc+'</p>'+img(b+'.png','近看　/　'+title)+'</aside></div>'
page+='<div class="tri">'+img('arrival.png','F1　/　松树标出园门')+img('outside.png','南墙　/　沿墙回望')+img('corner.png','东北角　/　白墙遮住高廊')+'</div></section>'
page+='<section id="walk"><small>02　/　WALKTHROUGH</small><h2>走一遍新路线</h2><p>三段视频都用项目玩家控制器录制。第一段能看到门槛处的空间切换。第二段从竹院切到暗道，第三段从湖中栈道进入水榭。</p><div class="tri">'
for i,(name,poster) in enumerate([('进门再回到墙外','arrival'),('横看花窗，走过暗道','fret'),('从水榭折回湖岸','walkway')],4):
    assert (dest/f'Walk{i}.mp4').is_file()
    page+=f'<figure><video controls playsinline preload="metadata" src="Walk{i}.mp4" poster="{poster}.png"></video><figcaption>{name}</figcaption></figure>'
page+='</div><div class="two">'+img('grove.png','F4　/　竹院与滑窗')+img('willow.png','F10　/　柳下近岸')+'</div></section>'
page+='<section id="compare"><small>03　/　VIEWPOINTS</small><h2>同一个位置，看两版</h2><div class="row controls"><select id="pick">'+''.join(f'<option value="{v}">{i+1:02}　{names[i]}</option>' for i,v in enumerate(compare))+"""</select><nav><button id="left">全看 M2</button><button id="mid">各一半</button><button id="right">全看 M3</button></nav></div>
<div class="wipe" id="wipe"><img id="before" src="before_C8_entry_sill.png" alt="M2"><img id="after" class="front" src="C8_entry_sill.png" alt="M3"></div>
<input type="range" value="50" id="pos" aria-label="分割线位置"><div class="row"><span>左侧　M2 定质</span><span>拖动滑杆</span><span>右侧　M3 铺园</span></div>
<script>
const byId=id=>document.getElementById(id);
const move=n=>{byId('pos').value=n;byId('wipe').style.setProperty('--v',n+'%')};
byId('pos').oninput=e=>move(e.target.value);
byId('pick').onchange=e=>{byId('before').src='before_'+e.target.value+'.png';byId('after').src=e.target.value+'.png';move(50)};
['left','mid','right'].forEach((id,i)=>byId(id).onclick=()=>move(100-50*i));
</script></section>
"""
page+=f"""<section id="proof"><small>04　/　CHECKS</small><h2>验收记录</h2><p>两条绕墙路线各用时 100.42 秒。暗道最窄采样点为 2.446 米。19 处地面采样中，模型和碰撞面最大高差为 15 毫米。5 个 FBX 合计 {faces:,} 个三角面，包含主园和单独的外围。</p>
<p>园门内外分开显示，跨门时画面会跳变。园外远山和树冠仍是占位模型。美术评审时请特别留意墙外走到第二个转角后，能否认出回门的方向。</p>
<p class="proof"><a href="../M3.csv">11 组资产清单</a>　<a href="sections.svg">俯视与剖面</a>　<a href="heights.json">高差</a>　<a href="QA.json">Blender 检查与 {warnings} 条警告</a>　<a href="test.tsv">Unity 测试</a></p>
<details><summary>展开 {len(checks)} 项实机记录</summary><pre>{html.escape(chr(10).join(checks))}</pre></details></section><footer><a href="../HANDOFF.md">操作与复现</a>　<a href="../Garden_V5_M3.blend">Blender 全景</a>　<a href="clearance.json">暗道与开孔</a></footer></main></html>"""
(dest/'index.html').write_text(page)
print(faces,warnings)

