"""Reconcile asset, lightmap, collision, test and performance records."""
from pathlib import Path
import csv,hashlib,collections,json,math,statistics,sys,re,shutil,html
w,d=map(Path,sys.argv[-2:])
dest=d/'review'
art=w/'Assets/_Project/Art'
m=art/'GardenM9'
def read(path):return json.loads(path.read_text())
def report(name,data):(dest/name).write_text(json.dumps(data,ensure_ascii=False,indent=2))
def table(path,head,rows):
    with path.open('w',encoding='utf-8-sig',newline='') as f:
        wr=csv.writer(f);wr.writerow(head);wr.writerows(rows)
def sha(file):return hashlib.sha256(file.read_bytes()).hexdigest()
def unique(r,key):return '、'.join(sorted(set(e[key] for e in r if e[key]))) or '实时'
inventory=read(d/'Inventory.json')
baseline=w/'Tools/Blender/ch8/garden/M8'
assert inventory['base']==sha(baseline/'Garden_V5_M8.blend')
old=read(baseline.parent/'M6'/'Inventory.json')
bank={e['name']:e for e in old['meshes']}
for e in read(baseline.parent/'M7'/'Inventory.json')['meshes']:
    bank[e['name']]=dict(**e,ids=[e['asset']])
for e in read(baseline/'Inventory.json')['meshes']+inventory['meshes']:
    key=e['name']
    if key not in bank:
        assert e['group'] in ('Carved','Foregate','Fronds','Kiln')
        bank[key]=dict(ids=[key.split('_')[3]])
    bank[key].update(e)
meshes=list(bank.values())
assert len(read(dest/'bakedMatch.json'))==153
assert len(read(dest/'colors.json'))==len(inventory['meshes'])
info=read(m/'GardenM9.json')
prior=read(art/'GardenM8/GardenM8.json')
heights=read(dest/'heights.json')
qa=read(dest/'QA.json')
assert qa['pass'] and len(qa['results'])==4
assert sum(r.get('triangles',0) for r in qa['results'])==sum(e['triangles'] for e in inventory['meshes'])
assert len(meshes)==279 and len(info['boxes'])==997 and len(info['paths'])==21
assert prior['boxes']==info['boxes'] and prior['paths']==info['paths']
before=read(w/'Tools/Blender/ch8/garden/M8/review/heights.json')
assert before['sha256']==heights['sha256']==hashlib.sha256(json.dumps(info['boxes'],sort_keys=True).encode()).hexdigest()
assert len(before['samples'])==len(heights['samples'])
diff=[dict(old=a,new=b) for a,b in zip(before['samples'],heights['samples']) if a!=b]
report('collision.json',dict(sha256=heights['sha256'],boxes=len(info['boxes']),paths=len(info['paths']),added=0,removed=0,changed=0,changedSamples=diff,sampleCount=len(heights['samples']),max_mm=max(x['mm'] for x in heights['samples'])))
for group in (art/'GardenM6',art/'GardenM7',art/'GardenM8',m):
    for e in read(group/'Hashes.json')['files']:assert e['hash']==sha(group/e['name'])
for filename in ['light.json','UV1.json']:shutil.copyfile(baseline/'review'/filename,dest/filename)
assets=[]
for row in list(csv.reader(open(w/'Documentation/GDD/c8/C8_Assets.csv',encoding='utf-8-sig')))[1:]:
    group=[e for e in meshes if row[0] in e['ids']]
    assert group
    assets.append(row[:5]+[unique(group,'group'),unique(group,'atlas'),len(group),sum(e['triangles'] for e in group),unique(group,'tone'),'已接入 M9 试玩'])
