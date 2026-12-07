"""直接读取发布 FBX，以逐三角形测试确认 UV2 不重叠且 AO 顶点色仍在。"""
import importlib,sys,types,json,math
from collections import defaultdict
from pathlib import Path
this=Path(__file__).resolve().parent
pkg='io_scene_fbx'
package=types.ModuleType(pkg)
package.__path__=[str(next(Path('/Applications/Blender.app/Contents/Resources').glob('*/scripts/addons_core/io_scene_fbx')))]
sys.modules[pkg]=package
sys.dont_write_bytecode=True
parse=importlib.import_module(pkg+'.parse_fbx').parse
def child(el,name):
    return next(e for e in el.elems if e.id==name)
def prop(e,name):
    return child(e,name).props[0]
def cross(a,b,c): return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
def area_overlap(a,b):
    for tri in (a,b):
        for p,q in zip(tri,tri[1:]+tri[:1]):
            x,y=q[1]-p[1],p[0]-q[0]
            a0=[u*x+v*y for u,v in a];b0=[u*x+v*y for u,v in b]
            if min(max(a0),max(b0))-max(min(a0),min(b0))<=1e-10*math.hypot(x,y):return False
    return True
def run(file):
    root,_=parse(str(file),use_namedtuple=True)
    results=[]
    for ob in child(root,b'Objects').elems:
        if ob.id!=b'Geometry' or ob.props[2]!=b'Mesh':continue
        names=[e for e in ob.elems if e.id==b'LayerElementUV']
        e=next(v for v in names if prop(v,b'Name')==b'UV2_Lightmap')
        data=prop(e,b'UV');ids=prop(e,b'UVIndex')
        is_ao=any(prop(e,b'Name')==b'AO' for e in ob.elems if e.id==b'LayerElementColor')
        poly=prop(ob,b'PolygonVertexIndex')
        assert len(poly)==len(ids) and len(poly)%3==0 and all(value<0 if i%3==2 else value>=0 for i,value in enumerate(poly))
        trim=[]
        for i in range(0,len(poly),3):
            trim.append(tuple((data[2*j],data[2*j+1]) for j in ids[i:i+3]))
        bins=defaultdict(list);deg=violations=oob=0
        for i,t in enumerate(trim):
            if any(not (-1e-8<=u<=1+1e-8 and -1e-8<=v<=1+1e-8) for u,v in t):oob+=1
            if abs(cross(*t))<1e-13:deg+=1;continue
            a,b=round(min(x for x,y in t)*63),round(max(x for x,y in t)*63)
            c,d=round(min(y for x,y in t)*63),round(max(y for x,y in t)*63)
            ks=[(x,y) for x in range(a,b+1) for y in range(c,d+1)]
            seen={j for step in ks for j in bins[step]}
            violations+=sum(area_overlap(t,trim[j]) for j in seen)
            for step in ks:bins[step].append(i)
        results.append({'网格':ob.props[1].decode(errors='replace').split('\0',1)[0],'三角面':len(trim),'越界三角面':oob,'退化UV2三角面':deg,'UV2重复占面':violations,'AO顶点色存在':is_ao,'通过':not any([oob,deg,violations]) and is_ao})
    return results
if __name__=='__main__':
    r={f.stem:run(f) for f in sorted((this/'export').glob('*.fbx'))}
    (this/'UV2_AO_QA.json').write_text(json.dumps(r,ensure_ascii=False,indent=2)+'\n')
    failures=[(k,m) for k,ll in r.items() for m in ll if not m['通过']]
    print(len(r),'FBXs;',len(failures),'mesh exceptions')
    for row in failures:print(row)
