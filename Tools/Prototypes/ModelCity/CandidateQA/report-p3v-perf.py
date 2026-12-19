from pathlib import Path
import sys,csv,statistics,math
new,old,where=map(Path,sys.argv[1:])
lines=['# P3V 图形抽查 · Apple M3 MacBook Air', '',
 '原生 Metal 窗口、1280×800、原有正常阴影，垂直同步关闭，帧率不限。每个测点预热后测 600 个 Unity 帧尾间隔。无媒体转码与 Unity 重新生成同时跑；不计读盘转场，不把时钟间隔解释为送显 FPS 或纯 GPU 时长。对照 P3U 先前同机位已封存数据。','',
 '| 测点 | P3U P95 | P3V P95 | 本轮最大值 |', '|---|---:|---:|---:|']
def nums(path):
 with path.open() as f:
  vals=sorted(float(a['wall_ms']) for a in csv.DictReader(f))
 assert len(vals)==600
 return (statistics.median(vals),vals[569],vals[593],vals[-1],sum(t>=50 for t in vals))
for one,zh in (('sun','人造太阳对岸'),('north','北馆高处'),('outside','尾声外层工作台')):
 x=nums(old/f'{one}-1280x800-normal'/'frames.csv')
 y=nums(new/one/'frames.csv')
 lines.append(f'| {zh} | {x[1]:.2f} ms | {y[1]:.2f} ms | {y[3]:.2f} ms |')
 (new/one/'summary.txt').write_text(f'{zh}: p50={y[0]:.2f} p95={y[1]:.2f} p99={y[2]:.2f} max={y[3]:.2f} frames>=50ms={y[4]}\n')
where.write_text('\n'.join(lines)+'\n')
print('\n'.join(lines))
