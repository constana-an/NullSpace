"""Build a local review page from the measurements produced by check.py."""
from pathlib import Path
import json
P=Path(__file__).resolve().parent/'review'
data=json.loads((P/'Survey.json').read_text())
def photo(f,t):
    assert (P/(f+'.png')).exists()
    return f'<figure><a href="{f}.png"><img src="{f}.png" alt="{t}"></a><figcaption>{t}</figcaption></figure>'
def grid(*rows):return '<div class="grid">'+''.join(photo(*r) for r in rows)+'</div>'
def compare(a,b,label,other):
    return f'<div class="swap"><button aria-pressed="true">{label}</button><button aria-pressed="false">{other}</button><div>{photo(a,label)}</div><div hidden>{photo(b,other)}</div></div>'
out="""<!DOCTYPE html><html lang="zh-CN"><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>借景 · M0 空间走查</title>
<style>*{box-sizing:border-box}body{margin:0;background:#f5f2e9;color:#213c3b;font:16px/1.75 system-ui,sans-serif}main{width:min(1120px,92%);margin:46px auto}h1,h2{font-family:'Songti SC',serif}h1{font-size:clamp(32px,5vw,55px);line-height:1.1;margin:14px 0}h2{margin:55px 0 8px;padding-top:14px;border-top:1px solid #a4ad9a}small{letter-spacing:.14em;color:#92512d}img{display:block;width:100%;height:auto}figure{margin:0}figcaption{font-size:14px;color:#49605c;margin:6px 0 16px}a{color:#387468}button{color:#203933;background:none;border:1px solid #9aa899;padding:10px 13px;margin:0 6px 10px 0;font-size:15px;cursor:pointer}button[aria-pressed=true]{background:#244848;color:white}.grid{display:grid;grid-template-columns:1fr 1fr;gap:14px}.map{position:relative}.map svg{position:absolute;inset:0;width:100%;height:100%;pointer-events:none}p{max-width:57em}nav a{display:inline-block;margin-right:16px}nav{margin-bottom:18px}@media(max-width:680px){.grid{grid-template-columns:1fr}main{margin:24px auto}}</style><main>
<small>NULL SPACE　 /　 BORROWED SCENERY　 /　 V5　·　M0</small>
<h1>借景　空间走查</h1><p>先看主园的三层关系，再到桥边找两枚半环。点图查看原始渲染。所有画面均来自 Blender 灰盒，状态切换只用于比较。</p>
<nav><a href="#path">路线</a><a href="#match">断桥</a><a href="#walk">人眼视角</a><a href="#other">园外与异景</a><a href="#cut">剖面</a><a href="../Garden_V5_M0.blend" download>Blender 源文件</a></nav>"""
out+=photo('01_Axon','主园 64 × 48 m　/　入口左下，书斋右上，复道跨越低路。模型右上方远塔超出本图范围。')
out+='<h2 id="path">01　沿同一座园林走两遍</h2><p>点击路线名查看实际采样线。线条覆盖在屋顶上，表示俯视投影。断桥接通路线用另一场景检测，此处保留原始桥缝供对照。</p>'
routes=[('high','高路','#b53417'),('low','低路','#005b76'),('moon','月门折返','#653792'),('lake','接桥后','#146244')]
out+=''.join(f'<button data-id="{id}" aria-pressed="{str(id=="high").lower()}">{t} · {data["paths"][id]["length"]} m</button>' for id,t,c in routes)
out+='<div class="map"><img src="01_Top.png" alt="俯视图"><svg viewBox="0 0 1280 990">'
for id,t,c in routes:
    pts=[(640+x*1280/92,495-y*1280/92) for x,y,z in data['paths'][id]['points']]
    s=' '.join(f'{x:.1f},{y:.1f}' for x,y in pts)
    mode='block' if id=='high' else 'none'
    out+=f'<g id="{id}" style="display:{mode}" fill="none" stroke-linejoin="round"><polyline points="{s}" stroke="#fff" stroke-width="11"/><polyline points="{s}" stroke="{c}" stroke-width="6"/><circle cx="{pts[0][0]}" cy="{pts[0][1]}" r="10" fill="white" stroke="{c}" stroke-width="5"/><circle cx="{pts[-1][0]}" cy="{pts[-1][1]}" r="11" fill="{c}" stroke="white" stroke-width="3"/></g>'
out+='</svg></div><p>空心点为起点，实心点为终点。高路经竹院、西梯和上层复道进入书斋。低路沿西岸从石拱下穿过。</p>'
out+='<h2 id="match">02　断桥的两枚半环</h2><p>先从侧岸看，再站到黄铜标记上。玩家移到指定位置时，远近半环会合成一个圆。下方第二组保持同一镜头，切换接桥前后。线索已经可以在三维空间中复现，自动判定和桥段变化尚未接入。</p>'
out+=compare('01_C8_bank','01_Bridge_sight','侧岸 · 错开','观察点 · 合圆')
out+=compare('01_C8_gap','02_C8_gap','桥头 · 未接','桥头 · 接通')
out+='<h2 id="walk">03　从雨庭到书斋</h2>'
out+=grid(('01_C8_entry_sill','门外看太湖石'),('01_C8_rock_leaf','孔中长叶是山谷的尺度线索'),('01_C8_slide','花窗与第一跑石阶'),('01_Junction','抬高机位检查上下层交叉'),('01_C8_under','桥下看铜色拱石'),('01_C8_over','廊上沿主轴看向月门一侧'),('01_C8_return','向下看见栈道铜条'),('01_C8_ring','月门采用右侧固定把手'))
out+=compare('01_C8_frame','03_C8_frame','书斋 · 借远塔','书斋 · 接上塔坪')
out+='<h2 id="other">04　独立空间试排</h2>'
out+=grid(('01_C8_threshold','靠近窗槛，检查余量与远塔位置'),('06_Outer','园外另建，绕行试线约 400 m'),('04_Valley','叶桥的玩家视角'),('04_Stone_Axon','石中山水，叶桥长 12 m'),('05_Night','夜园试摆三扇灯窗和入口'),('01_C8_return','白昼湖岸与返程地标'))
out+='<h2 id="cut">05　剖面与验证范围</h2><a href="Sections.svg"><img src="Sections.svg" alt="石拱、西梯、月门、八角窗剖面"></a><p>从重开的模型中提取截线。8 段路线每隔至多 0.12 m，取中心和两侧点测支撑与上方净空。门窗另各取 600 条射线。尚未验证 Unity 角色碰撞、跳跃、机关逻辑和水面渲染。</p><a href="Survey.json">打开逐项测量记录</a></main>'
out+="""<script>for(const btn of document.querySelectorAll('[data-id]'))btn.onclick=()=>{for(const b of document.querySelectorAll('[data-id]')){b.setAttribute('aria-pressed',b===btn);document.getElementById(b.dataset.id).style.display=b===btn?'block':'none'}};for(const g of document.querySelectorAll('.swap')){const buttons=g.querySelectorAll('button');buttons.forEach((b,i)=>b.onclick=()=>{buttons.forEach((a,j)=>a.setAttribute('aria-pressed',i===j));g.querySelectorAll(':scope > div').forEach((el,j)=>el.hidden=i!==j)})}</script></html>"""
(P/'index.html').write_text(out)

