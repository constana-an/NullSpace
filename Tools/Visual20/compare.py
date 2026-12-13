"""Offline comparison. Images are unaltered player output."""
from pathlib import Path
from html import escape
import json, sys
o=Path(sys.argv[1])
config=json.loads((o/'selection.json').read_text())
def url(s):
    assert (o/s).stat().st_size>0,s
    return escape(s)
html="""<!DOCTYPE html><html lang="zh-CN"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1"><title>悖论圣殿 · V20 外景试拍</title>
<style>
*{box-sizing:border-box}body{background:#0a131f;color:#f6f2eb;font:16px/1.68 -apple-system,BlinkMacSystemFont,system-ui;margin:0 auto;padding:30px 4vw 96px;max-width:clamp(900px,calc((100vh - 244px) * 16 / 9 + 8vw),1590px)}
h1,h2,h3,p{margin:0}h1{font-size:clamp(28px,4vw,52px);font-weight:580;letter-spacing:.025em}
header{color:#d6b589;letter-spacing:.18em;font-size:13px}
p{color:#becbd9;margin:.4em 0 1em;max-width:100%}
nav{position:sticky;top:0;z-index:3;display:flex;gap:1.5em;white-space:nowrap;overflow:auto;padding:13px 0;border-bottom:1px solid #394550;background:#0a131ff7}
a{color:#ebc697;text-underline-offset:5px}nav a{text-decoration:none}
section{margin-top:48px;scroll-margin:68px}
h2{font-size:clamp(20px,2vw,28px);font-weight:520}
.view{aspect-ratio:16/9;position:relative;isolation:isolate;--x:19%;background:#132131;overflow:hidden}
img{position:absolute;width:100%;height:100%;inset:0}
.before{clip-path:inset(0 calc(100% - var(--x)) 0 0)}
label:before,label:after{position:absolute;top:3%;background:#091521cf;color:white;letter-spacing:.08em;font-size:13px;padding:4px 12px}
label:before{content:'原景';left:2%}label:after{content:'试拍';right:2%}
input{position:absolute;inset:0;width:100%;height:100%;opacity:0;margin:0;cursor:ew-resize;touch-action:pan-y}
.view:focus-within{outline:2px solid #deb884}
i{display:block;height:100%;left:var(--x);position:absolute;border-left:2px solid #ffeed1;pointer-events:none}
i:after{content:'‹  ›';position:absolute;top:48%;left:-20px;text-align:center;font:22px/36px system-ui;background:#111b29df;border:1px solid #ffeed1;border-radius:50%;width:36px;height:36px;color:#fff}
.links{margin:10px 0;display:flex;flex-wrap:wrap;gap:18px;align-items:center}
button{background:#142134;color:#e1eafa;font:inherit;border:1px solid #415163;border-radius:4px;cursor:pointer;padding:3px 12px}
button:hover{border-color:#d6b589}video{background:#000;width:100%;max-height:77vh}
@media(max-width:640px){body{font-size:14px;padding:18px 3vw 60px}nav,.links{gap:12px}section{margin-top:30px}label:before,label:after{padding:2px 7px;font-size:12px}i:after{top:40%}}
</style>
<header>NULL SPACE　/　V20　 ·　美术试拍</header>
<h1>悖论圣殿 · 峡谷水城</h1>
<p>同一台 Mac、同一个测试包、同一机位。左侧为原景，右侧为试拍。拖动竖线或用方向键对照。大图为 1080p 实机原图。</p><nav>"""
for id,title,desc in config['views']:html+=f'<a href="#{id}">{title}</a>'
html+='<a href="#walk">走动录像</a><a href="#cost">计时</a></nav>'
for n,(id,title,desc) in enumerate(config['views'],1):
    old=url(config['base']+'/'+id+'.png')
    new=url(config['study']+'/'+id+'.png')
    html+=f'''<section id="{id}"><h2>{n:02d}　{title}</h2><p>{desc}</p>
<div class="view"><img src="{new}" alt="{title}试拍"><img class="before" src="{old}" alt="{title}原景">
<label><input type="range" aria-label="{title}对照位置" min="0" max="100" value="19"></label><i></i></div>
<div class="links"><button data-pos="100">看原景</button><button data-pos="50">对半</button><button data-pos="0">看试拍</button><a href="{new}">试拍大图</a><a href="{old}">原景大图</a></div></section>'''
html+='<section id="walk"><h2>沿途看外景</h2><p>每秒 30 帧，固定步长，无声。脚本控制行走和转身。每段从玩家能站立的位置开始，段内连续录像。实际帧时间见下方独立计时。</p>'
for clip,title,*control in config['clips']:
    original=url(control[0] if control else str(Path(clip).parent)+'Off/'+Path(clip).name)
    html+=f'<h3>{title}</h3><video controls playsinline preload="metadata" src="{url(clip)}"></video><div class="links"><button class="speed">半速回放</button><a href="{url(clip)}">打开录像</a><a href="{original}">原景录像</a></div>'
