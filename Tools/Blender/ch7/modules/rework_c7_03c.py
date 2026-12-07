"""从本轮基线更新椅背、挂衣，并沿原剧院路径生成可直接放置的整段栏杆。"""
import ast
import inspect
import json
import math
import sys
from collections import defaultdict
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

D=Path(__file__).resolve().parent
W=D/'.03c'
sys.dont_write_bytecode=True
sys.path.insert(0,str(D))
import rework_c7_03b as prior
from c7_03b_common import Geometry, atlas_uv, bake_ao, bind_images, image_file, pipeline, triangulate
from c7m_mesh_cleanup import nondegenerate_uv
from verify_c7_03b import check_mesh, imported, nodes

S=bpy.context.scene
M=bpy.data.materials
TARGETS={}
P='SM_C7_'

def write(name, value):
    (W/name).write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n')

def get(key,lod):
    name=f'{P}{key}_LOD{lod}'
    c=bpy.data.collections[name]
    c.hide_viewport=c.hide_render=False
    root=next(o for o in c.objects if o.type=='EMPTY' and not o.parent)
    TARGETS[name]=(root,list(c.objects))
    return c,root

def velvet():
    m=M['M_C7M_OxbloodVelvet_03b_Seats']
    y,x=np.mgrid[:768,:768]/767
    local=(y*2)%1
    seam=np.minimum.reduce([x,1-x,local,1-local])
    fiber=(.085*np.sin(293*x*math.tau+4*y)+.055*np.sin(319*x*math.tau-6*y)
          +.04*np.cos(213*x*math.tau+7*y))*(.61+.39*np.sin(38*y+x*7)**2)
    direction=.89+.18*np.sin(21*x+9*y)+.13*np.cos(26*y-2*x)+.11*np.sin(9*x+4*y)
    tuft=np.exp(-(((x-.50)/.08)**2+((local-.76)/.065)**2))
    effect=(direction+fiber)*(1-.42*np.exp(-seam*22)-.10*np.exp(-((seam-.067)/.018)**2)-.23*tuft)
    rgb=np.where((y<.50)[:,:,None],pipeline.rgba('96233D')[:3],pipeline.rgba('A42845')[:3])
    a=image_file(W,'T_C7M_StallVelvet',rgb*effect[:,:,None])
    r=image_file(W,'T_C7M_StallVelvet_Roughness',np.repeat((.79+.16*fiber+.10*(1-effect))[:,:,None],3,2),True)
    bind_images(m,a,r,sheen=0)
    return m

def seat_uv(o, fabric):
    me=o.data
    uv=me.uv_layers[0]
    isseat='Pivot' in o.name
    double='Double' in o.name
    for p in me.polygons:
        if me.materials[p.material_index]!=fabric:continue
        xc=(.405 if p.center.x>0 else -.405) if double and not isseat else 0
        for li in p.loop_indices:
            v=me.vertices[me.loops[li].vertex_index].co
            u=.5+(v.x-xc)/(.54 if isseat else .535)
            t=.5+((v.y+.216)/.51 if isseat else (v.z-.772)/.62)
            uv.data[li].uv=(max(.014,min(.986,u)), .02+.467*max(.015,min(.985,t))+(0 if isseat else .495))
    nondegenerate_uv([o])