assert len(assets)==48
table(d/'M9.csv',['编号','首批','区域','资产族','制作对象','分区','静态光照','网格','三角面','材质','状态'],assets)
rows=[]
for g in sorted(set(e['group'] for e in meshes)):
    group=[e for e in meshes if e['group']==g]
    slots=len(set(e['tone'] for e in group))
    tris=sum(e['triangles'] for e in group)
    limit={'Garden':12,'Banks':12,'Turns':12,'Ring':3,'Slider':3}.get(g,8)
    state={'Foregate':'园外','PineGarden':'登顶','Crags':'山谷','Lanterns':'夜园','Night':'夜园','Glow':'夜园及水面副相机','Moon':'夜园及水面副相机','Stone':'山谷','Outer':'园外','Far':'远塔','Peak':'近塔','Summit':'登顶','Broken':'断桥','Joined':'已接桥'}.get(g,'主园')
    rows.append([g,state,len(group),tris,slots,limit,max(0,slots-limit),unique(group,'atlas'),unique(group,'tone'),sha(next(folder/(g+'.fbx') for folder in (m,art/'GardenM8',art/'GardenM7',art/'GardenM6') if (folder/(g+'.fbx')).exists()))])
table(dest/'zones.csv',['分区','显示条件','网格','三角面','材质种类','对照线','超出','光照图','材质','FBX SHA256'],rows)
warnings=[]
for r in qa['results']:
    for item in r['warnings']:
        notes={'fully enclosed':'封闭构件内还有细小几何体。','overlap':'平铺、重复使用的 UV0。静态光照另查 UV1。','back-to-back':'封闭的小构件在接合处留有内部贴面。','lowest point':'按共用世界原点装配，保留分区标高。','duplicate':'保留分件或贴合边界，继续排查可焊接的接缝。','flat colour':'Unity 按材质表着色。彩绘件另查顶点色。'}
        warnings.append([Path(r['file']).name,item,next(v for k,v in notes.items() if k in item)])
table(dest/'warnings.csv',['来源','原始警告','处理说明'],warnings)
files=[f for n in range(1,10) for f in (art/f'GardenM{n}').glob('*') if f.suffix in {'.png','.mat','.shader'} or n>=6 and f.suffix in {'.fbx','.json','.exr'}]
deps=files+[Path(str(f)+'.meta') for f in files]
report('dependencies.json',{str(f.relative_to(w)):sha(f) for f in sorted(deps)})
print(len(assets),len(meshes),len(warnings),len(diff),len(deps))
checks=(dest/'test.tsv').read_text().splitlines()+(dest/'restart.tsv').read_text().splitlines()
assert len(checks)==205 and all('\tPASS\t' in x for x in checks)
frames=list(csv.DictReader(open(dest/'frames.tsv'),delimiter='\t'))
assert len(frames)==1800
device=(dest/'device.txt').read_text().strip()
stats=[]
for id,label in [('glimpse','镜湖'),('arch','桥下'),('study','窗前叠化')]:
    for i,mode in enumerate(['关闭水面与门景','水面与岸景','仅采集门景','全开','全开，关闭主光阴影']):
        batch=[r for r in frames if r['shot']==id and int(r['mode'])==i]
        assert len(batch)==120
        def stat(key,p=.5,unit=1):
            a=sorted(float(r[key])/unit for r in batch if float(r[key])>0)
            if not a:return '—'
            if key in ('triangles','batches'):return f'{int(statistics.median(a)):,}'
            return round(statistics.median(a) if p==.5 else a[math.ceil(p*len(a))-1],2)
        stats.append([label,mode,stat('frame_ms'),stat('frame_ms',.95),stat('submit_ms'),stat('cpu_main_ms'),stat('gpu_ms'),sum(float(r['gpu_ms'])>0 for r in batch),
            stat('batches'),stat('triangles'),stat('texture_bytes',unit=1048576),sum(int(r['reflections']) for r in batch),sum(int(r['bank']) for r in batch)])
header=['机位','设置','P50 ms','P95 ms','提交 ms','CPU 主线程 ms','GPU ms','GPU 有效帧','批次','三角面','纹理 MiB','夜阁采集','岸景采集']
table(dest/'performance.csv',header,stats)
for r in stats:
    if r[1]=='全开':print(*r)
print('checks',len(checks))
compare=['C8_entry_sill','arrival','outer','court','C8_slide','fret','grove','willow','align','teahouse','glimpse','arch','loft','landing','study','survey']
names=['雨庭门楼','园外门楼','外墙','太湖石','滑窗','漏窗','竹院','柳岸','断桥','水榭','镜湖','桥下','高廊','夜园','书斋','全园']
for f in compare:
    shutil.copyfile(w/'Tools/Blender/ch8/garden/M8/review'/(f+'.png'),dest/('before_'+f+'.png'))
