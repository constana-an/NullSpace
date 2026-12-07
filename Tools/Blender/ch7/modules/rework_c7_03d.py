"""按 C7 原剧院的用料与车削件规格重制 03c 整段；沿用已验收曲线、定位和导出契约。"""
import hashlib
import json
import math
from pathlib import Path
import sys
from collections import defaultdict

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

D=Path(__file__).resolve().parent
W=D/'.03d'
sys.dont_write_bytecode=True
sys.path.insert(0,str(D))
from c7_03b_common import Geometry, bake_ao, pipeline, triangulate
from c7m_mesh_cleanup import nondegenerate_uv
from rework_c7_03c import paths, lathe
from verify_c7_03b import check_mesh, imported, nodes

REF=D.parent/'OperaReference'/'C7_OperaReference.blend'
REF_FBX=D.parents[3]/'Assets/_Project/Art/Chapter7/OperaReference'
NAMES={
 '01':('Wood','Ivory','Gold','StairStone','Brass'),
 '02':('LandingGilt','LandingPlaster','LandingLimestone','LandingMarble'),
 '08':('ScenicIron','Ivory','Gold')
}
WIDTHS={'01':.172,'02':.19,'08':.21}
P='SM_C7_BalustradeRun_'

def write(name,value):
    (W/name).write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n')

def placements():
    return json.loads((D/'placements.json').read_text())['栏杆整段']

def mapped_uv(finish, v, normal):
    # 与原 OperaReference FBX 的世界坐标投影一致，使用原贴图每米重复比例。
    major=max(range(3),key=lambda i:abs(normal[i]))
    axes=[i for i in range(3) if i!=major]
    if finish=='Wood':scale=(1.27,.34) if major!=2 else (1.4,.25)
    elif finish in ('LandingGilt','LandingPlaster','LandingLimestone'):scale=(1.18,1.18)
    else:scale=(.37,.37)
    return (v[axes[0]]*scale[0],v[axes[1]]*scale[1])

def sweep(g, line, h, halfwidth, slot, sides, squash=1):
    # 每站一环，每个斜接只有一套顶点。3D 坡道使用原世界 Z；不对 FBX 二次缩放。
    rows=[]
    for i,p in enumerate(line):
        a=(p-line[i-1]).xy.normalized() if i else (line[1]-p).xy.normalized()
        b=(line[i+1]-p).xy.normalized() if i<len(line)-1 else a
        t=(a+b).normalized()
        normal=Vector((-t.y,t.x,0))/t.dot(a)
        rows.append([p+normal*halfwidth*math.cos(j*math.tau/sides)+
                     Vector((0,0,h+squash*halfwidth*math.sin(j*math.tau/sides))) for j in range(sides)])
    g.rows(rows,slot)

def pillar(g,p,h,area,slot,socket,lod):
    if area=='02':
        body=tuple((a,b) for a,b in ((.079,.067),(.104,.081),(.133,.082),(.150,.055),(.194,.046),
             (.251,.058),(.346,.078),(.416,.075),(.501,.062),(.613,.045),
             (.704,.036),(.750,.038),(.796,.052),(.819,.058),(.853,.048),(h-.061,.053)))
        sole=tuple((a,b) for a,b in ((-.004,.089),(.037,.089),(.062,.080),(.089,.072)))
        if not lod:body=tuple(b for i,b in enumerate(body) if i not in (5,12))
        if lod:
            body=tuple(body[i] for i in (0,2,4,6,8,10,13,15))
            sole=(sole[0],sole[1],sole[-1])
        # 同一水密宝瓶柱，柱座顶带和石膏柱脚过渡接合，无二重端盖。
        stops=sole+tuple((a,b) for a,b in body if a>sole[-1][0])
        sides=5 if lod else 8
        rings=[[p+Vector((r*math.cos(i*math.tau/sides),r*math.sin(i*math.tau/sides),z))
                for i in range(sides)] for z,r in stops]
        ids=([socket]*(len(sole)-1)+[slot]*(len(stops)-len(sole)))*1
        g.rows(rings,[k for k in ids for _ in range(sides)]+[socket,slot])
    else:
        data=((.102,.068),(.16,.071),(.20,.047),(.40,.079),(.56,.055),(.71,.038),(.83,.062),(h-.056,.066))
        if lod:data=tuple(data[i] for i in (0,1,2,3,5,6,7))
        lathe(g,p,data,slot,6 if lod else 10)

