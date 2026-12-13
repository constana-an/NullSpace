"""Run against the reopened Blend. Measure sample paths in authoring coordinates."""
from pathlib import Path
import bpy,json,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
P=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(P/'Garden_V5_M0.blend'))
scenes=sorted(bpy.data.scenes,key=lambda s:s.name)
assert len(scenes)==6
report=dict(units='Blender XYZ east north up in m',scenes={},paths={},shots={},apertures={})
trees={}
for i,s in enumerate(scenes,1):
    bpy.context.window.scene=s;bpy.context.view_layer.update()
    v=[];f=[];names=[]
    for o in s.objects:
        if o.type!='MESH':continue
        j=len(v);v.extend(o.matrix_world@p.co for p in o.data.vertices)
        for poly in o.data.polygons:
            f.append([a+j for a in poly.vertices]);names.append(o.name)
    report['scenes'][s.name]=dict(triangles=sum(len(x)-2 for x in f),meshes=sum(o.type=='MESH' for o in s.objects))
    trees[i]=(BVHTree.FromPolygons(v,f),names)
def ray(i,p,d=(0,0,-1),dist=5):
    b,n=trees[i];x,normal,index,r=b.ray_cast(Vector(p),Vector(d),dist)
    return (round(r,4),n[index]) if x is not None else (999,'void')
def path(i,name,pts):
    samples=0;errors=[];low=999;length=0
    for a,b in zip(pts,pts[1:]):
        a,b=Vector(a),Vector(b);d=(b-a).length;length+=d
        k=math.ceil(d/.12)
        tangent=(b-a).normalized()
        for j in range(k):
            p=a.lerp(b,(j+.5)/k);samples+=1
            for off in [0,-.35,.35]:
                x,y,z=p+Vector((-tangent.y*off,tangent.x*off,0))
                r,n=ray(i,(x,y,z+.47))
                if abs(r-.47)>.295 or n.startswith('D05'):
                    errors.append([round(x,2),round(y,2),'support',n,r]);continue
                top=z+.47-r
                h,t=ray(i,(x,y,top+.28),(0,0,1),8)
                low=min(low,h+.28)
                if h+.28<1.84:errors.append([round(x,2),round(y,2),'height',t,round(h+.28,3)])
    report['paths'][name]=dict(scene=i,points=pts,length=round(length,1),samples=samples,clearance=round(low,3) if low<999 else None,issues=len(errors),examples=errors[:6])
    print(name,samples,round(low,3),len(errors),errors[:3],flush=True)
entry=[(-21,-20.8,0),(-21,-12,0),(-24.5,-11,0),(-24.5,-5,0),(-24.5,-2,0),(-21,-2,0)]
west=[(-21,-.88,0),(-21,2.96,2),(-21,4.56,2),(-21,8.4,4),(-21,10,4)]
high=entry+west+[(-21,19.6,4),(-19.4,19.6,4),(-15.56,19.6,6),(-13.96,19.6,6),(-10.12,19.6,8),(-8.4,19.6,8),(-8.4,5.2,8),(4.4,5.2,8),(4.4,19.6,8),(23.4,19.6,8),(23.4,21.5,8)]
low=entry[:2]+[(-12.2,-12,0),(-12.2,2,0),(-6,2,0),(-6,13,0)]
bridge=[(0,-17,0),(0,-1,0),(6.4,-1,0),(6.4,3,0),(12.6,3,0),(12.6,-1,0),(21.2,-1,0)]
link=[(-21,10,4),(21.2,10,4),(21.2,14,4),(27.8,14,4),(27.8,12.8,4),(27.8,8.96,2),(27.8,7.36,2),(27.8,3.52,0)]
path(1,'low',low)
path(1,'high',high)
path(1,'moon',link)
path(2,'lake',bridge+[(21.2,-.88,0),(21.2,2.96,2),(21.2,4.56,2),(21.2,8.4,4),(21.2,10,4)])
path(3,'portal',[(23.4,19.6,8),(23.4,29,8)])
path(4,'leaf',[(-10,0,0),(10,0,0)])
path(5,'landing',[(0,-4.2,0),(0,3.2,0)])
path(6,'exterior',[(-50,-50,0),(-50,50,0),(50,50,0),(50,-50,0),(-50,-50,0)])
for o in scenes[0].objects:
    if o.type!='CAMERA' or not o.name.startswith('C8_'):continue
    x,y,z=o.location;d,n=ray(1,(x,y,z))
    report['shots'][o.name]=dict(eye=list(map(lambda x:round(x,3),o.location)),distance=d,surface=n)
    if abs(d-1.65)>.03:print('CAM',o.name,d,n)
for name,cx,cy,z in [('Moon',21.2,12,4),('Study',23.4,22,8)]:
    tests=0;hits=[]
    for i in range(25):
        for j in range(24):
            d,n=ray(1,(cx-1.2+i*.1,cy-.42,z+.001+j*.1),(0,1,0),.84);tests+=1
            if d<1:hits.append(n)
    report['apertures'][name]=dict(rays=tests,hits=len(hits));print(name,len(hits),set(hits))
report['arch_height']=[round(ray(1,(-6+x,10,.1),(0,0,1))[0]+.1,3) for x in [-1.2,-.35,0,.35,1.2]]
print(report['arch_height'])
print(report['scenes'])
(P/'review'/'Survey.json').write_text(json.dumps(report,ensure_ascii=False,indent=2))

