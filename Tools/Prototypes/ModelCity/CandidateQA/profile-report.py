import sys,csv,re,statistics as st,math
from pathlib import Path
root=Path(sys.argv[1]); text=[]
def pctl(a,f):
 a=sorted(a);return a[math.ceil(len(a)*f)-1]
expected={'canyon':(10,'penW'),'glass':0,'sun':3,'north':6,'outside':21}
def summarize(path):
 runs=list(csv.DictReader((path/'frames.csv').open()))
 assert len(runs)==600 and [int(x['frame']) for x in runs]==list(range(1,601)),path
 x=[float(r['wall_ms']) for r in runs];assert all(t>0 for t in x)
 cpu=[float(r['engine_cpu_ms']) for r in runs if float(r['engine_cpu_ms'])>0]
 gpu=[float(r['engine_gpu_ms']) for r in runs if float(r['engine_gpu_ms'])>0]
 return st.median(x),pctl(x,.95),pctl(x,.99),max(x),sum(a>33.333 for a in x),sum(a>=50 for a in x),len(cpu),len(gpu)
lines=['# Mac 实测：固定机位转视角','',
 'Apple M3 MacBook Air（24 GB）；独立原生 Metal 窗口、正常阴影，禁用垂直同步与帧率上限。两个窗口分辨率的取景路径相同。每组先预热至少 90 帧和 1.6 秒，再测 600 个相邻呈现间隔；计时结束后才截图。测的是渲染窗口帧间隔，不是纯 GPU 耗时或全章运行时；未将加载、后台/低电量和首通的人为停留混入。','',
 '| 场景 | 分辨率 | 中位 (ms) | P95 (ms) | P99 (ms) | 最慢 (ms) | >33.3 ms | ≥50 ms |',
 '|---|---|---:|---:|---:|---:|---:|---:|']
names={'canyon':'Q04 铅笔峡谷','glass':'Q05 亚克力阶梯入口','sun':'Q06 人造太阳对岸','north':'Q07 北馆高处','outside':'结尾外层工作台'}
counts=[]
for scene in names:
 for res in ('1280x800','800x500'):
  p=root/f'{scene}-{res}-normal'; result=summarize(p)
  md,p95,p99,mx,hi,slow,cpu,gpu=result
  assert 'PASS:' in (p/'p3u-profile.txt').read_text() and res in (p/'p3u-profile.txt').read_text()
  counts.append((cpu,gpu))
  lines.append(f'| {names[scene]} | {res} | {md:.2f} | {p95:.2f} | {p99:.2f} | {mx:.2f} | {hi}/600 | {slow}/600 |')
if any(x or y for x,y in counts):
 lines.extend(['','引擎 CPU/GPU 帧统计有效条数（表格顺序）：'+', '.join(f'{x}/{y}' for x,y in counts)+'。表内仍只使用时钟墙耗。'])
else:
 lines.extend(['','该构建没有返回可靠的引擎 CPU/GPU 分项数据；不据此推断 GPU 余量。'])
body='\n'.join(lines)+'\n';(root/'Mac帧时间实测.md').write_text(body)
print(body)
