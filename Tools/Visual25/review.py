"""Offline review. Images link to the original captures, with no generated or interpolated frames."""
from pathlib import Path
import csv,sys,html,statistics
from html.parser import HTMLParser
from urllib.parse import unquote
root=Path(sys.argv[1]).resolve()
def read(path):
    with (root/path).open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
def gallery(items):
    return '<div class="pair">'+''.join(f'<figure><a href="{p}"><img loading="lazy" src="{p}" alt="{s}"></a><figcaption>{s}</figcaption></figure>' for p,s in items)+'</div>'
def matrix(labels,rows):
    def cells(row,t):return '<tr>'+''.join('<'+t+'>'+html.escape(str(k))+'</'+t+'>' for k in row)+'</tr>'
    return '<div class="wide"><table>'+cells(labels,'th')+''.join(cells(r,'td') for r in rows)+'</table></div>'
def m(val):return f'{float(val):.2f}'
profiles=dict(default='1080p 默认',performance='1080p 性能',qhd='2560 × 1440',native='屏幕原生',scaled='原生输出，85% 渲染')
names=dict(ch1='小屋与大厅',ch3='两张票',ch4='阶梯教室',ch5='夜厅',ch6='门庭至大厅',ch7='113 至夜街')
page="""<!doctype html><html lang="zh-CN"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>NULL SPACE · V25 实机对照</title>
<style>
:root{color-scheme:dark;--cyan:#96e0db;--edge:#303a49}body{max-width:1180px;margin:0 auto;padding:38px 5vw 110px;background:#0d131c;color:#e9edea;font:16px/1.65 system-ui,sans-serif}
h1{font-size:clamp(26px,4vw,48px);letter-spacing:-.03em;line-height:1.22;margin:.5em 0}h2{font-size:24px;margin:2em 0 .6em;border-top:1px solid var(--edge);padding-top:1em}h3{font-size:18px}
small,figcaption,th{color:#a0b4c5;font-size:14px}a{color:var(--cyan);text-underline-offset:4px}
.pair{display:grid;grid-template-columns:repeat(2,1fr);gap:14px}figure{margin:0}img{display:block;width:100%;height:auto;background:#0b1017}figcaption{margin:.25em 0 .8em}
input{accent-color:var(--cyan);width:100%;margin:.8em 0}button{border:1px solid #526677;background:#142231;padding:8px 14px;color:white;margin:0 .3em .4em 0;border-radius:5px;cursor:pointer}
button:hover,button:focus{color:var(--cyan);border-color:currentColor}output{font-variant-numeric:tabular-nums;color:var(--cyan)}
.wide{overflow:auto;margin:1em 0}table{border-collapse:collapse;text-align:right;width:100%;font-variant-numeric:tabular-nums;white-space:nowrap}
td,th{padding:10px;border-bottom:1px solid var(--edge)}tr:hover{background:#142231}td:first-child,th:first-child{text-align:left}
@media(max-width:660px){.pair{grid-template-columns:1fr}body{padding-top:22px}}
</style><body><small>NULL SPACE　/　V25　·　M3　/　2026.12.13</small>
<h1>《折纸》章末，镜头越过屋顶</h1>
<p>拖动滑块查看同一帧。左边是原版，右边是 r2。原版有 7 帧几乎只剩屋顶，r2 的最高覆盖率为 42.76%。</p>
<div class="pair">"""
for group,label in [('base','原版'),('study','r2 拉远')]:
    path='PaperArc/'+group
    for i in range(1150,1311):assert (root/path/'raw'/f'frame_{i:06d}.jpg').is_file()
    page+=f'<figure><img id="{group}" src="{path}/raw/frame_001210.jpg" alt="{label}"><figcaption>{label} · <a href="{path}/play.mp4#t=38">播放章末</a>　<a href="{path}/coverage.csv">逐帧记录</a></figcaption></figure>'
