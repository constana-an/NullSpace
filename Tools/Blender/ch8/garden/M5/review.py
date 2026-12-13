"""Publish the validated M5 captures locally, with M4 before/after controls."""
from pathlib import Path
import csv,json,shutil,sys,re,html,hashlib
w,d=map(Path,sys.argv[-2:])
dest=d/'review'
old=w/'Tools/Blender/ch8/garden/M4'
qa=json.loads((dest/'QA.json').read_text());assert qa['pass']
checks=(dest/'test.tsv').read_text().splitlines()
assert len(checks)==156 and all('\tPASS\t' in x for x in checks)
inv=json.loads((d/'Inventory.json').read_text())
faces=sum(x['faces'] for x in inv['meshes'])
assert faces==sum(x.get('triangles',0) for x in qa['results'])
warnings=sum(len(x['warnings']) for x in qa['results'])
heights=json.loads((dest/'heights.json').read_text())
assert heights['sha256']==inv['collision']
data=json.loads((d/'art/GardenM5.json').read_text()) if (d/'art').exists() else json.loads((w/'Assets/_Project/Art/GardenM5/GardenM5.json').read_text())
assert len(data['paths'])==21
frames=json.loads((w/'Assets/_Project/Art/GardenM4/Views.json').read_text())
current=json.loads(((d/'art' if (d/'art').exists() else w/'Assets/_Project/Art/GardenM5')/'Views.json').read_text())


checks+=(dest/'restart.tsv').read_text().splitlines()
assert len(checks)==160 and all('\tPASS\t' in line for line in checks)
match=json.loads((dest/'match.json').read_text())
assert match['height_m']==24 and not any(v['blockers'] for v in match['views'])
compare=['C8_frame','C8_threshold','summit','return','loft','C8_over','C8_bank','teahouse','walkway','C8_ring']
names=['书斋','窗槛','窗外石坪','回望书斋','高廊','上层回廊','湖岸','水榭远观','木栈道','月门']
for key in compare:
    assert next(v for v in frames['shots'] if v['name']==key)==next(v for v in current['shots'] if v['name']==key)
    shutil.copy(old/'review'/(key+'.png'),dest/('before_'+key+'.png'))
with (d/'M5.csv').open('w',encoding='utf-8-sig') as f:
    out=csv.writer(f);out.writerow(['编号','对象','文件','网格数','三角面','材质标识','状态'])
    for line in csv.reader((w/'Documentation/GDD/c8/C8_Assets.csv').open(encoding='utf-8-sig')):
        if line[1]!='M5':continue
        k=line[0]
        meshes=[r for r in inv['meshes'] if '_'+k+'_' in r['name'] and '_M5_' in r['name']]
        assert meshes
        out.writerow([k,line[4],'、'.join(sorted(set(m['group']+'.fbx' for m in meshes))),len(meshes),sum(m['faces'] for m in meshes),'、'.join(sorted(set(m['tone'] for m in meshes))),'M5 待评审'])
assert len((d/'M5.csv').read_text().splitlines())==7
def img(file,caption,large=False):
    return f'<figure><a href="{file}"><img loading="{"eager" if large else "lazy"}" alt="{caption}" src="{file}"></a><figcaption>{caption}</figcaption></figure>'
