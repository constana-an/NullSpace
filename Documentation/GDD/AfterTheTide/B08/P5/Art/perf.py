import csv,statistics,sys,math
from pathlib import Path
p=Path(sys.argv[1])
def summary(data):
 if not data:return ['n/a']*3
 data.sort()
 return [round(q,3) for q in [statistics.median(data),data[math.ceil(.95*len(data))-1],data[math.ceil(.99*len(data))-1]]]
with open(p/'Summary.csv','w',newline='') as out:
 w=csv.writer(out)
 w.writerow(['run','count','seconds','frame_median','frame_p95','frame_p99','cpu_median','cpu_p95','cpu_p99','gpu_median','gpu_p95','gpu_p99','allocated_MiB','reserved_MiB','adjacent_over50','cpu_samples','gpu_samples'])
 for f in sorted(p.glob('Cafe[123].csv')):
  rows=list(csv.DictReader(open(f)))
  get=lambda k:[float(r[k]) for r in rows if float(r[k])>0]
  a,b,c=[get(k) for k in ['frame_ms','cpu_ms','gpu_ms']]
  pairs=sum(min(x,y)>50 for x,y in zip(a,a[1:]))
  result=[f.stem,len(rows),rows[-1]['s'],*summary(a),*summary(b),*summary(c),round(max(get('allocated_bytes'))/2**20,2),round(max(get('reserved_bytes'))/2**20,2),pairs,len(b),len(c)]
  w.writerow(result);print(result)
