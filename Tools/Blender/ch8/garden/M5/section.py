"""Compare the model surfaces in the saved .blend to the level boxes, in metres."""
import bpy,sys,json,hashlib
from pathlib import Path
from mathutils.bvhtree import BVHTree
base=Path(sys.argv[-1])
bpy.ops.wm.open_mainfile(filepath=str(base/'Garden_V5_M5.blend'))
data=json.loads(((base/'art/GardenM5.json' if (base/'art/GardenM5.json').exists() else Path(sys.argv[-2])/'Assets/_Project/Art/GardenM5/GardenM5.json')).read_text())
boxes=data['boxes'];dst=base/'review'
models={}
for c in bpy.data.collections:
    verts=[];fs=[]
    for o in c.objects:
        if o.type!='MESH':continue
        i=len(verts)
        verts.extend(tuple((o.matrix_basis@v.co)) for v in o.data.vertices)
        fs.extend(tuple(i+j for j in f.vertices) for f in o.data.polygons)
    if verts:models[c.name]=(verts,fs,BVHTree.FromPolygons(verts,fs))
def ext(b):
    return [[c+t*d/2 for c,d in zip(b['center'],b['size'])] for t in (-1,1)]
checks=[]
for name,g,x,z,h in [
    ('near lip','Garden',0,-11.12,0),('far lip','Broken',.8,-4.47,.4),
    ('joined','Joined',0,-7,0),('under','Garden',-6,10,0),('upper','Garden',-6,10,4),
    ('stair 01','Garden',-21,-.72,1/6),('stair 12','Garden',-21,2.8,2),
    ('stair 24','Garden',-21,8.24,4),('moon','Garden',21.2,12,4),
    ('sill','Garden',23.4,22.36,8),('cross','Summit',23.4,22.44,8),('peak','Summit',23.47,31.05,8),
    ('passage','Turns',-11,13.05,0),('pavilion','Banks',6.4,3.04,0),
    ('plank','Banks',3.7,-1,0),('outside','Outer',0,-50,0),('doorway','Outer',0,-48.02,0),
    ('night','Night',0,1,0),('landing','Night',0,-5.6,0),('west wing','Night',-5.38,-.8,0),('east wing','Night',5.38,1,0),
    ('paper','Night',0,5.2,0),('west','Stone',-10,0,0),('east','Stone',10,0,0),
    ('mirror','Banks',6.4,-1.69,0),('index','Garden',21.2,9.13,4)
]+[('window strip','Garden' if z<22.4 else 'Summit',23.4+x,z,8) for x in [-.62,0,.62] for z in (19.6,20.85,21.5,21.97,22.17,22.39,22.42,23.22,25.34,27.13)]+[('ridge','Summit',23.46,z,8) for z in (27.36,33.44,35.62,48.42,61.27,61.84,64.86)]+[('leaf','Stone',i*.25,z,0) for i in range(-24,25) for z in (-1.17,-.77,0,.77,1.17)]:
    top=max(b[1] for a,b in (ext(hit) for hit in boxes if hit['group']==g or (g in ('Turns','Banks') and hit['group']=='Garden')) if a[0]<=x<=b[0] and a[2]<=z<=b[2] and b[1]<=h+.15)
    v=models[g][2].ray_cast((x,z,h+.15),(0,0,-1))[0]
    if v is None and g=="Banks":v=models["Garden"][2].ray_cast((x,z,h+.15),(0,0,-1))[0]
    assert v is not None,(name,g,x,z)
    checks.append(dict(id=name,group=g,x=x,z=z,proxy=round(v.z,5),collision=top,mm=round(abs(v.z-top)*1000,2)))
(dst/'heights.json').write_text(json.dumps(dict(sha256=hashlib.sha256(json.dumps(boxes,sort_keys=True).encode()).hexdigest(),samples=checks),indent=2))
print('MAX_MM',max(r['mm'] for r in checks))
assert max(r['mm'] for r in checks)<=30
svg=['<svg xmlns="http://www.w3.org/2000/svg" width="1440" height="1260" viewBox="0 0 1440 1260"><rect width="100%" height="100%" fill="#faf7ef"/>']
def label(x,y,s,size=17):
    svg.append(f'<text x="{x}" y="{y}" font-size="{size}" font-family="PingFang SC,sans-serif" fill="#224643">{s}</text>')
label(44,49,'借景    /    M5      模型与碰撞对照',27)
label(805,47,'墨线是模型，铜色是碰撞。蓝线标出两处剖切位置。')
label(44,98,'01     主园俯视   ·   北向上')
def line(pts,color,w=1):
    st=' '.join('%.2f,%.2f'%p for p in pts)
    svg.append(f'<polyline points="{st}" fill="none" stroke="{color}" stroke-width="{w}"/>')
main=('Garden','Shore','Banks','Bamboo','Turns','Broken','Slider','Window','Ring')
def plan(x,z):return 720+16*x,509-16*z
for n in range(-32,33,4):line([plan(n,-24),plan(n,24)],'#e5e2d8')
for n in range(-24,25,4):line([plan(-32,n),plan(32,n)],'#e5e2d8')
for g in main:
    vs,fs,_=models[g];edges=set()
    for f in fs:
        for i,j in zip(f,f[1:]+f[:1]):
            if (j,i) in edges:continue
            edges.add((i,j))
            a,b=vs[i],vs[j]
            if abs(a[0]-b[0])+abs(a[1]-b[1])>.38:
                line([plan(*a[:2]),plan(*b[:2])],'#345651',.5)
for hit in boxes:
    if hit['group'] not in main:continue
    (x,y,z),(u,v,w)=ext(hit)
    line([plan(a,b) for a,b in [(x,z),(x,w),(u,w),(u,z),(x,z)]],'#c07638',1)
for x,z1,z2,key in [(-6,.5,16,'A'),(0,-17,-1,'B')]:
    line([plan(x,z1),plan(x,z2)],'#1482af',3);a,b=plan(x,z2);label(a+7,b,key,20)
for i,(x,left,right,title) in enumerate([(-6,0,16,'A    承廊拱  /  X = −6 m'),(0,-17,-1,'B    断桥  /  X = 0 m')]):
    start=52+708*i;label(start,937,title,21)
    def sec(z,y):return start+(z-left)*38,1184-y*28
    for y in (0,4,8):
        line([sec(left,y),sec(right,y)],'#b4c3be')
        label(start+617,1188-y*28,str(y)+' m',14)
    for g in main:
        vs,fs,_=models[g]
        for f in fs:
            pts=[]
            for a,b in zip(f,f[1:]+f[:1]):
                p,z,y=vs[a];q,w,v=vs[b]
                if (p<=x<q or q<=x<p):
                    t=(x-p)/(q-p);pts.append(sec(z+t*(w-z),y+t*(v-y)))
            if len(pts)==2 and all(start<=a<=start+608 and b>=949 for a,b in pts):
                line(pts,'#183f39',2.7)
    for b in boxes:
        if b['group'] not in main:continue
        (a,y,z),(u,v,w)=ext(b)
        if a<=x<=u and z>=left and w<=right and v<8.4:
            line([sec(j,k) for j,k in [(z,y),(w,y),(w,v),(z,v),(z,y)]],'#c07638',1)
label(52,1242,'沿 Z 轴向北看剖面。水面只做定位，不参与碰撞。')
(dst/'sections.svg').write_text(''.join(svg)+'</svg>')