page="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>借景 · M5 一窗千里</title>
<style>
:root{--paper:#f6f4ed;--ink:#203c39;--rule:#c9cec4;--gold:#b78343}*{box-sizing:border-box}body{font:16px/1.7 "PingFang SC",sans-serif;margin:0;background:var(--paper);color:var(--ink)}main{width:min(94vw,1450px);margin:auto;padding-bottom:90px}nav,header,.row{display:flex;align-items:center;justify-content:space-between;gap:18px;flex-wrap:wrap}header{padding:24px 0;border-bottom:1px solid var(--rule)}a{color:inherit;text-underline-offset:5px}header a{text-decoration:none}a:hover{color:var(--gold)}h1,h2{font-family:"Songti SC","STSong",serif;font-weight:600;line-height:1.2;margin:0}h1{font-size:clamp(40px,6vw,86px)}h2{font-size:34px;margin-top:14px}h3{font-size:19px;margin:0 0 12px}small,b{letter-spacing:.13em;color:#936532;font:14px monospace}p{margin:10px 0 20px;max-width:50em}.intro{padding:42px 0 22px;align-items:flex-end}.intro p{margin:0;max-width:34em}.pair{display:grid;grid-template-columns:1.76fr 1fr;gap:1.4vw;align-items:end}.tri,.two{display:grid;grid-template-columns:repeat(3,1fr);gap:1.35vw}.two{grid-template-columns:repeat(2,1fr)}figure{margin:0}img,video{display:block;width:100%;background:#d6dacf}figcaption{font-size:14px;color:#48605a;padding:8px 0 13px}.pair aside{padding:10px 0}.pair+ .pair,section{margin-top:34px;border-top:1px solid var(--rule);padding-top:35px}.pair aside>figure img{aspect-ratio:16/9;object-fit:contain;background:#1d2d30}button,select{padding:9px 14px;border:1px solid var(--rule);color:inherit;background:transparent;font:inherit;cursor:pointer}button:hover{background:#deded1}.wipe{position:relative;overflow:hidden}.wipe .front{position:absolute;inset:0;clip-path:inset(0 0 0 var(--v,50%))}.wipe:after{position:absolute;top:0;height:100%;width:2px;background:#fff;content:"";left:var(--v,50%)}input{width:100%;accent-color:#9d753d}details{margin:18px 0}pre{background:#e9ebe3;overflow:auto;padding:20px}summary{cursor:pointer}.controls{margin:12px 0}.proof{font-size:15px}footer{border-top:1px solid var(--rule);padding-top:20px;margin-top:36px} @media(max-width:760px){.pair,.tri,.two{grid-template-columns:1fr}.pair aside{padding:0}.intro{padding-top:25px}header,nav{gap:13px}h2{font-size:27px}small{font-size:12px}}
.pair{align-items:center}.profiles{max-width:740px;margin:22px auto}.night{background:#102333;color:#f1eee1;padding:2vw}.night figcaption{color:#dbe2db}.night small{color:#f9b862}h1{font-size:clamp(31px,5vw,68px)}.pair figure{min-width:0}
.hero{display:grid;grid-template-columns:1fr 1fr;gap:10px}.hero figure:first-child{grid-column:1/-1}.hero figcaption{font-size:15px}.strip video{aspect-ratio:16/9}.strip{display:grid;grid-template-columns:1fr 1fr;gap:18px}.strip figure:first-child{grid-column:1/-1}.intro{padding:26px 0}small{display:inline-block;margin-top:7px}section{margin-top:23px}h2{margin-bottom:15px}@media(max-width:760px){.strip,.hero{grid-template-columns:1fr}}
</style><main><header><b>NULL SPACE　 /　 C8　 ·　 M5</b><nav><a href="#study">书斋</a><a href="#walk">跨窗录像</a><a href="#summit">塔前</a><a href="#compare">对比 M4</a><a href="#proof">验收</a></nav></header>
<div class="row intro" id="study"><h1>借景　/　一窗千里</h1><p>从书斋看出去，塔在云外。沿中线向前，脚下的石坪接到窗槛。跨过去，回头还能看见案上的灯。</p></div>"""
page+='<div class="hero">'+img('study.png','F1　/　窗前 2.4 米。看塔尖与松枝之间的空隙。',True)+img('writing.png','F2　/　文房与灯')+img('detail_render.png','Blender 近景　/　盆中园门、镜湖与复道')+'</div>'
page+='<section id="walk"><small>01　 /　 WALKTHROUGH</small><h2>走出去，再走回来</h2><p>首段用同一台玩家相机录制。先在窗前侧移，再直走、转身、退回书斋。跨窗时摄像机跟随角色，通路在接近窗框时出现。另两段分别看盆景和七层塔。</p><div class="strip">'
for i,(name,poster) in enumerate([('跨过窗槛，回头退回书斋','crossing'),('侧案与盆景','mini'),('走到塔前，回望来路','approach')],10):
    assert (dest/f'Walk{i}.mp4').is_file()
    page+=f'<figure><video controls playsinline preload="metadata" src="Walk{i}.mp4" poster="{poster}.png"></video><figcaption>{name}</figcaption></figure>'
page+='</div></section><section id="summit"><small>02　 /　 SUMMIT</small><h2>七层塔与云海</h2><div class="hero">'+img('approach.png','F8　/　沿石道看塔')+img('base.png','F9　/　首层门扇、檐下斗拱与灯')+img('behind.png','从塔坪回望书斋')+'</div></section>'
page+='<section><small>03　 /　 ALIGNMENT</small><h2>同一眼位，切换远近两塔</h2><p>下方每一排都是同一机位。左图只显示远塔，右图接上石坪并换成近塔。留意七层飞檐、塔刹和背景山线。</p><div class="two">'
for key,title in [('left','左移 62 厘米'),('right','右移 62 厘米')]:
    page+=img(key+'_match.png',title+'　/　远塔')+img(key+'_near.png',title+'　/　近塔')
page+='</div><div class="tri">'+img('seam.png','窗槛　/　两边同高')+img('pine.png','斜松　/　临水素台')+img('inside.png','F10　/　回望八角窗')+'</div></section>'
page+='<section id="compare"><small>04　/　VIEWPOINTS</small><h2>同一个位置，看两版</h2><div class="row controls"><select id="pick">'+''.join(f'<option value="{v}">{i+1:02}　{names[i]}</option>' for i,v in enumerate(compare))+"""</select><nav><button id="left">全看 M4</button><button id="mid">各一半</button><button id="right">全看 M5</button></nav></div>
<div class="wipe" id="wipe"><img id="before" src="before_C8_frame.png" alt="M4"><img id="after" class="front" src="C8_frame.png" alt="M5"></div>
<input type="range" value="50" id="pos" aria-label="分割线位置"><div class="row"><span>左侧　M4 两个隐藏世界</span><span>拖动滑杆</span><span>右侧　M5 一窗千里</span></div>
<script>
const byId=id=>document.getElementById(id);
const move=n=>{byId('pos').value=n;byId('wipe').style.setProperty('--v',n+'%')};
byId('pos').oninput=e=>move(e.target.value);
byId('pick').onchange=e=>{byId('before').src='before_'+e.target.value+'.png';byId('after').src=e.target.value+'.png';move(50)};
['left','mid','right'].forEach((id,i)=>byId(id).onclick=()=>move(100-50*i));
</script></section>
"""
page+='<section><small>BLENDER　 /　 CYCLES</small><h2>制作视图</h2><p>云海、山色与雾气在 Unity 中合成。正交图中隐藏了群山，方便核对窗槛、两座石坪和塔基的位置。</p><div class="hero">'+img('island_render.png','书斋到塔基　/　正交总览')+img('study_render.png','书斋　/　远塔')+img('pagoda_render.png','孤峰　/　近塔')+'</div></section>'
page+=f"""<section id="proof"><small>05　/　CHECKS</small><h2>验收记录</h2><p>七层塔高 24 米。远塔 {match['far_triangles']:,} 个三角面，近塔 {match['near_triangles']:,} 个。6 个 FBX 合计 {faces:,} 个三角面，含主园和互斥的远近塔。9 个机位的塔尖视线均通畅。{len(heights['samples'])} 处地面采样的最大高差为 {max(r['mm'] for r in heights['samples']):.2f} 毫米。</p>
<p class="proof"><a href="../M5.csv">6 组资产清单</a>　<a href="sections.svg">俯视与剖面</a>　<a href="heights.json">高差</a>　<a href="QA.json">Blender 检查与 {warnings} 条警告</a>　<a href="test.tsv">Unity 测试</a>　<a href="restart.tsv">重启读档</a></p>
<details><summary>展开 {len(checks)} 项实机记录</summary><pre>{html.escape(chr(10).join(checks))}</pre></details></section><footer><a href="../HANDOFF.md">操作与复现</a>　<a href="../Garden_V5_M5.blend">Blender 全景</a>　<a href="match.json">远近塔对齐</a></footer></main></html>"""
(dest/'index.html').write_text(page)
print(faces,warnings)