page+='''</div><label for="frame">实机帧号　<output id="index">1210</output></label>
<input type="range" id="frame" min="1150" max="1310" value="1210">
<button data-id="1195">出口屋顶</button><button data-id="1210">相邻屋顶</button><button data-id="1243">拉远</button>
<a href="Paper/compare.jpg">查看第一版仍有遮挡的画面</a>
<script>
const bar=document.getElementById('frame')
function show(){
  document.getElementById('index').textContent=bar.value
  for(const name of ['base','study'])document.getElementById(name).src='PaperArc/'+name+'/raw/frame_'+bar.value.padStart(6,'0')+'.jpg'
}
bar.oninput=show
for(const b of document.querySelectorAll('button')) b.onclick=()=>{bar.value=b.dataset.id;show()}
</script>
<h2>六条 90 秒路线</h2>
<p>1080p 默认档，每条三次。帧时单位为毫秒，P95 和 P99 取三次中位数，长帧按三次合计。录像另跑。</p>'''
page+=matrix(['路线','P95','P99','三次峰值','超过 50 ms'],[[names[r['label']],m(r['p95']),m(r['p99']),r['peaks'].replace(' ',' / '),r['over50']] for r in read('m3/base/summary.csv')])
page+='<a href="m3/base/results.csv">查看 18 次计时</a><h2>歌剧院 113 号门</h2><p>每档三次，计时从门前开始。首绘帧时取首次绘制夜街后的下一帧间隔。每一组只在同一个包内比较。</p>'
rows=[]
for group,path in [('r1','checked'),('r2 第一组','recheck'),('r2 复测','quiet')]:
    for r in read(path+'/action/summary.csv'):
        rows.append([group,profiles[r['label']],m(r['firstDelta']),m(r['next5p95']),m(r['movementReadyMs']),r['over50']])
page+=matrix(['版本','画质','首绘帧时','随后 5 秒 P95','可移动信号','9 秒内超过 50 ms'],rows)
page+='<a href="checked/action/street.csv">四档分项</a>　<a href="recheck/action/street.csv">缩放第一组</a>　<a href="quiet/action/street.csv">缩放复测</a>'
page+='<h2>《两张票》移动中的虚线</h2><p>每档分析 88 组三帧。统一至 1080 像素高后对准相同视线，再比较亮度变化。对比度和细线粗细也会影响结果。</p>'
data=read('moving/lines/pan.csv')
rows=[]
for mode,label in profiles.items():
    selected=[r for r in data if r['profile']==mode and r['mode']=='common']
    assert len(selected)==88
    rows.append([label]+[f"{statistics.mean(float(r[key]) for r in selected)*factor:.4f}" for key,factor in [('isolated_20_rate',100),('over_30_rate',100),('contrast',1)]])
page+=matrix(['画质','孤立跳变率 %','相邻帧差超过 30 的占比 %','灰度标准差'],rows)
page+=gallery([('moving/lines/'+name+'/start.png',profiles[name]) for name in ['native','scaled']])
page+='<a href="moving/lines/pan.csv">逐帧数据</a>　<a href="moving/lines/">五档原始录像帧</a><h2>改键、暂停与读档</h2>'
page+=gallery([('pilot/controls/bind-zh/held.png','改键后按住 Page Down'),('pilot/controls/bind-en/held.png','英文、高对比度、减少动态'),('pilot/controls/pause/paused.png','暂停'),('pilot/controls/resize/narrow.png','切至 1280 × 960'),('load/resume25/continue.png','重启后读取独立存档'),('load/resume25/loaded.png','继续进入教学楼')])
page+='<h2>三个未默认启用的试验</h2><p>学校提前准备提示会拖慢入室。回昼减少了影桥重算，但整段帧时波动大。雪宿转身时长帧增加。</p>'
page+=gallery([('School/review/axis.jpg','学校选轴 · 左原版，右试验'),('Newton2/views/newton/day-bridge.png','回到白天后的影桥'),('Inn/shots/base/turn180.png','客房回望 · 原版'),('Inn/shots/study/turn180.png','客房回望 · 试验')])
page+='<a href="School/review/clocks.csv">学校</a>　<a href="Newton2/summary/medians.csv">致牛顿</a>　<a href="Inn/report/medians.csv">雪宿</a>　<a href="verify/auto.log">Unity 回归日志</a></body></html>'
class Check(HTMLParser):
    def handle_starttag(self,tag,attrs):
        for k,v in attrs:
            if k in ('href','src'):assert (root/unquote(v.split('#')[0])).exists(),v
Check().feed(page)
with (root/'index.html').open('x',encoding='utf8') as f:f.write(page)