def seatback(o,lod):
    me=o.data
    mats=list(me.materials)
    wood=next(i for i,m in enumerate(mats) if m.name=='M_C7M_Walnut')
    velvet=next(i for i,m in enumerate(mats) if 'Velvet' in m.name)
    # 只筛既有固定网格内的木背壳；侧板、扶手、黄铜牌和翻座都原样保留。
    links=defaultdict(list)
    for i,j in (e.vertices for e in me.edges):
        links[i].append(j);links[j].append(i)
    unused=set(range(len(me.vertices)))
    excluded=set()
    while unused:
        queue=[unused.pop()]
        for i in queue:
            for j in links[i]:
                if j in unused:
                    unused.remove(j);queue.append(j)
        vs=[me.vertices[i].co for i in queue]
        if max(v.z for v in vs)>1.05 and min(v.z for v in vs)<.50 and min(v.y for v in vs)>.205:
            excluded.update(queue)
    assert excluded, o.name
    faces=[p for p in me.polygons if p.vertices[0] not in excluded]
    keep=sorted({i for p in faces for i in p.vertices})
    g=Geometry()
    lut={i:j for j,i in enumerate(keep)}
    g.add([tuple(me.vertices[i].co) for i in keep], [tuple(lut[i] for i in p.vertices) for p in faces],
          [p.material_index for p in faces],[p.use_smooth for p in faces])
    for x in ((-.405,.405) if 'Double' in o.name else (0,)):
        outline=[(-.273,-.237),(-.218,-.304),(.218,-.304),(.273,-.237),(.273,.238),(.216,.304),(-.216,.304),(-.273,.238)]
        rows=[]
        ca,sa=math.cos(-.11),math.sin(-.11)
        for y, dx, dz in ((-.043,.95,.96),(-.025,1,1),(.028,1,1),(.049,.912,.917)):
            rows.append([(x+u*dx,.282+y*ca-v*dz*sa,.772+y*sa+v*dz*ca) for u,v in outline])
        n=len(outline)
        g.rows(rows,[wood]*(n*3)+[wood,velvet],sharp_bands=(0,2))
    mesh=g.mesh(me.name+'_03c',mats)
    o.data=mesh
    triangulate(mesh)
    atlas_uv(o)

def update_seats():
    f=velvet()
    for k in ('StallSeat','StallSeat_Double'):
        for lod in (0,1):
            c,r=get(k,lod)
            for o in c.objects:
                if o.type!='MESH':continue
                if o.parent==r:seatback(o,lod)
                seat_uv(o,f)
            bake_ao(c.objects,.135)
    return f

def coat_setup():
    # 从原造型派生，仅改衣摆轮廓与内折；其余款式特征沿用。
    source=inspect.getsource(prior.garment)
    changes={
       '(.78*math.cos((6+alt)*flow)+.32*math.cos(3*flow+.48))':
          '(.78*math.cos((6+alt)*flow)*(1-.74*fallen**6)+.32*math.cos(3*flow+.48))',
       '(.013*math.cos(5*a+.7)+.010*math.sin(3*a))*fallen**5':
          '(.0048*math.cos(2*a+.7)+.0024*math.sin(3*a))*fallen**5',
       'x*.91,y*.90,z+dz':'x*.953,y*.948,z+dz',
       'inset(rows[0],.018)':'inset(rows[0],.029)',
       '-.009 if .045<abs(x)<.097 else -.004':'(-.009 if .045<abs(x)<.097 else -.004)-(.013 if lod else 0)',
       'back = [(x,y+.007,z) for x,y,z in lap]':'back = [(x,y+(.028 if lod else .007),z) for x,y,z in lap]',
    }
    for a,b in changes.items():
        assert source.count(a)==1,a
        source=source.replace(a,b)
    ns=prior.__dict__.copy()
    exec(source,ns)
    return ns['garment']

