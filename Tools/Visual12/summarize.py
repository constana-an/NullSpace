#!/usr/bin/env python3
"""Summarise V12 tour runs: python3 summarize.py <dir-with-run-subdirs>... -> CSV on stdout."""
import re, sys, os, glob, statistics as st
rows=[]
def num(p, s, d=None):
    m=re.search(p, s); return float(m.group(1)) if m else d
for root in [a for a in sys.argv[1:] if not a.startswith('--')]:
    for d in sorted(glob.glob(os.path.join(root,'*'))):
        f=os.path.join(d,'run.log')
        if not os.path.isfile(f): continue
        s=open(f,errors='replace').read()
        meta=open(os.path.join(d,'meta.txt')).read() if os.path.exists(os.path.join(d,'meta.txt')) else ''
        valid = '[Tour] PASS' in s and 'invalid' not in meta
        name=os.path.basename(d)
        if 'transition' in s and 'mode=transition' in s:
            m=re.search(r'phase=advance .*?maxMs=([\d.]+)', s)
            rows.append(dict(run=name, route='transition', valid=valid,
              firstFrameMs=num(r'\[Tour\] transition .*firstFrameMs=([\d.]+)', s),
              advanceMaxMs=float(m.group(1)) if m else None,
              throughInitialMs=num(r'through=initial .*cpuMs=([\d.]+)', s),
              loadedToCameraMs=num(r'loadedToCameraMs=([\d.]+)', s),
              movementReadyMs=num(r'movementReadyMs=([\d.]+)', s),
              activationToUnloadMs=num(r'activationToUnloadMs=([\d.]+)', s), dir=d))
        elif '[Passage]' in s:
            m=re.search(r'phase=crossing .*?maxMs=([\d.]+)', s)
            g=lambda ph,k: num(r'phase=%s .*?%s=([\d.]+)'%(ph,k), s)
            rows.append(dict(run=name, route='opera', valid=valid,
              crossingMaxMs=float(m.group(1)) if m else None,
              sceneMs=num(r'sceneMs=([\d.]+)', s), inputMs=num(r'inputMs=([\d.]+)', s),
              streetP95=g('street','p95Ms'), courtP95=g('court','p95Ms'),
              streetMax=g('street','maxMs'), courtMax=g('court','maxMs'), dir=d))
keys=[]
for r in rows:
    for k in r:
        if k not in keys: keys.append(k)
keys=[k for k in keys if k!='dir']+['dir']
print(','.join(keys))
for r in rows: print(','.join('' if r.get(k) is None else str(r.get(k)) for k in keys))
# medians per tag (prefix before -transition/-opera); --all-rounds counts *-01 too
import collections
allr='--all-rounds' in sys.argv
groups=collections.defaultdict(list)
for r in rows:
    tag=re.split(r'-(transition|opera)-', r['run'])[0]
    if r['valid'] and (allr or not r['run'].endswith('-01')): groups[(tag,r['route'])].append(r)
for (tag,route),rr in sorted(groups.items()):
    out=[]
    for k in keys:
        v=[r[k] for r in rr if isinstance(r.get(k),float)]
        if v: out.append(f'{k}={st.median(v):.1f}(max {max(v):.1f})')
    print(f'# {tag} {route} n={len(rr)} median: '+' '.join(out), file=sys.stderr)