html+='</section><section id="cost"><h2>实测开销</h2><p>'+escape(config['perf'])+'</p><a href="'+url('timing.csv')+'">走动计时</a>　<a href="'+url('door.csv')+'">过门计时</a>　<a href="time/">逐帧记录</a></section>'
html+="""<script>
for(const input of document.querySelectorAll('input')){
 const view=input.closest('.view');
 input.oninput=()=>{view.style.setProperty('--x',input.value+'%');view.querySelector('i').hidden=false;
 view.querySelector('i').style.visibility=(input.value==0||input.value==100)?'hidden':'visible';
 view.querySelector('label').style.visibility=(input.value==0||input.value==100)?'hidden':'visible';
 input.style.visibility='visible'};
 for(const b of view.parentElement.querySelectorAll('button'))b.onclick=()=>{input.value=b.dataset.pos;input.oninput()}
}
for(const b of document.querySelectorAll('.speed'))b.onclick=()=>{const v=b.parentElement.previousElementSibling;v.playbackRate=v.playbackRate === 1 ? 0.5 : 1;b.textContent=v.playbackRate==1?'半速回放':'恢复原速'}
</script></html>"""
if config.get('second'):
    html=html.replace('峡谷水城','峡谷水城 · 第二轮').replace('原景','上轮').replace('试拍','本轮')
    html=html.replace('美术本轮','外景对照').replace('外景本轮','外景对照')
    html=html.replace('</section><script>', '<br><a href="'+url('stairs.csv')+'">楼梯亮度</a>　<a href="'+url('review/check.jpg')+'">两次换幕与过门</a></section><script>')
    html=html.replace('同一台 Mac、同一个测试包、同一机位。','每组画面在同一台 Mac 上用相同的程序和机位拍摄。')
    extra=[]
    for path,title in [('launch/passage/walk.mp4','从 113 号门走到水庭并回望（study5）'),
                       ('early.csv','三种加载方式的过门计时（study5）')]:
        if (o/path).is_file():
            extra.append(f'<a href="{url(path)}">{title}</a>')
    if extra:
        html=html.replace('</section><script>', '<div class="links">' + ''.join(extra) + '</div></section><script>')
if config.get('third'):
    # Keep the two independent histories legible. The grids are contact sheets
    # from the player. A second click opens each original full-resolution frame.
    html=html.replace('峡谷水城','峡谷水城 · 第三轮').replace('原景','上轮').replace('试拍','本轮')
    html=html.replace('美术本轮','外景与歌剧院').replace('外景本轮','第三轮外景')
    html=html.replace('同一台 Mac、同一个测试包、同一机位。','同机位实拍，均用 study7。')
    if (o/'clean.csv').is_file():
        html=html.replace('href="timing.csv">走动计时', 'href="'+url('clean.csv')+'">走动计时（补测后）</a>　<a href="timing.csv">首批计时')
    html=html.replace('<nav>', '<nav><a href="#opera">歌剧院</a><a href="#walk">走动录像</a>').replace('<a href="#walk">走动录像</a><a href="#cost">','<a href="#cost">')
    html=html.replace('</style>', '''.stage{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:16px 8px;margin-bottom:24px}
.stage img{position:static;display:block;height:auto;aspect-ratio:16/9;margin:0 0 5px}
.stage a{font-size:14px;text-decoration:none}
.stage a:hover{text-decoration:underline}
@media(max-width:720px){.stage{grid-template-columns:1fr 1fr}}
</style>''')
    panels='<section id="opera"><h2>歌剧院 · 从包厢走廊到下层水庭</h2>'
    for text,views in config['opera']:
        panels+='<p>'+escape(text)+'</p><div class="stage">'
        for source,label in views:
            path=url(source+'.png')
            panels+=f'<a href="{path}"><img src="{path}" alt="{escape(label)}">{escape(label)}</a>'
        panels+='</div>'
    panels+='</section>'
    html=html.replace('<section id="walk">',panels+'<section id="walk">')
    extras=[('stairs.csv','回程台阶'),('upper.csv','上半段读数'),('review.csv','换幕与继续'),('review/compare1.jpg','西侧与柱廊对照')]
    for path,title in [('repeat/time/terraces4/test.csv','上轮补测'),('repeat/time/ridge4/test.csv','本轮补测'),('hitch.csv','超过 25 毫秒的帧')]:
        if (o/path).is_file():
            extras.append((path,title))
    html=html.replace('</section><script>', '<div class="links">'+''.join(
        f'<a href="{url(path)}">{title}</a>' for path,title in extras)+'</div></section><script>')
with (o/'index.html').open('x') as f:
    f.write(html)