def update_coats():
    garment=coat_setup()
    diagnosis={}
    for kind in prior.TYPES:
        for lod in (0,1):
            for suffix in ('','_A','_B'):
                c,r=get('HangingCoat_'+kind+suffix,lod)
                o=next(o for o in c.objects if o.type=='MESH')
                old=o.data
                mats=list(old.materials)
                z0=min(v.co.z for v in old.vertices)
                low=[p for p in old.polygons if p.material_index==2 and max(old.vertices[i].co.z for i in p.vertices)<z0+.07]
                ae=old.color_attributes['AO']
                vals=[ae.data[i].color[0] for i in {j for p in low for j in p.vertices}]
                old_uv=old.uv_layers[0]
                tiles=sorted({(int(old_uv.data[i].uv.x*4),int(old_uv.data[i].uv.y*4)) for p in low for i in p.loop_indices})
                g=garment(kind,suffix[1:] or 'A',mats,lod)
                mesh=g.mesh(old.name+'_03c',mats)
                o.data=mesh
                triangulate(mesh)
                z1=min(v.co.z for v in mesh.vertices)
                def tex(o,p,m,v):
                    if p.material_index==2:
                        # 黑色独立图块中心留出 26% 裕度，避免 mip 边缘串入冷色邻格。
                        axes=sorted(range(3),key=lambda a:abs(p.normal[a]))[:2]
                        return ((2.5+.21*math.tanh(v[axes[0]]*3))/4,
                                (3.5+.21*math.tanh(v[axes[1]]*3))/4)
                    if m.name=='Fabric':return ((v.x*2+v.y*1.6+.5)%1,(.98+v.z*.7)%1)
                    return None
                atlas_uv(o,tex)
                bake_ao([o],.067)
                ct=mesh.color_attributes['AO']
                inner={i for p in mesh.polygons if p.material_index==2 for i in p.vertices
                        if mesh.vertices[i].co.z<z1+.071}
                s=26 if lod==0 else 12
                rim={i for i in inner if any(p.material_index==4 and i in p.vertices for p in mesh.polygons)}
                for i in inner:
                    val=min(ct.data[i].color[0],.54 if i in rim else .24)
                    ct.data[i].color=(val,val,val,1)
                diagnosis[c.name]={'原内衬材质':mats[2].name,'原UV1格':tiles,'原下摆内折顶点AO范围':
                    [round(min(vals),4),round(max(vals),4)] if vals else [],'新下摆内折顶点AO上限':.24,
                    '新边线AO上限':.54,'旧边线幅值毫米':23,'新边线幅值毫米':7.2,'采样点':s}
    write('CoatDiagnosis_03c.json',diagnosis)

def paths():
    src=D.parent/'OperaReference'/'build_reference_opera.py'
    for node in ast.parse(src.read_text()).body:
        if isinstance(node,ast.FunctionDef) and node.name in {'grand_stair_path','sample_polyline'}:
            exec(compile(ast.Module(body=[node],type_ignores=[]),str(src),'exec'),globals())
    for s,side in ((-1,'West'),(1,'East')):
        centers=[Vector((s*p.x,p.y,p.z)) for p in grand_stair_path()]
        for sign in (-1,1):
            offset=[]
            for i in range(len(centers)):
                d=centers[min(i+1,len(centers)-1)]-centers[max(0,i-1)]
                offset.append(Vector((d.y,-d.x,0)).normalized()*sign*1.195)
            line=[p+x for p,x in zip(centers,offset)]
            tag='GrandStair'+str(s)
            original=['SM_01_'+tag+x for x in ('RailCap_Wood','RailBase_Ivory','RailBead_Gold','RailSpindles_Ivory',
                      'Newels_StairStone','NewelCollars_Brass')]
            yield ('01',side+('Outer' if abs(line[0].x)>abs(centers[0].x) else 'Inner'),line,1.026,original,
                   [line[0]-Vector((.038*s,0,0))])
        for label,a,b in (('Inner',None,None),('OuterNear',4.64,5.83),('OuterFar',8.78,10.16)):
            part='MezzInner' if label=='Inner' else 'MezzBalustrade'
            xy=((s*4.64,10.795),(s*4.64,13.68)) if label=='Inner' else ((s*a,10.68),(s*b,10.68))
            names=tuple(part+x for x in ('Cap_LandingGilt','Base_LandingPlaster','Bead_LandingGilt',
                        'Spindles_LandingPlaster','Sockets_LandingLimestone','Terminals_LandingGilt'))
            if label!='Inner':names+=('StairNewel_LandingMarble',)
            yield ('02',side+label,[Vector((x,y,3.2)) for x,y in xy],1.01,
                    [f'SM_02_Landing{side}_'+n for n in names],
                    [] if label=='Inner' else [Vector((s*(4.76 if label=='OuterNear' else 9.98),10.67,3.2))])
    for side,y,end in (('South',1.485,2.745),('North',5.505,4.315)):
        yield ('08','Street'+side,[Vector((-20.79,y,0)),Vector((-24.02,y,0)),Vector((-24.02,end,0))],1,
               ['SM_08_StreetSideBalustrade'+x for x in ('Cap_ScenicIron','Base_Ivory','Bead_Gold','Spindles_Ivory')],[])