def beveled_box(g, p, w, depth, bottom, top, b, slot, lod):
    def section(dx,dy,bevel):
        return [(-dx+bevel,-dy),(dx-bevel,-dy),(dx,-dy+bevel),(dx,dy-bevel),
                (dx-bevel,dy),(-dx+bevel,dy),(-dx,dy-bevel),(-dx,-dy+bevel)]
    if lod:
        ring=((bottom,w/2,depth/2),(top,w/2,depth/2))
    else:
        ring=((bottom,w/2-b,depth/2-b),(bottom+b,w/2,depth/2),(top-b,w/2,depth/2),(top,w/2-b,depth/2-b))
    rows=[[p+Vector((x,y,z)) for x,y in section(dx,dy,b if not lod else b*.7)] for z,dx,dy in ring]
    g.rows(rows,slot,sharp_bands=range(len(rows)-1))

def sphere(g,center,radius,slot,lod):
    # 小实体金球，下沿实际插入方墩，不使用贴图或独立新材质。
    rings=6 if lod else 8
    sides=6 if lod else 10
    stops=tuple((radius*math.sin(a),radius*math.cos(a))
               for a in (-math.pi*.475+i*math.pi*.95/(rings-1) for i in range(rings)))
    lathe(g,center,stops,slot,sides)

def geometry(area,key,line,height,newels,lod):
    g=Geometry()
    width=WIDTHS[area]
    if area=='01':
        hand,base,bead,baluster,foot,mount=0,1,2,1,3,4
    elif area=='02':
        hand,base,bead,baluster,foot,mount=0,1,0,1,3,0
    else:
        hand,base,bead,baluster,foot,mount=0,1,2,1,None,None
    sweep(g,line,height,width*.5,hand,8 if lod else 12)
    sweep(g,line,.092,width*.34,base,6 if lod else 10)
    sweep(g,line,height-.131,width*.116,bead,6 if lod else 8)
    count=0
    for a,b in zip(line,line[1:]):
        turns=max(1,math.ceil((b-a).length/.32))
        for j in range(turns):
            p=a.lerp(b,(j+.5)/turns)
            if area=='08' and (p-line[1]).length<.18:continue
            if any((p-q).xy.length<(.20 if area=='02' else .22) for q in newels):continue
            pillar(g,p,height,area,baluster,2,lod)
            count+=1
    for q in newels:
        if area=='01':
            profile=((- .014,.207),(.075,.221),(.141,.194),(.176,.159),(.522,.116),(.887,.114),(.946,.165),(.998,.157))
            if lod:profile=tuple(profile[i] for i in (0,1,3,4,5,7))
            lathe(g,q,profile,foot,8 if lod else 14)
            lathe(g,q,((.939,.157),(.987,.177),(1.021,.136)),mount,8 if lod else 12)
        else:
            beveled_box(g,q,.29,.34,-.005,.890,.022,foot,lod)
            lathe(g,q,((.865,.075),(.899,.084),(.941,.065),(1.035,.034)),mount,8 if lod else 12)
            sphere(g,q+Vector((0,0,1.094)),.085,mount,lod)
    if area=='02':
        # 保留原平台悬空小包头；方墩金球与小包头各在各的原功能位置。
        for i,p in enumerate(line):
            if i not in ((len(line)-1,) if key.endswith('Inner') else (0,len(line)-1)):continue
            if any((p-q).xy.length<.16 for q in newels):continue
            h=height
            lathe(g,p,((h-.055,.068),(h-.032,.090),(h+.012,.097),(h+.045,.087),(h+.066,.064)),
                  hand,7 if lod else 12)
    return g,count

def uv1(o):
    me=o.data
    layer=me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        finish=me.materials[p.material_index].name.removeprefix('M_C7R_')
        for i in p.loop_indices:
            layer.data[i].uv=mapped_uv(finish,me.vertices[me.loops[i].vertex_index].co,p.normal)
    layer.active_render=True
    nondegenerate_uv([o])
    pipeline.lightmap(me)

def reference_measure():
    """用两份真实 FBX 回读验证材质、UV 的单位比例和世界投影；不改剧院源。"""
    from bpy_extras.io_utils import axis_conversion
    back=axis_conversion(from_forward='-Z',from_up='Y',to_forward='-Y',to_up='Z').to_3x3()
    names={k for row in placements().values() for k in row['旧渲染器']}
    out={}
    for filename in ('C7_OperaReference.fbx','C7_OperaReference_Landings.fbx'):
        sc=bpy.data.scenes.new('RefProbe')
        bpy.context.window.scene=sc
        bpy.ops.import_scene.fbx(filepath=str(REF_FBX/filename),use_image_search=False)
        for o in sc.objects:
            if o.type!='MESH' or o.name not in names:continue
            uv=o.data.uv_layers[0].data
            d=defaultdict(list)
            for p in o.data.polygons:
                vs=[o.matrix_world @ o.data.vertices[i].co for i in p.vertices]
                if len(vs)<3:continue
                n=(vs[1]-vs[0]).cross(vs[2]-vs[0]).normalized()
                finish=o.name.rsplit('_',1)[1]
                for vert,loop in zip(vs,p.loop_indices):
                    # FBX importer normally returns Blender axes; also compute explicit FBX axis for diagnostics.
                    for token,pos,nn in [('世界Blender',vert,n),('显式轴变换',back@vert,back@n)]:
                        expect=mapped_uv(finish,pos,nn)
                        d[token].append(max(abs(k-t) for k,t in zip(expect,uv[loop].uv)))
            out[o.name]={'文件':filename,'材质槽':[m.name for m in o.data.materials],
                'UV1偏差':{k:{'匹配比率':round(sum(e<.00015 for e in z)/len(z),5),
                       '最大绝对误差':round(max(z),6)} for k,z in d.items()}}
        bpy.data.scenes.remove(sc)
    if set(out)!=names: print('未命中FBX渲染器',sorted(names-set(out)),flush=True)
    write('ReferenceUV_03d.json',out)

