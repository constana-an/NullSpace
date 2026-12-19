"""Compare regenerated scene physics by semantic paths, not nondeterministic Unity scene fileIDs."""
from pathlib import Path
import re,sys
from collections import Counter
from decimal import Decimal
def collect(p):
 s=p.read_text()
 m=list(re.finditer(r'^--- !u!(\d+) &(-?\d+)(.*?)\n',s,re.M))
 obj={x[2]:(int(x[1]),s[x.end():m[i+1].start() if i+1<len(m) else len(s)].rstrip()) for i,x in enumerate(m)}
 def attr(s,k):
  m=re.search(r'^  '+re.escape(k)+r': (.+)$',s,re.M);return m.group(1) if m else ''
 def findid(s):
  m=re.search(r'fileID: (-?\d+)',s);return m.group(1) if m else '0'
 def ident(s,k):return findid(attr(s,k))
 def norm(s):
  return re.sub(r'(?<!\w)[+-]?\d*\.\d+(?:[eE][-+]?\d+)?',lambda m: str(Decimal(m[0]).quantize(Decimal('.00001')).normalize() or 0),s)
 go2t={ident(s,'m_GameObject'):k for k,(t,s) in obj.items() if t in (4,224) and ident(s,'m_GameObject')!='0'}
 def pref(k,child=''):
  s=obj[k][1]
  props=[]
  for j in re.finditer(r'^    - target: (.+)\n      propertyPath: (.+)\n      value:(.*)\n      objectReference: (.*)$',s,re.M):
   if j[2].startswith(('m_Local','m_Enabled','m_Layer','m_IsTrigger','m_Center','m_Size','m_Height','m_Radius','m_Convex','m_Cooking','m_IsActive','m_Mesh','m_Material','m_Name','m_IncludeLayers','m_ExcludeLayers')):
    props.append((j[1],j[2],norm(j[3].strip()),j[4]))
  parent=re.search(r'(?m)^    m_TransformParent: (.*)',s)
  return ('prefab',child,attr(s,'m_SourcePrefab'),tuple(sorted(props))),findid(parent[1]) if parent else '0'
 def chain(g):
  td=go2t.get(g)
  if not td:
   s=obj[g][1]
   v,pt=pref(ident(s,'m_PrefabInstance'),attr(s,'m_CorrespondingSourceObject'))
   return (v,)+from_transform(pt)
  return from_transform(td)
 def from_transform(t):
  if t=='0':return ()
  _,s=obj[t]
  g=ident(s,'m_GameObject')
  if g=='0':
   p,pt=pref(ident(s,'m_PrefabInstance'),attr(s,'m_CorrespondingSourceObject'))
   return (p,)+from_transform(pt)
  _,o=obj[g]
  fields=tuple(norm(attr(s,x)) for x in ('m_LocalPosition','m_LocalRotation','m_LocalScale'))
  return ((attr(o,'m_Name'),attr(o,'m_IsActive'),attr(o,'m_Layer'),*fields),)+from_transform(ident(s,'m_Father'))
 keep=(64,65,135,136,143,146); out=Counter()
 for k,(t,s) in obj.items():
  if t not in keep:continue
  gid=ident(s,'m_GameObject')
  lines=[norm(x.strip()) for x in s.splitlines() if not any(x.startswith('  '+y+':') for y in ('m_GameObject','m_PrefabInstance','m_PrefabAsset'))]
  out[(t,chain(gid),tuple(lines))]+=1
 return out
a,b=map(Path,sys.argv[1:])
for n in ('Assets/ModelCityP0/ModelCity_P0.unity','Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity'):
 x=collect(a/n);y=collect(b/n)
 print(f'{n}: {x.total()} previous; {y.total()} candidate; semantic exact matches {(x&y).total()} (positions rounded to five decimals).')
 if x!=y:
  for k,c in (x-y).most_common(9):print('old-only:',k[1][0],c)
  for k,c in (y-x).most_common(9):print('new-only:',k[1][0],c)
  raise SystemExit(2)