def sweep(g,line,z,w,thick,slot,lod,bead=False):
    rows=[]
    section=[(-1,-.54),(-.74,-1),(.74,-1),(1,-.54),(1,.54),(.74,1),(-.74,1),(-1,.54)] if not lod else [
              (-1,-1),(1,-1),(1,1),(-1,1)]
    if bead:
        section=[(-.61,-1.59),(.61,-1.59),(.79,-1.35),(.80,-.93),(1,-.38),(1,.50),
                 (.74,1),(-.74,1),(-1,.50),(-1,-.38),(-.80,-.93),(-.79,-1.35)] if not lod else [
                 (-.73,-1.55),(.73,-1.55),(.78,-.86),(1,-.48),(1,.65),(-1,.65),(-1,-.48),(-.78,-.86)]
    for i,p in enumerate(line):
        a=(p-line[i-1]).xy.normalized() if i else (line[1]-p).xy.normalized()
        b=(line[i+1]-p).xy.normalized() if i<len(line)-1 else a
        normal=(a+b).normalized()
        offset=Vector((-normal.y,normal.x,0))/normal.dot(a)
        rows.append([p+offset*(u*w)+Vector((0,0,z+v*thick)) for u,v in section])
    if bead:
        edges=[1 if (j<3 or j>=len(section)-2) else slot for j in range(len(section))]
        g.rows(rows,edges*(len(rows)-1)+[slot,slot])
    else:
        g.rows(rows,slot)

def lathe(g,p,stops,slot,samples,square=False):
    rows=[]
    for z,r in stops:
        rows.append([p+Vector((r*math.cos(a),r*math.sin(a),z)) for a in
                    (j*math.tau/samples+(math.pi/4 if square else 0) for j in range(samples))])
    g.rows(rows,slot,sharp_bands=tuple(range(len(rows))) if square else ())

def create_rails():
    out={}
    mats=[M['M_C7M_'+k] for k in ('Walnut','Gilt','Limestone','Oak','PatinatedBrass','CastIron')]
    for area,key,line,h,old,newels in paths():
        n=f'{P}BalustradeRun_{area}_{key}'
        reports=[]
        for lod in (0,1):
            name=n+f'_LOD{lod}'
            c=bpy.data.collections.new(name); S.collection.children.link(c);c.asset_mark()
            root=bpy.data.objects.new('ROOT_'+name,None);c.objects.link(root)
            root['units']='metres';root['front_axis']='-Y';root['世界坐标']='OperaReference'
            g=Geometry()
            sweep(g,line,h,.067 if area!='08' else .078,.039,0 if area!='08' else 5,lod,bead=True)
            sweep(g,line,.065,.075,.061,2,lod)
            for ai,(a,b) in enumerate(zip(line,line[1:])):
                count=max(1,math.ceil((b-a).length/.32))
                for j in range(count):
                    p=a.lerp(b,(j+.5)/count)
                    if area=='08' and len(line)>2 and (p-line[1]).length<.19:continue
                    if any((p-q).xy.length<.16 for q in newels):continue
                    steps=((.104,.043),(.22,.032),(.43,.048),(.67,.029),(h-.052,.041)) if lod else (
                        (.101,.052),(.159,.049),(.186,.035),(.224,.033),(.280,.044),(.396,.051),(.493,.044),
                        (.575,.030),(.666,.028),(.745,.033),(.811,.043),(h-.052,.042))
                    lathe(g,p,steps,3 if area!='08' else 5,6 if lod else 10)
            for q in newels:
                lathe(g,q,((.00,.14),(.145,.115),(.77,.098),(h-.05,.117)),2,4,True)
                lathe(g,q,((h-.073,.093),(h-.032,.111),(h+.045,.085),(h+.122,.029),(h+.141,.010)),
                      4,6 if lod else 12)
            keep=sorted(set(g.indices))
            ix={i:j for j,i in enumerate(keep)}
            g.indices=[ix[i] for i in g.indices]
            me=g.mesh('Geo_'+name,[mats[i] for i in keep])
            o=bpy.data.objects.new('Geo_'+name,me);c.objects.link(o);o.parent=root
            triangulate(me)
            atlas_uv(o)
            bake_ao([o],.12)
            reports.append({'文件':name+'.fbx','三角面':len(me.polygons)})
            TARGETS[name]=(root,[root,o])
        out[n]={'区':area,'LOD':reports,'旧渲染器':old,'路径米':[list(p) for p in line],
                'ROOT位置米':[0,0,0],'ROOT绕Z弧度':0,'ROOT缩放':[1,1,1]}
    write('RailRuns_03c.json',out)
    return out

