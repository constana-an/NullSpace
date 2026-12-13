"""Publish the validated M4 captures locally, with M3 before/after controls."""
from pathlib import Path
import csv,json,shutil,sys,re,html,hashlib
w,d=map(Path,sys.argv[-2:])
dest=d/'review'
old=w/'Tools/Blender/ch8/garden/M3'
qa=json.loads((dest/'QA.json').read_text());assert qa['pass']
checks=(dest/'test.tsv').read_text().splitlines()
assert len(checks)==119 and all('\tPASS\t' in x for x in checks)
inv=json.loads((d/'Inventory.json').read_text())
faces=sum(x['faces'] for x in inv['meshes'])
assert faces==sum(x.get('triangles',0) for x in qa['results'])
warnings=sum(len(x['warnings']) for x in qa['results'])
heights=json.loads((dest/'heights.json').read_text())
assert heights['sha256']==inv['collision']
data=json.loads((d/'art/GardenM4.json').read_text()) if (d/'art').exists() else json.loads((w/'Assets/_Project/Art/GardenM4/GardenM4.json').read_text())
assert len(data['paths'])==16
frames=json.loads((w/'Assets/_Project/Art/GardenM3/Views.json').read_text())
current=json.loads(((d/'art' if (d/'art').exists() else w/'Assets/_Project/Art/GardenM4')/'Views.json').read_text())

compare=['night','stone','C8_ring','walkway','C8_bank','pavilion','willow','teahouse','loft','C8_rock_leaf']
names=['夜园','叶桥','月门','栈道','断桥岸侧','水榭近岸','柳下','水榭远观','高廊','入口石']
for key in compare:
    assert next(v for v in frames['shots'] if v['name']==key)==next(v for v in current['shots'] if v['name']==key)
    shutil.copy(old/'review'/(key+'.png'),dest/('before_'+key+'.png'))
with (d/'M4.csv').open('w',encoding='utf-8-sig') as f:
    out=csv.writer(f);out.writerow(['编号','对象','文件','网格数','三角面','材质标识','状态'])
    for line in csv.reader((w/'Documentation/GDD/c8/C8_Assets.csv').open(encoding='utf-8-sig')):
        if line[1]!='M4':continue
        k=line[0]
        meshes=[r for r in inv['meshes'] if '_'+k+'_' in r['name'] and '_M4_' in r['name']]
        assert meshes
        out.writerow([k,line[4],'、'.join(sorted(set(m['group']+'.fbx' for m in meshes))),len(meshes),sum(m['faces'] for m in meshes),'、'.join(sorted(set(m['tone'] for m in meshes))),'M4 待评审'])
assert len((d/'M4.csv').read_text().splitlines())==10
def img(file,caption,large=False):
    return f'<figure><a href="{file}"><img loading="{"eager" if large else "lazy"}" alt="{caption}" src="{file}"></a><figcaption>{caption}</figcaption></figure>'