def build():
    sc=bpy.context.scene
    bpy.context.preferences.filepaths.save_version=0
    desired={'M_C7R_'+s for mats in NAMES.values() for s in mats}
    with bpy.data.libraries.load(str(REF),link=False) as (src,dst):
        assert desired<=set(src.materials)
        dst.materials=sorted(desired)
    mats={m.name:m for m in dst.materials}
    assert set(mats)==desired
    texture_audit={}
    for n,m in mats.items():
        imgs=[node.image for node in m.node_tree.nodes if node.type=='TEX_IMAGE' and node.image]
        texture_audit[n]=[im.name for im in imgs]
        for im in imgs:
            candidate=REF_FBX/'Textures'/Path(im.filepath).name
            if candidate.is_file():im.filepath=str(candidate)
    write('Materials_03d_Reference.json',texture_audit)
    layout=placements()
    targets={}
    budgets={}
    for area,key,line,h,old,newels in paths():
        base=P+area+'_'+key
        record=layout[base]
        assert [list(x) for x in line]==record['路径米'] and old==record['旧渲染器']
        budgets[base]={}
        for lod in (0,1):
            name=base+f'_LOD{lod}'
            c=bpy.data.collections[name]
            c.hide_viewport=c.hide_render=False
            root=next(o for o in c.objects if o.type=='EMPTY')
            o=next(o for o in c.objects if o.type=='MESH')
            assert root.location.length<1e-8 and max(map(abs,root.rotation_euler))<1e-8 and all(x==1 for x in root.scale)
            g,ncols=geometry(area,key,line,h,newels,lod)
            keep=sorted(set(g.indices))
            retained=[NAMES[area][i] for i in keep]
            remap={n:i for i,n in enumerate(keep)}
            g.indices=[remap[i] for i in g.indices]
            o.data=g.mesh(o.name+'_03d',[mats['M_C7R_'+k] for k in retained])
            triangulate(o.data)
            uv1(o)
            bake_ao([o],.12)
            tris=len(o.data.polygons)
            oldtris=record['LOD'][lod]['三角面']
            assert (lod or tris<=oldtris*1.5),(name,tris,oldtris)
            budgets[base][str(lod)]={'三角面':tris,'03c':oldtris,'宝瓶柱数量':ncols,'材质槽':['M_C7R_'+k for k in retained],
                '扶手高度米':h,'扶手宽米':WIDTHS[area],'端柱个数':len(newels)}
            targets[name]=(root,[root,o])
    reports=pipeline.export_pack(W,targets)
    assert len(reports)==24 and all(r['通过'] for r in reports.values())
    write('Budgets_03d.json',budgets)
    write('FBX_RoundTrip_03d.json',reports)
    for name in targets:
        c=bpy.data.collections[name]
        c.hide_viewport=c.hide_render=name.endswith('_LOD1')
    bpy.ops.wm.save_as_mainfile(filepath=str(W/'After.blend'),relative_remap=False)

def verify():
    budgets=json.loads((W/'Budgets_03d.json').read_text())
    report={}
    for p in sorted((W/'export').glob('*.fbx')):
        scene=imported(p)
        root,trans,mats=nodes(scene)
        area=p.stem.split('_')[3]
        quality=[check_mesh(o) for o in scene.objects if o.type=='MESH']
        base,lod=p.stem.rsplit('_LOD',1)
        expected=set(budgets[base][lod]['材质槽'])
        good=root=='ROOT_'+p.stem and set(mats)==expected and all(q['通过'] for q in quality)
        report[p.stem]={'通过':good,'根及槽':(root,trans,mats),'网格':quality}
    write('Interfaces_UV2_AO_03d.json',report)
    assert len(report)==24 and all(r['通过'] for r in report.values())

if __name__=='__main__':
    {'build':build,'verify':verify,'ref':reference_measure}[sys.argv[-1]]()