def fig(name,title):
    return f'<figure><a href="{name}.png"><img src="{name}.png" loading="lazy" alt="{title}"></a><figcaption>{title}</figcaption></figure>'
def video(n,key,title):
    return f'<figure><video src="Walk{n}.mp4" poster="{key}.png" preload="metadata" controls muted playsinline></video><figcaption>{title}</figcaption></figure>'

page="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>借景 · M9 檐下听雨</title>
<style>
:root{--paper:#f6f4ed;--ink:#203c39;--rule:#c9cec4;--gold:#b78343}*{box-sizing:border-box}body{font:16px/1.7 "PingFang SC",sans-serif;margin:0;background:var(--paper);color:var(--ink)}main{width:min(94vw,1450px);margin:auto;padding-bottom:90px}nav,header,.row{display:flex;align-items:center;justify-content:space-between;gap:18px;flex-wrap:wrap}header{padding:24px 0;border-bottom:1px solid var(--rule)}a{color:inherit;text-underline-offset:5px}header a{text-decoration:none}a:hover{color:var(--gold)}h1,h2{font-family:"Songti SC","STSong",serif;font-weight:600;line-height:1.2;margin:0}h1{font-size:clamp(40px,6vw,86px)}h2{font-size:34px;margin-top:14px}h3{font-size:19px;margin:0 0 12px}small,b{letter-spacing:.13em;color:#936532;font:14px monospace}p{margin:10px 0 20px;max-width:50em}.intro{padding:42px 0 22px;align-items:flex-end}.intro p{margin:0;max-width:34em}.pair{display:grid;grid-template-columns:1.76fr 1fr;gap:1.4vw;align-items:end}.tri,.two{display:grid;grid-template-columns:repeat(3,1fr);gap:1.35vw}.two{grid-template-columns:repeat(2,1fr)}figure{margin:0}img,video{display:block;width:100%;background:#d6dacf}figcaption{font-size:14px;color:#48605a;padding:8px 0 13px}.pair aside{padding:10px 0}.pair+ .pair,section{margin-top:34px;border-top:1px solid var(--rule);padding-top:35px}.pair aside>figure img{aspect-ratio:16/9;object-fit:contain;background:#1d2d30}button,select{padding:9px 14px;border:1px solid var(--rule);color:inherit;background:transparent;font:inherit;cursor:pointer}button:hover{background:#deded1}.wipe{position:relative;overflow:hidden}.wipe .front{position:absolute;inset:0;clip-path:inset(0 0 0 var(--v,50%))}.wipe:after{position:absolute;top:0;height:100%;width:2px;background:#fff;content:"";left:var(--v,50%)}input{width:100%;accent-color:#9d753d}details{margin:18px 0}pre{background:#e9ebe3;overflow:auto;padding:20px}summary{cursor:pointer}.controls{margin:12px 0}.proof{font-size:15px}footer{border-top:1px solid var(--rule);padding-top:20px;margin-top:36px} @media(max-width:760px){.pair,.tri,.two{grid-template-columns:1fr}.pair aside{padding:0}.intro{padding-top:25px}header,nav{gap:13px}h2{font-size:27px}small{font-size:12px}}
.pair{align-items:center}.profiles{max-width:740px;margin:22px auto}.night{background:#102333;color:#f1eee1;padding:2vw}.night figcaption{color:#dbe2db}.night small{color:#f9b862}h1{font-size:clamp(31px,5vw,68px)}.pair figure{min-width:0}
.hero{display:grid;grid-template-columns:1fr 1fr;gap:10px}.hero figure:first-child{grid-column:1/-1}.hero figcaption{font-size:15px}.strip video{aspect-ratio:16/9}.strip{display:grid;grid-template-columns:1fr 1fr;gap:18px}.strip figure:first-child{grid-column:1/-1}.intro{padding:26px 0}small{display:inline-block;margin-top:7px}section{margin-top:23px}h2{margin-bottom:15px}@media(max-width:760px){.strip,.hero{grid-template-columns:1fr}}
 .scroll{overflow-x:auto}table{font:14px/1.6 "PingFang SC",sans-serif;font-variant-numeric:tabular-nums;border-collapse:collapse;width:100%;white-space:nowrap}td,th{border-bottom:1px solid #c9cec4;text-align:right;padding:9px}td:nth-child(-n+2),th:nth-child(-n+2){text-align:left}tr.full{background:#dae8e0;font-weight:600}th{background:#203c39;color:white}.hero{grid-template-columns:1fr 1fr}.hero figure:first-child{grid-column:auto}.hero figure img{aspect-ratio:16/9}video{aspect-ratio:16/9}nav a{padding:3px}.links{display:flex;gap:18px;flex-wrap:wrap}.wide{max-width:75em}.txt{color:#55716c;font-size:14px}@media(max-width:760px){.hero{grid-template-columns:1fr}}
#compare{margin-top:0;padding:18px 0 0}#compare h2{display:inline-block;font-size:25px;margin:0 0 0 22px}
.wipe{cursor:ew-resize;touch-action:pan-y}.wipe:after{pointer-events:none}
.wipe img{user-select:none;-webkit-user-drag:none}#pos{cursor:ew-resize}
@media(max-width:680px){#compare h2{display:block;margin:8px 0}.controls nav{gap:4px}.controls button{font-size:14px;padding:6px 10px}}
</style><main><header><b>NULL SPACE　/　C8　·　M9</b><nav><a href="#compare">两版对比</a><a href="#detail">细节</a><a href="#tour">游园图</a><a href="#walk">走查</a><a href="#speed">帧耗时</a><a href="#proof">验收</a></nav></header>
<div class="row intro"><h1>借景　檐下听雨</h1><p>拖动画面对比 M8 和 M9，下拉菜单可切换 16 个机位。<br>试玩时按 1 到雨庭，按 9 回园外。</p></div>"""
page+='<section id="compare"><small>01　/　VIEWPOINTS</small><h2>同一个位置，看两版</h2><div class="row controls"><select id="pick">'+''.join(f'<option value="{v}">{i+1:02}　{names[i]}</option>' for i,v in enumerate(compare))+"""</select><nav><button id="left">全看 M8</button><button id="mid">各一半</button><button id="right">全看 M9</button></nav></div>
<div class="wipe" id="wipe"><img id="before" src="before_C8_entry_sill.png" alt="M8"><img id="after" class="front" src="C8_entry_sill.png" alt="M9"></div>
<input type="range" value="50" id="pos" aria-label="分割线位置"><div class="row"><span>左侧　M8 一窗千里</span><span>拖动滑杆</span><span>右侧　M9 檐下听雨</span></div>
<script>
const byId=id=>document.getElementById(id);
const move=n=>{byId('pos').value=n;byId('wipe').style.setProperty('--v',n+'%')};
const wipeBox=byId('wipe');
function drag(e){
 const r=wipeBox.getBoundingClientRect();
 move(Math.min(100,Math.max(0,Math.round(100*(e.clientX-r.left)/r.width))));
}
wipeBox.onpointerdown=e=>{wipeBox.setPointerCapture(e.pointerId);drag(e)};
wipeBox.onpointermove=e=>{if(wipeBox.hasPointerCapture(e.pointerId))drag(e)};
byId('pos').oninput=e=>move(e.target.value);
byId('pick').onchange=e=>{byId('before').src='before_'+e.target.value+'.png';byId('after').src=e.target.value+'.png';move(50)};
['left','mid','right'].forEach((id,i)=>byId(id).onclick=()=>move(100-50*i));
</script></section>
"""
page+='<section id="detail"><small>02　/　DETAILS</small><h2>檐下与墙根</h2><div class="two">'+fig('roundels','门楼　/　瓦当与滴水')+fig('rainbed','雨庭　/　蕨叶和鸢尾')+fig('lime','园外　/　白墙上的水迹')+fig('fret','竹院　/　压顶瓦与垂藤')+'</div></section>'
model=read(dest/'map.json')
page+='''<style>.tour{display:grid;grid-template-columns:1.8fr 1fr;gap:2vw;align-items:center}.plot{position:relative;isolation:isolate}.plot svg{position:absolute;inset:0;width:100%;height:100%;pointer-events:none}.pin{position:absolute;transform:translate(-50%,-50%);border:1.5px solid #fff8ea;background:#1f4746;color:white;border-radius:100%;padding:0;width:clamp(22px,2.4vw,34px);aspect-ratio:1;line-height:1;font:600 13px Georgia;box-shadow:0 1px 5px #132c31aa}.pin:hover,.pin.sel,.routes .sel{background:#a14628;color:white}.routes{display:flex;flex-wrap:wrap;gap:4px;padding:8px 0 12px}.routes button{border-radius:2px;font-size:14px;padding:5px 10px}.tour h3{font:600 26px "Songti SC",serif;margin:6px 0 8px}.tour p{font-size:15px}.tour aside{min-width:0}.tour aside img{aspect-ratio:16/9}.tour article{min-width:0}@media(max-width:870px){.tour{grid-template-columns:1fr}.tour aside{display:grid;grid-template-columns:1fr 1fr;gap:12px}}@media(max-width:550px){.tour aside{display:block}.routes button{padding:4px 7px}}</style>
<section id="tour" style="margin:0;padding-top:13px"><div class="tour"><article><div class="plot"><img src="garden.png" alt="借景主园轴测图"><svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">'''
for k,pts in model['paths'].items():
    coords=' '.join(f'{x},{y}' for x,y in pts)
    page+=f'<g id="track-{k}" style="display:none"><polyline points="{coords}" stroke="#48280e" stroke-width="5.5" vector-effect="non-scaling-stroke" fill="none"/><polyline points="{coords}" stroke="#ffd599" stroke-width="3.5" vector-effect="non-scaling-stroke" fill="none" stroke-dasharray="9 3"/></g>'
page+='</svg>'
pins=[('court','石孔藏叶','从门楼走进雨庭。看向太湖石里的小叶按 E，能走进石中山谷。'),('C8_slide','竹院滑窗','靠近铜把按 E，滑窗开始移动。再按一次，可以让窗格停在半途。'),('align','视错断桥','站在铜板上，把两处朱砂记号对齐，再按 E 接通断桥。'),('arch','桥下仰望','沿低路走进拱下。记住头顶这段廊，登上高处再回望。'),('glimpse','镜湖夜阁','水面借来另一座园子。向下看灯阁，按 E 走到夜园的灯下。'),('loft','叠檐复道','向下能看见刚走过的水岸。沿高路继续，尽头是书斋。'),('index','月门刻度','靠近转环，每按一次 E 转动九十度，观察铜刻度的位置。'),('study','一窗千里','视线穿过八角窗。直走踏上石坪，再回头看书斋。')]
for i,(key,title,desc) in enumerate(pins,1):
    x,y=model['shots'][key]
    page+=f'<button class="pin" style="left:{x}%;top:{y}%" data-key="{key}" data-title="{i:02}　{title}" data-desc="{desc}" aria-label="{title}">{i}</button>'
page+='</div><div class="routes">'
for key,name in [('none','隐藏路线'),('low','低路'),('high','高路'),('moon','月门'),('lake','过湖')]:
    page+=f'<button data-route="{key}">{name}</button>'
page+='''</div></article><aside><div><small>03　/　PLAYER VIEW</small><h3 id="place"></h3><p id="description"></p></div><a id="fullView"><img id="player" alt="玩家视角"></a></aside></div>
<p class="txt wide">点编号切换实机画面。底图是 Blender 主园模型，隐藏了远山和其他空间。金线标出玩家控制器走过的路线，穿过屋顶的线段表示廊下通道。<a href="garden.png">轴测大图</a>　<a href="overview.png">实机俯视</a></p></section>
<script>
const el=id=>document.getElementById(id);
const pins=document.querySelectorAll('.pin');
pins.forEach(p=>p.onclick=()=>{
 pins.forEach(q=>q.classList.toggle('sel',q===p));
 el('place').textContent=p.dataset.title;el('description').textContent=p.dataset.desc;
 el('player').src=el('fullView').href=p.dataset.key+'.png';
 el('player').alt=p.dataset.title;
});
const routes=document.querySelectorAll('[data-route]');
routes.forEach(r=>r.onclick=()=>{
 document.querySelectorAll('.plot g').forEach(g=>g.style.display=g.id==='track-'+r.dataset.route?'':'none');
 routes.forEach(b=>b.classList.toggle('sel',b===r));
});
routes[0].click();pins[0].click();
</script>'''
shutil.copyfile(w/'Documentation/GDD/c8/Borrowed-Scenery-V5.png',dest/'V5.png')
page+='<details><summary>查看 V5 定稿与 M9 主园模型</summary><div class="two">'+fig('V5','V5　/　章节定稿，合并了多个空间')+fig('garden','M9　/　主园实模，隐藏了另外三个空间')+'</div></details>'
page+='<section id="walk"><small>04　/　WALKTHROUGH</small><h2>三处借景与月门</h2><div class="two">'
for n,k,t in [(7,'glimpse','一池双园　/　从水下灯阁到夜园'),(8,'ridge','一石万山　/　从石孔到叶桥'),(9,'index','月门　/　转过四个刻度再通过'),(10,'study','一窗千里　/　直走跨窗，再转身折返')]:page+=video(n,k,t)
page+='</div></section>'
page+=f"""<section id="speed"><small>05　/　FRAME TIME</small><h2>同一路径，逐项开关</h2>
<p class="wide">{html.escape(device)}　·　Unity 开发包，离屏渲染，每帧回读 1 像素等待 GPU 完成。每项预热 24 帧，再左右移动采样 120 帧。绿色行是全开。书斋在跨窗位置采样，这里需要同时渲染远近两景。</p><div class="scroll"><table><thead><tr>"""
page+=''.join('<th>'+c+'</th>' for c in header)+'</tr></thead><tbody>'
for row in stats:
    page+=('<tr class="full">' if row[1]=='全开' else '<tr>')+''.join('<td>'+str(c)+'</td>' for c in row)+'</tr>'
page+='''</tbody></table></div><p class="txt wide">耗时单位为毫秒。帧间隔列给出中位数和第 95 百分位。耗时、批次、面数与纹理列取有效值中位数。GPU 有效计时样本较少，仅作参考。提交列计至提交渲染命令为止。帧间隔含等待和回读，不等于全屏游戏帧率。门景指夜阁副相机，岸景指水面映出的白天园林。仅采集时隐藏水面，全开时显示水面并采集门景。破折号表示计数器没有返回有效值。</p>
<div class="links"><a href="performance.csv">耗时表</a><a href="frames.tsv">同步帧记录</a><a href="colors.json">网格回读</a><a href="bakedMatch.json">静态网格核对</a><a href="bothTowers.png">双塔重合测试截图</a></div></section>'''
page+=f"""<section id="proof"><small>06　/　CHECKS</small><h2>验收与交接</h2>
<p class="wide">与 M8 相比，997 个碰撞盒和 21 条路线都没有变化。308 个采样点的最大高差为 25.83 毫米。本次导出的模型经 Blender 检查，有 {len(warnings)} 条警告，逐条说明见下表。分区材质仍有超预算项。</p>
<div class="links"><a href="../M9.csv">48 组资产</a><a href="zones.csv">分区预算</a><a href="sections.svg">俯视与剖面</a><a href="collision.json">碰撞差异</a><a href="heights.json">高差</a><a href="match.json">塔尖与檐口</a><a href="QA.json">Blender 检查</a><a href="warnings.csv">警告明细</a><a href="UV1.json">光照 UV</a><a href="light.json">烘焙记录</a><a href="dependencies.json">依赖哈希</a></div>
<details><summary>展开 {len(checks)} 条实机记录</summary><pre>{html.escape(chr(10).join(checks))}</pre></details></section><footer><a href="../HANDOFF.md">操作与复现步骤</a>　·　C8 独立试玩</footer></main></html>"""
(dest/'index.html').write_text(page)
