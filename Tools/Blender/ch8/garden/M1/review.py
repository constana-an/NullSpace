from pathlib import Path
import json,sys,html,re
root=Path(sys.argv[1]);d=root/'review'
info=json.loads((root/'FBXCheck.json').read_text())
shots=json.loads((root/'art/Views.json').read_text())['shots']
tests=(d/'test.tsv').read_text().splitlines()
check=json.loads((d/'BlenderQA.json').read_text())
assert check['pass'] and all('\tPASS\t' in t for t in tests)
heights=json.loads((d/'heights.json').read_text())['samples']
names=['门内望庭','太湖石与叶','花窗滑轨','拱下低路','廊上回看','正看断桥','侧看断面','月门与侧柄','八角窗借塔','靠近窗槛']
notes=['深色石头与亮门已经能分开。第一眼能发现叶子吗？','石孔有纵深。叶片在近处才清楚。','向右偏航 8°，让右端的拉手留在画内。','上层柱子遮住了一侧拱脚。看行进方向是否仍然明确。','留意栏杆缺口。看完低路，再从这个角度找同一座拱。','先看桥头两道铜条，再找远岸的对应位置。','横移能看出两截桥的高差。水面目前只标范围。','视线改为水平，顶部红色刻度和右侧固定把手同时入画。','机位向窗前移 0.95 米，避开身后墙体。塔刹落在窗框内。','从右侧接近，检查侧案和窗槛是否挤占去路。']
def pic(n,label):
    return f'<figure><a href="{n}"><img loading="lazy" src="{n}" alt="{label}"></a><figcaption>{label}</figcaption></figure>'
s="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>借景 · M1 样板评审</title>
<style>
*{box-sizing:border-box}body{background:#f5f3ed;color:#203d3c;margin:0;font:16px/1.7 "PingFang SC",sans-serif}main{max-width:1520px;margin:auto;padding:0 4vw 70px}header{display:grid;grid-template-columns: .8fr 1.4fr;gap:4vw;align-items:center;background:#193835;color:#e9e5d6;padding:4vw}header img{display:block;width:100%}h1,h2{font-family:"Songti SC",serif;font-weight:600;line-height:1.2}h1{font-size:clamp(48px,6vw,96px);margin:.22em 0}h2{font-size:32px;margin:55px 0 12px}h3{margin:26px 0 6px;font-size:20px}small{font:13px monospace;color:#c3a979;letter-spacing:.12em}a{color:inherit;text-underline-offset:4px}nav{display:flex;gap:22px;flex-wrap:wrap;padding:22px 0;border-bottom:1px solid #bbc8bb}.grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:1vw}.two{grid-template-columns:1fr 1fr}.four{grid-template-columns:repeat(4,minmax(0,1fr))}figure{margin:0}img,video{width:100%;display:block;background:#d7d9d2}figcaption{font-size:14px;padding:6px 0;color:#54675f}p{max-width:52em}aside{border-top:1px solid #c4c8bb;padding:15px 0;margin-top:34px}details{margin:20px 0}summary{cursor:pointer}pre{overflow:auto;background:#eaeae1;padding:18px;color:#2a534c}.grid img{aspect-ratio:16/9;object-fit:contain}article{padding:5px 0 16px;border-bottom:1px solid #d8d6ca}article p{margin:0 0 12px;color:#425952}@media(max-width:750px){header,.grid,.two,.four{grid-template-columns:1fr}header{padding:28px 5vw}nav{gap:12px}h2{font-size:26px}}
</style>
<header><div><small>NULL SPACE　/　C8　　M1</small><h1>借景</h1><p>站在书斋里，远塔刚好落进八角窗。<br>往前走一步，窗外的山路接到脚下。</p><p>本轮评审只看视线、尺度和通行。<br>模型使用八种临时纯色材质。</p></div><a href="C8_frame.png"><img src="C8_frame.png" alt="书斋框景"></a></header><main>
<nav><a href="#reels">三段走查</a><a href="#shots">十个机位</a><a href="#states">机关前后</a><a href="#data">尺寸和测试</a><a href="../HANDOFF.md">试玩与复现</a></nav>
<h2 id="reels">三段走查</h2><p>Unity 试玩包按固定时间步驱动玩家，每秒采集 20 帧。第二、三段在分区之间切镜，方便比较动作前后。它们展示样板中的移动与机关，未串联整章谜题。</p><div class="grid">"""
for i,(name,poster) in enumerate([('进门、靠近石孔、回望门楼','C8_rock_leaf'),('侧移对齐、过桥、从高廊回看','align'),('转动月门、跨窗、原路退回','summit')],1):
    s+=f'<figure><video preload="none" controls playsinline poster="{poster}.png" src="Walk{i}.mp4"></video><figcaption>0{i}　{name}</figcaption></figure>'
s+='</div><h2 id="shots">十个机位</h2><p>前两列共用眼位和 75° 垂直视场角。左列用碰撞盒重建灰盒，所以看不到水面、远山等无碰撞物。右列沿用第五章的美术参照。点图查看原尺寸。</p>'
for i,v in enumerate(shots[:10]):
    a=v['name']
    s+=f'<article><h3>{i+1:02}　{names[i]}</h3><p>{notes[i]}</p><div class="grid">'+pic(a+'_base.png','碰撞灰盒')+pic(a+'.png','M1 代理件')+pic(Path(v['ref']).name,'第五章参照')+'</div></article>'
s+='<h2 id="states">机关前后</h2>'
for title,imgs in [('断桥的两枚半环',[('align','对齐后按 E'),('joined','接通后移开视线仍可过桥')]),('滑扇行程',[(f'slide{i}',str(i*.8)+' 米') for i in range(3)]),('内环转动，侧柄固定',[(f'gate{i}',str(i*90)+'°') for i in range(4)]),('书斋到塔坪',[('summit','窗外已接通'),('return','从塔坪回看书斋')]),('独立样段',[('stone','山谷叶桥'),('night','夜园落点'),('outer','外围院门')])]:
    s+='<h3>'+title+'</h3><div class="grid '+{2:'two',3:'',4:'four'}[len(imgs)]+'">'+''.join(pic(a+'.png',b) for a,b in imgs)+'</div>'
s+=f"""<h2 id="data">尺寸和测试</h2><p>全部状态合计 {sum(info['triangles'].values()):,} 个三角面，{info['objects']} 个网格，{info['boxes']} 个碰撞盒。八条路线均走通。断桥双向共起跳 108 次，未落到对岸。</p>
<p>三维模型与碰撞面抽测 {len(heights)} 处，最大高差 {max(x['mm'] for x in heights):g} 毫米。叶桥中央的叶脉略高于通行面。</p>
<div class="grid two">{pic('survey.png','主园和远景台架')}{pic('sections.svg','点开俯视与两处剖面')}</div>
<details><summary>查看 {len(tests)} 项实机记录</summary><pre>{html.escape(chr(10).join(tests))}</pre></details>
<aside><a href="test.tsv">实机数据</a>　<a href="heights.json">高差明细</a>　<a href="BlenderQA.json">Blender 质检与警告</a>　<a href="../Garden_V5_M1.blend">Blender 源文件</a></aside></main></html>"""
(d/'index.html').write_text(s)
print('review ready',len(s))