page="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>借景 · M4 两个隐藏世界</title>
<style>
:root{--paper:#f6f4ed;--ink:#203c39;--rule:#c9cec4;--gold:#b78343}*{box-sizing:border-box}body{font:16px/1.7 "PingFang SC",sans-serif;margin:0;background:var(--paper);color:var(--ink)}main{width:min(94vw,1450px);margin:auto;padding-bottom:90px}nav,header,.row{display:flex;align-items:center;justify-content:space-between;gap:18px;flex-wrap:wrap}header{padding:24px 0;border-bottom:1px solid var(--rule)}a{color:inherit;text-underline-offset:5px}header a{text-decoration:none}a:hover{color:var(--gold)}h1,h2{font-family:"Songti SC","STSong",serif;font-weight:600;line-height:1.2;margin:0}h1{font-size:clamp(40px,6vw,86px)}h2{font-size:34px;margin-top:14px}h3{font-size:19px;margin:0 0 12px}small,b{letter-spacing:.13em;color:#936532;font:14px monospace}p{margin:10px 0 20px;max-width:50em}.intro{padding:42px 0 22px;align-items:flex-end}.intro p{margin:0;max-width:34em}.pair{display:grid;grid-template-columns:1.76fr 1fr;gap:1.4vw;align-items:end}.tri,.two{display:grid;grid-template-columns:repeat(3,1fr);gap:1.35vw}.two{grid-template-columns:repeat(2,1fr)}figure{margin:0}img,video{display:block;width:100%;background:#d6dacf}figcaption{font-size:14px;color:#48605a;padding:8px 0 13px}.pair aside{padding:10px 0}.pair+ .pair,section{margin-top:34px;border-top:1px solid var(--rule);padding-top:35px}.pair aside>figure img{aspect-ratio:16/9;object-fit:contain;background:#1d2d30}button,select{padding:9px 14px;border:1px solid var(--rule);color:inherit;background:transparent;font:inherit;cursor:pointer}button:hover{background:#deded1}.wipe{position:relative;overflow:hidden}.wipe .front{position:absolute;inset:0;clip-path:inset(0 0 0 var(--v,50%))}.wipe:after{position:absolute;top:0;height:100%;width:2px;background:#fff;content:"";left:var(--v,50%)}input{width:100%;accent-color:#9d753d}details{margin:18px 0}pre{background:#e9ebe3;overflow:auto;padding:20px}summary{cursor:pointer}.controls{margin:12px 0}.proof{font-size:15px}footer{border-top:1px solid var(--rule);padding-top:20px;margin-top:36px} @media(max-width:760px){.pair,.tri,.two{grid-template-columns:1fr}.pair aside{padding:0}.intro{padding-top:25px}header,nav{gap:13px}h2{font-size:27px}small{font-size:12px}}
.pair{align-items:center}.profiles{max-width:740px;margin:22px auto}.night{background:#102333;color:#f1eee1;padding:2vw}.night figcaption{color:#dbe2db}.night small{color:#f9b862}h1{font-size:clamp(31px,5vw,68px)}.pair figure{min-width:0}
</style><main><header><b>NULL SPACE　 /　 C8　 ·　 M4</b><nav><a href="#night">一池双园</a><a href="#ridge">一石万山</a><a href="#walk">走查</a><a href="#compare">对比 M3</a><a href="#proof">验收</a></nav></header>
<div class="row intro"><h1>借景　两个隐藏世界</h1><p>先在水下找一扇琥珀色的窗，再到山谷里找叶缘的缺口。下方场景画面来自 Unity 试玩包，点图可看原尺寸。</p></div>
<section class="night" id="night"><small>01　/　MIRROR LAKE</small><h2>一池双园</h2><p>站在栈道南侧，水上是空台和半月门。低头看，灯阁出现在水下。按 E 登岸，在每层靠左的第二格找那扇橙窗。</p>"""
page+='<div class="two">'+img('glimpse.png','F1　/　日园 · 向水下看',True)+img('landing.png','F2　/　夜园 · 向灯阁看',True)+'</div>'
page+='<div class="two">'+img('water_left.png','向左移 84 厘米')+img('water_right.png','向右移 84 厘米')+'</div>'
page+='<div class="tri">'+img('paper.png','F3　/　近看灯窗')+img('veranda.png','F4　/　西廊')+img('departure.png','回望来路')+'</div></section>'
page+='<section id="ridge"><small>02　/　STONE VALLEY</small><h2>一石万山</h2><p>靠近太湖石看叶片，从山谷西岸向东过桥。向北看三道山口，向东看双瀑，走到对岸再回头辨认叶尖。</p>'
page+='<div class="pair">'+img('ridge.png','F6　/　西岸 · 叶桥跨越 12 米')+'<aside>'+img('inset.png','F5　/　入口石下的叶片')+img('notch.png','F7　/　桥北侧的缺口')+'</aside></div>'
page+='<div class="two">'+img('karst.png','F8　/　仰看三孔')+img('lookback.png','F9　/　东岸回望')+'</div>'
page+='<div class="pair">'+img('falls.png','瀑布　/　从叶桥看向山壁')+'<aside><h2>从石孔到山口</h2><p>入口石斜放了 36°。山体转向桥面后，窄孔、斜孔和底部的拱孔都能认出来。两张剪影由 Blender 正交相机单独拍摄，画面按高度对齐。</p><div class="two profiles">'+img('stone_profile.png','入口太湖石')+img('cliff_profile.png','山体主峰')+'</div></aside></div></section>'
page+='<section id="walk"><small>03　/　PLAYTEST</small><h2>沿玩家路线走一遍</h2><p>录像由项目玩家控制器驱动。跨入夜园和山谷时按 E 切换空间。月门的把手固定，红色指针随内环每次转动 90°。</p><div class="tri">'
for i,(name,poster) in enumerate([('从水边走向灯阁','glimpse'),('从石孔走上叶桥','ridge'),('转动月门，查看四个止点','index')],7):
    assert (dest/f'Walk{i}.mp4').is_file()
    page+=f'<figure><video controls playsinline preload="metadata" src="Walk{i}.mp4" poster="{poster}.png"></video><figcaption>{name}</figcaption></figure>'
page+='</div><div class="two">'+img('gate0.png','月门　/　初始位置')+img('gate2.png','月门　/　转过 180°')+'</div></section>'
page+='<section id="compare"><small>04　/　VIEWPOINTS</small><h2>同一个位置，看两版</h2><div class="row controls"><select id="pick">'+''.join(f'<option value="{v}">{i+1:02}　{names[i]}</option>' for i,v in enumerate(compare))+"""</select><nav><button id="left">全看 M3</button><button id="mid">各一半</button><button id="right">全看 M4</button></nav></div>
<div class="wipe" id="wipe"><img id="before" src="before_night.png" alt="M3"><img id="after" class="front" src="night.png" alt="M4"></div>
<input type="range" value="50" id="pos" aria-label="分割线位置"><div class="row"><span>左侧　M3 铺园</span><span>拖动滑杆</span><span>右侧　M4 隐藏世界</span></div>
<script>
const byId=id=>document.getElementById(id);
const move=n=>{byId('pos').value=n;byId('wipe').style.setProperty('--v',n+'%')};
byId('pos').oninput=e=>move(e.target.value);
byId('pick').onchange=e=>{byId('before').src='before_'+e.target.value+'.png';byId('after').src=e.target.value+'.png';move(50)};
['left','mid','right'].forEach((id,i)=>byId(id).onclick=()=>move(100-50*i));
</script></section>
"""
page+='<section><small>BLENDER　/　CYCLES</small><h2>模型原景</h2><p>这两张来自 Blender。实时倒影、星空、峡谷雾色与水流在 Unity 中显示。</p><div class="two">'+img('night_blender.png','夜园　/　灯阁正面')+img('stone_blender.png','山谷　/　三孔山体')+'</div></section>'
page+=f"""<section id="proof"><small>05　/　CHECKS</small><h2>验收记录</h2><p>本轮 6 个 FBX 共 {faces:,} 个三角面，包含更新后的主园、两处独立空间和远景。{len(heights['samples'])} 处采样的最大高差为 {max(r['mm'] for r in heights['samples']):.2f} 毫米。水面只采集灯阁和月亮，岸边与水下看到的内容不同。</p>
<p class="proof"><a href="../M4.csv">9 组资产清单</a>　<a href="sections.svg">俯视与剖面</a>　<a href="heights.json">高差</a>　<a href="QA.json">Blender 检查与 {warnings} 条警告</a>　<a href="test.tsv">Unity 测试</a></p>
<details><summary>展开 {len(checks)} 项实机记录</summary><pre>{html.escape(chr(10).join(checks))}</pre></details></section><footer><a href="../HANDOFF.md">操作与复现</a>　<a href="../Garden_V5_M4.blend">Blender 全景</a>　<a href="profiles.json">山体剪影记录</a></footer></main></html>"""
(dest/'index.html').write_text(page)
print(faces,warnings)