# Mesh-plane intersections. Units are metres. The cuts are taken in the saved model.
from mathutils.geometry import intersect_line_plane
out=['<svg xmlns="http://www.w3.org/2000/svg" width="1440" height="1110" viewBox="0 0 1440 1110"><rect width="100%" height="100%" fill="#faf8ef"/><style>text{font-family:Arial,PingFang SC,sans-serif;fill:#1e4641;font-size:18px}.head{font-weight:bold;font-size:25px}.small{font-size:16px;fill:#855326}</style>']
def line(x,y,u,v,c='#264e4d',w=1.8):
    out.append(f'<path d="M{x:.2f} {y:.2f} L{u:.2f} {v:.2f}" stroke="{c}" stroke-width="{w}"/>')
def txt(x,y,t,cl=''):
    out.append(f'<text x="{x}" y="{y}" class="{cl}">{t}</text>')
txt(46,50,'借景    /    V5    +    M0                                         01    ·    剖面与净空','head')
line(45,74,1395,74)
def cut(label,axis,k,center,base,offset,bottom,scale,hw,hi,title,note,port=False):
    txt(offset-hw*scale,bottom-hi*scale-44,label+'    '+title,'head')
    txt(offset-hw*scale,bottom-hi*scale-15,note,'small')
    unit=1-axis
    def X(a):return offset+(a-center)*scale
    def Y(h):return bottom-(h-base)*scale
    for h in range(0,hi+1,1 if port else 2):
        line(offset-hw*scale,Y(base+h),offset+hw*scale,Y(base+h),'#d9d7c4',1)
        txt(offset-hw*scale-39,Y(base+h)+4,str(base+h),'small')
    k+=.003
    for o in scenes[0].objects:
        if o.type!='MESH':continue
        coords=[o.matrix_world@v.co for v in o.data.vertices]
        if min(v[axis] for v in coords)>k or max(v[axis] for v in coords)<k:continue
        for poly in o.data.polygons:
            edges=[]
            for i,j in poly.edge_keys:
                a,b=coords[i],coords[j]
                if (a[axis]-k)*(b[axis]-k)<0:
                    v=a.lerp(b,(k-a[axis])/(b[axis]-a[axis]))
                    edges.append((v[unit],v.z))
            edges.sort()
            for (x,y),(u,v) in zip(edges[0::2],edges[1::2]):
                if x>center+hw or u<center-hw or max(y,v)<base-.92 or min(y,v)>base+hi:continue
                line(X(max(center-hw,x)),Y(max(y,base-.92)),X(min(center+hw,u)),Y(max(v,base-.92)))
    if port:
        h=scale*2.2
        out.append(f'<rect x="{offset-h/2}" y="{bottom-h}" width="{h}" height="{h}" fill="#cc502a" opacity=".14"/>')
        out.append(f'<rect x="{offset-scale*1.2}" y="{bottom-scale*2.3}" width="{scale*2.4}" height="{scale*2.4}" fill="none" stroke="#bd5021" stroke-dasharray="5 4" stroke-width="2"/>')
        txt(offset-45,bottom-62,'2.2 × 2.2')
    else:
        x=X(center if axis==1 else -1.9);y=Y(base)
        line(x,y,x,y-1.8*scale,'#c74c22',6)
        line(x-12,y-1.65*scale,x+12,y-1.65*scale,'#c74c22',2)
cut('A',1,10,-6,0,375,480,26,11.8,13,'承廊石拱   /   Y = 10','拱心 3.40 m     ·     两侧 ±1.20 m 处净高 3.25 m')
cut('B',0,-21,4,0,1080,480,26,11.6,13,'西梯   /   X = −21','24 级     ·     踏深 0.32 m     ·     中间平台 1.60 m')
cut('C1',1,12,21.2,4,375,960,72,4.3,5,'青铜月门   /   Y = 12','圆心高 1.10 m     ·     内径 3.60 m',True)
cut('C2',1,22,23.4,8,1080,960,72,4.3,5,'书斋花窗   /   Y = 22','内对边 3.60 m     ·     下缘藏入台座',True)
txt(65,1080,'地面为标高基准，单位 m。橙线为 1.80 m 站高及 1.65 m 眼高，虚框为含余量的 2.40 m 方口。剖切平面偏移 3 mm，避开共面边。','small')
out.append('</svg>')
(P/'review'/'Sections.svg').write_text(''.join(out))

# Unoccluded sightline through both split marks, including an offset sample.
from bpy_extras.object_utils import world_to_camera_view
s=scenes[0]
cam=s.objects['Bridge_sight']
pins=[(-1.32,-11,1.704),(-.52,-4.6,1.8)]
def projection(camera):
    uv=[world_to_camera_view(s,camera,Vector(p)) for p in pins]
    return round(math.hypot((uv[0].x-uv[1].x)*1600,(uv[0].y-uv[1].y)*900),3)
a=projection(cam)
b=projection(s.objects['C8_bank'])
report['alignment']={'eye':list(cam.location),'marks':pins,'gap_m':6.4,'residual_px_1600x900':a,'bank_offset_px':b}
print('Alignment / offset',a,b)
(P/'review'/'Survey.json').write_text(json.dumps(report,ensure_ascii=False,indent=2))
assert not any(row['issues'] for row in report['paths'].values())
assert not any(row['hits'] for row in report['apertures'].values())
assert all(abs(row['distance']-1.65)<.031 for row in report['shots'].values())
assert a<.1 and b>10