def baseline_interfaces():
    orig={}
    for name in [f'{P}{k}_LOD{l}' for l in (0,1) for k in ('StallSeat','StallSeat_Double')+
                 tuple('HangingCoat_'+x+s for x in prior.TYPES for s in ('','_A','_B'))]:
        orig[name]=nodes(imported(D/'export'/f'{name}.fbx'))
    write('InterfaceBefore_03c.json',orig)

def source_and_export():
    bpy.context.preferences.filepaths.save_version=0
    S.frame_set(1)
    velvet=update_seats()
    update_coats()
    create_rails()
    for im in bpy.data.images:
        n=Path(im.filepath).name
        if n.startswith('T_C7M_StallVelvet'):continue
        if (D/'Textures'/n).is_file():im.filepath=str(D/'Textures'/n)
    original=M['M_C7M_OxbloodVelvet']
    old=original.name
    original.name+='_共用图集'
    velvet.name=old
    reports=pipeline.export_pack(W,TARGETS)
    original.name=old+'_暂时'
    velvet.name=velvet['源材质名']
    original.name=old
    assert all(j['通过'] for j in reports.values())
    for name,rec in reports.items():
        tris=rec['源']['triangles']
        if 'StallSeat' in name:assert tris<=1200,(name,tris)
        if 'HangingCoat' in name:assert tris<=1500,(name,tris)
        bpy.data.collections[name].hide_viewport=bpy.data.collections[name].hide_render=name.endswith('LOD1')
    write('FBX_RoundTrip_03c.json',reports)
    bpy.ops.wm.save_as_mainfile(filepath=str(W/'After.blend'),relative_remap=False)

def post_verify():
    before=json.loads((W/'InterfaceBefore_03c.json').read_text())
    out={}
    for p in sorted((W/'export').glob('*.fbx')):
        scene=imported(p)
        cur=nodes(scene)
        previously=before.get(p.stem)
        good=previously is None or json.loads(json.dumps(cur))==previously
        diag=[check_mesh(o) for o in scene.objects if o.type=='MESH']
        out[p.stem]={'原接口一致':good,'根及槽':cur,'网格':diag}
        if not good:print('接口差异',p.stem,cur,previously,flush=True)
    write('Interfaces_UV2_AO_03c.json',out)
    assert all(r['原接口一致'] and all(o['通过'] for o in r['网格']) for r in out.values())

if __name__=='__main__':
    mode=sys.argv[-1]
    {'baseline':baseline_interfaces,'verify':post_verify,'build':source_and_export}[mode]()
