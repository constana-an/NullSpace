"""只精修本轮指定的四类道具，并新增原场景号牌托盘的替换网格。"""
import json
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

D = Path(__file__).resolve().parent
sys.path.insert(0,str(D.parent/'modules'))
from c7_03b_common import (Geometry, atlas_uv, bake_ao, bind_images, export_targets,
                          image_file, pipeline, triangulate, write_materials)

SCENE = bpy.context.scene
MATS = bpy.data.materials
BRASS = MATS['M_C7Puzzle_Brass']
IVORY = MATS['M_C7Puzzle_Ivory']
IRON = MATS['M_C7Puzzle_Iron']
GREEN = MATS['M_C7P2_Enamel']
GEL = MATS['Gel']
WOOD = MATS.get('M_C7Puzzle_Walnut.001') or MATS['M_C7Puzzle_Walnut']
ALIASES = []
TARGETS = {}
STAGE = '--stage' in sys.argv


def local_material(original, role):
    name = original.name.split('.')[0]+'_03b_'+role
    m = MATS.get(name) or original.copy()
    m.name = name
    m['FBX材质名'] = original.name.split('.')[0]
    m['源材质名'] = m.name
    ALIASES.append((original,m))
    return m


def texture_sets():
    y,x = np.mgrid[:512,:512]/511
    grain = .5*np.sin(x*142+y*85)+.32*np.sin(x*491-y*213)+.18*np.cos(x*183+y*331)
    rng = np.random.default_rng(763)
    grain += .14*rng.normal(0,1,x.shape)

    brass = local_material(BRASS,'SpunAndStamped')
    oxid = .52+.14*np.sin(x*11+y*19)+.13*np.sin(27*x-6*y)+.11*grain
    polish = np.exp(-np.minimum.reduce([x,1-x,(y*2)%1,1-(y*2)%1])*22)
    scratches = np.zeros_like(x)
    for _ in range(26):
        x0,y0 = rng.uniform(.06,.94,2)
        ang = rng.uniform(-.54,.38)
        dx,dy = x-x0,y-y0
        scratches += np.exp(-((dy-dx*ang)/.0018)**2-(dx/rng.uniform(.014,.069))**2)*rng.uniform(.025,.095)
    yellow = np.array(pipeline.rgba('D9A952')[:3])
    aged = np.array(pipeline.rgba('8E6D38')[:3])
    amount = np.where(y<.5,.84+.039*grain,
                      np.clip(oxid*.64+polish*.53+scratches,0,1))
    rgb = aged + (yellow-aged)*amount[:,:,None]
    rough = np.where(y<.5,.205+grain*.027,
                     .44-.16*polish+grain*.044-scratches*.55)
    bind_images(brass,image_file(D,'T_C7P2_SpunStampedBrass',rgb),
                image_file(D,'T_C7P2_SpunStampedBrass_Roughness',np.repeat(rough[:,:,None],3,2),True),
                metallic=.87)
    brass['说明'] = '图集下半为旋压抛光黄铜，上半为略氧化的冲压黄铜和磨亮卷边。'

    ivory = local_material(IVORY,'Colombina')
    age = .93+.035*grain+.045*np.sin(x*23+y*17)
    ivory_base = np.array(pipeline.rgba('EBDBC4')[:3])
    honey = np.array(pipeline.rgba('A46B2A')[:3])
    paint = np.zeros_like(x)
    for side in (-1,1):
        u = side*(x-.5)
        for band in (.000,.010):
            crest = .68 - .100*np.cos((u-.13)*9) + .042*np.sin(u*37) + band
            paint = np.maximum(paint,np.exp(-((y-crest)/.0028)**2)*((u>.041)&(u<.453))*.85)
        for center,cy,rx,ry in ((.218,.754,.083,.082),(.319,.612,.076,.071),(.285,.252,.084,.073)):
            for t in np.linspace(0,1,170):
                a = t*math.tau*1.05
                f = 1-.86*t
                px = center+rx*f*math.cos(a)
                py = cy+ry*f*math.sin(a)
                i,j = round((.5+side*px)*511),round(py*511)
                yy,xx = np.mgrid[max(0,j-2):j+3,max(0,i-2):i+3]
                patch = paint[max(0,j-2):j+3,max(0,i-2):i+3]
                patch[:] = np.maximum(patch,.92*np.exp(-((xx-i)**2+(yy-j)**2)/1.6))
    freckles = np.clip((grain-.66)*.17,0,.13)
    rgba = ivory_base[None,None,:]*age[:,:,None]*(1-freckles[:,:,None])
    rgba = rgba*(1-paint[:,:,None])+(honey*1.25)*paint[:,:,None]
    rough = .40+.12*grain-.09*paint
    bind_images(ivory,image_file(D,'T_C7P2_Colombina',rgba),
                image_file(D,'T_C7P2_Colombina_Roughness',np.repeat(rough[:,:,None],3,2),True))
    ivory['说明'] = '象牙底漆、细卷草金线和点状旧痕。'

    corner = np.zeros_like(x)
    for px,py in ((0,0),(0,1),(1,0),(1,1)):
        dx,dy = x-px,y-py
        corner = np.maximum(corner,np.exp(-((dx/.18)**2+(dy/.20)**2))*1.05)
    corner = np.clip(corner*(.89+.19*grain),0,.98)
    scuff = .96+grain*.033
    gel_base = np.array(pipeline.rgba('DFAD54')[:3])
    roasted = np.array(pipeline.rgba('432A22')[:3])
    rgb = gel_base[None,None,:]*scuff[:,:,None]*(1-corner[:,:,None])+roasted*corner[:,:,None]
    rough = .20+corner*.37+grain*.054
    bind_images(GEL,image_file(D,'T_C7P2_GelHeatTint',rgb),
                image_file(D,'T_C7P2_GelHeatTint_Roughness',np.repeat(rough[:,:,None],3,2),True))
    GEL['说明'] = '单独换色槽。边角热变色以贴图保留，运行时颜色乘到基础色。'
    gel_bsdf = next(n for n in GEL.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    gel_bsdf.inputs['Alpha'].default_value = .86
    gel_bsdf.inputs['Transmission Weight'].default_value = .19
    return brass,ivory


def asset(key):
    root = bpy.data.objects['ROOT_'+key]
    col = bpy.data.collections[key+'_VIS']
    TARGETS['SM_C7_'+key] = (root,col)
    return root,col


def mesh_at(col, root, name, geometry, materials):
    o = col.objects.get(name)
    me = geometry.mesh(name+'_03b_Mesh',materials)
    if o is None:
        o = bpy.data.objects.new(name,me)
        col.objects.link(o)
        o.parent = root
    else:
        o.data = me
        o.location = (0,0,0)
        o.rotation_euler = (0,0,0)
        o.scale = (1,1,1)
        o.modifiers.clear()
    triangulate(me)
    return o


def discard(col, keep):
    for o in list(col.objects):
        if o.type=='MESH' and o.name not in keep:
            bpy.data.objects.remove(o,do_unlink=True)


def lathe(g,profile,n,*,slot=0,sharp_bands=()):
    rows = [[(r*math.cos(i*math.tau/n),r*math.sin(i*math.tau/n),z)
             for i in range(n)] for z,r in profile]
    g.rows(rows,slot,sharp_bands=sharp_bands)


def bell(brass):
    root,col = asset('ServiceBell')
    shape = Geometry()
    lathe(shape,((.0151,.0794),(.025,.0804),(.0455,.0631),(.0657,.0477),(.0801,.0151)),36)
    body = mesh_at(col,root,'SpunBrass',shape,[brass])
    base = Geometry()
    lathe(base,((.002,.085),(.008,.089),(.015,.0855)),24,sharp_bands=(0,))
    plinth = mesh_at(col,root,'FeltedPlinth',base,[WOOD])
    button = col.objects['ButtonCap']
    button.data.materials[0] = brass
    for o in (body,plinth,button):
        while len(o.data.uv_layers):
            o.data.uv_layers.remove(o.data.uv_layers[-1])
        def tex(o,p,m,v):
            if m==brass: return (.5+v.x/.19,.24+v.z*2+v.y*.32)
            return None
        atlas_uv(o,tex)
    bake_ao(col.objects,.032)


def mask(ivory):
    root,col = asset('Item_Mask')
    discard(col,{'Colombina_ContouredCheek'})
    g = Geometry()
    n = 28
    gild = 1
    ribbon = 2
    half = .104

    def front(x,z):
        u = abs(x)/half
        return -.029*(1-u**1.6) + .0045*math.cos((z-.055)*36) + .009*u**4

    for side in (-1,1):
        outlines, eyes = [], []
        for i in range(n):
            a = math.tau*i/n
            ca,sa = math.cos(a),math.sin(a)
            x = .0485+.057*ca
            z = .049+(.034 if sa>=0 else .028)*sa + .007*ca + .008*max(0,ca)**4
            if 12<=i<=16:
                x = 0
                z = .0595+(14-i)*.0064
            elif ca<-.67 and sa<0:
                z += .019*((-ca-.67)/.33)**.50
            elif sa>0:
                z += .009*math.sin((x/.106)*math.pi*2-.27)**2
            outlines.append(Vector((side*x,front(x,z),z)))
            xx = .0492+.0305*ca
            zz = .053+.0115*sa*abs(sa)**.53+.0086*ca
            eyes.append(Vector((side*xx,front(xx,zz)+.0014,zz)))
        mid = [a.lerp(b,.55) for a,b in zip(outlines,eyes)]
        for v in mid:
            v.y = front(v.x,v.z)-.0021
        rows = outlines+mid+eyes+[v+Vector((0,.0032,0)) for v in outlines+eyes]
        faces = []
        for i in range(n):
            j = (i+1)%n
            faces.extend([(i,j,n+j,n+i),(n+i,n+j,2*n+j,2*n+i),
                          (3*n+i,4*n+i,4*n+j,3*n+j),(2*n+i,2*n+j,4*n+j,4*n+i)])
            if i not in range(12,16):
                faces.append((i,3*n+i,3*n+j,j))
        g.add(rows,faces)
        # 上沿微凸金边顺着面具弧度走，中央留出鼻托的弧。
        upper = outlines[:13]
        g.tube([(v.x,v.y-.00018,v.z) for v in upper],
               [.0011+.00067*math.sin(i*math.pi/(len(upper)-1)) for i in range(len(upper))],gild,sides=5)
        # 左右卷草各保留两组可投影的浅浮雕，细枝由底漆贴图承担。
        for x0,z0,rx,rz in ((.066,.079,.013,.0046),(.085,.068,.0104,.0052)):
            pts = []
            for j in range(12):
                t = j/11
                f = 1-.85*t
                a = t*math.tau*.90
                x = side*(x0+rx*f*math.cos(a))
                z = z0+rz*f*math.sin(a)
                pts.append((x,front(x,z)-.0014,z))
            g.tube(pts,.00072,gild,sides=4)
    for k in range(2):
        rows = []
        for j in range(12):
            t = j/11
            x = .100 + (.046 if not k else .026)*t + .006*math.sin(t*6+k)*t
            y = front(.100,.064)+.001+.043*(math.sin(t*1.95+k*.21)-math.sin(k*.21))
            z = .065 - (.083 if not k else .099)*t + .004*math.sin(t*15+k)
            r = (.0038+.0015*math.sin(t*math.pi))*(1-.26*t)
            a = .33+t*2.1+k*.8
            rows.append([(x+r*math.cos(a)*w+.00057*math.sin(a)*d,y+.0006*d,
                          z+r*math.sin(a)*w-.00057*math.cos(a)*d)
                         for w,d in ((-1,-1),(1,-1),(1,1),(-1,1))])
        g.rows(rows,ribbon)
    o = mesh_at(col,root,'Colombina_ContouredCheek',g,[ivory,BRASS,GREEN])
    # 只焊合两半共用的鼻托边。鼻梁下方是开口。
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(o.data)
    seam = [v for v in bm.verts if abs(v.co.x)<1e-7]
    bmesh.ops.remove_doubles(bm,verts=seam,dist=.000005)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()
    def tex(o,p,m,v):
        if m==ivory: return (.5+v.x/.225,.05+v.z/.121)
        return None
    atlas_uv(o,tex)
    bake_ao(col.objects,.019,bias=.00013)


def rounded_rect(x,y,r,z,steps=8):
    return [(sx*(x-r)+r*math.cos((corner+i/steps)*math.pi/2),
             sy*(y-r)+r*math.sin((corner+i/steps)*math.pi/2),z)
            for corner,(sx,sy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1)))
            for i in range(steps)]


def tag(brass):
    root,col = asset('Item_Tag_Patina')
    discard(col,{'Tag_BrassBody','Tag_TiedCord'})
    g = Geometry()
    outline = [(-.026,0),(.026,0),(.030,.005),(.030,.072),(.023,.090),(-.023,.090),(-.030,.072),(-.030,.005)]
    points = [((1-t)*a[0]+t*b[0],(1-t)*a[1]+t*b[1]) for a,b in zip(outline,outline[1:]+outline[:1])
              for t in (0,.5)]
    center_z = .079
    n = len(points)
    def outer(scale,y):
        return [(x*scale,y,(z-.045)*scale+.045) for x,z in points]
    def eye(rad,y):
        row = []
        for x,z in points:
            a = math.atan2(z-center_z,x)
            row.append((rad*math.cos(a),y,center_z+rad*math.sin(a)))
        return row
    # 同一个连续冲压件从正面卷边绕到背面，再沿孔壁闭合。
    rows = (eye(.00365,-.0016),eye(.00465,-.0039),eye(.0061,-.00365),eye(.0068,-.0019),
            outer(.88,-.0019),outer(.939,-.0036),outer(.981,-.0033),outer(1.0,-.0012),
            outer(1.0,.00065),outer(.967,.00178),eye(.00505,.0018),eye(.00365,.0008))
    g.rows(rows,loop=True)
    ob = mesh_at(col,root,'Tag_BrassBody',g,[brass])
    ob['text_area_m'] = [.039,.024]
    ob['text_key'] = 'c7.item.tag.code'
    # 原运行时锚点与页面空白区共用正面；黑铁系绳穿过孔。
    cord = col.objects['Tag_TiedCord']
    cord.location.z = -.007
    cord.location.y = .00038
    def tex(o,p,m,v):
        if m==brass: return (.03+(v.x+.030)/.060*.94,.54+v.z/.091*.43)
        return None
    atlas_uv(ob,tex)
    bake_ao(col.objects,.016,bias=.00015)


def clipped_ring(x,z,cut,y,center=.125):
    return [(u,y,w+center) for u,w in ((x-cut,z),(-x+cut,z),(-x,z-cut),(-x,-z+cut),
            (-x+cut,-z),(x-cut,-z),(x,-z+cut),(x,z-cut))]


def gel():
    root,col = asset('Item_Gel_Patina')
    discard(col,{'Gel_FrameRail','Gel_RuntimePane'})
    frame = Geometry()
    for lo,hi in ((-.0069,-.0014),(.0011,.0061)):
        rings = (clipped_ring(.125,.125,.008,lo),clipped_ring(.125,.125,.008,hi),
                 clipped_ring(.106,.106,.007,hi),clipped_ring(.106,.106,.007,lo))
        frame.rows(rings,loop=True,sharp_bands=(0,1,2,3))
    # 外框上缘的折压耳，开孔可勾取并与两片压框相接。
    outer = [(-.035,.248),(.034,.248),(.036,.269),(.023,.280),(-.023,.280),(-.036,.269)]
    inner = [(-.024,.253),(.024,.253),(.026,.264),(.018,.271),(-.018,.271),(-.026,.264)]
    frame.rows([[(x,y,z) for x,z in row] for y,row in
                ((-.004,outer),(.004,outer),(.004,inner),(-.004,inner))],loop=True,sharp_bands=(0,1,2,3))
    for x,z in ((-.116,.011),(.116,.011),(-.116,.239),(.116,.239)):
        frame.tube([(x,-.0065,z),(x,-.0087,z)],.00355,1,sides=5,across=(0,0,1))
    metal = mesh_at(col,root,'Gel_FrameRail',frame,[IRON,BRASS])
    atlas_uv(metal)
    g = Geometry()
    nx,nz = 8,6
    for j in range(nz+1):
        for i in range(nx+1):
            u,t = i/nx,j/nz
            edge = max(abs(u-.5),abs(t-.5))*2
            sag = .00295*math.sin(math.pi*u)*math.sin(math.pi*t)
            folds = .0016*edge**2*math.sin(26*u+17*t)*math.sin(math.pi*u*2)
            folds += .0014*edge**3*math.cos(34*t-8*u)
            g.vertices.append((.217*(u-.5),sag+folds,.125+.217*(t-.5)))
    for j in range(nz):
        for i in range(nx):
            a = j*(nx+1)+i
            g.faces.append((a,a+1,a+nx+2,a+nx+1))
    g.indices = [0]*len(g.faces)
    g.smooth = [True]*len(g.faces)
    pane = mesh_at(col,root,'Gel_RuntimePane',g,[GEL])
    atlas_uv(pane,lambda o,p,m,v:(.5+v.x/.219,.5+(v.z-.125)/.219))
    bake_ao(col.objects,.031,bias=.00025)


def tray():
    key = 'CloakroomCheckTray'
    col = bpy.data.collections.get(key+'_VIS')
    if col is None:
        col = bpy.data.collections.new(key+'_VIS')
        SCENE.collection.children.link(col)
    root = bpy.data.objects.get('ROOT_'+key)
    if root is None:
        root = bpy.data.objects.new('ROOT_'+key,None)
        col.objects.link(root)
    root.location = (1.1,-5.15,0)
    root['front_axis'] = '-Y'
    root['units'] = 'metres'
    root['用途'] = '衣帽间柜台的寄存号牌托盘'
    g = Geometry()
    profile = ((.277,.153,.039,.001),(.285,.162,.045,.009),(.291,.166,.048,.031),
               (.292,.167,.050,.060),(.289,.164,.047,.080),(.282,.157,.044,.087),
               (.260,.137,.039,.087),(.252,.129,.035,.079),(.249,.127,.034,.063),
               (.246,.123,.034,.048),(.239,.116,.031,.045))
    g.rows([rounded_rect(*p) for p in profile],sharp_bands=(9,))
    ob = mesh_at(col,root,'CloakroomCheckTray',g,[WOOD])
    # 托盘水平面沿长度走木纹。圆角边界可连续捕光。
    atlas_uv(ob,lambda o,p,m,v:(.095/4+(.50+v.x*1.46)*.81/4,.095/4+(.50+v.y*2.65)*.81/4))
    bake_ao(col.objects,.053)
    TARGETS['SM_C7_'+key] = (root,col)


CAPS = {'ServiceBell':600,'Item_Mask':1500,'Item_Tag_Patina':600,'Item_Gel_Patina':400,
        'CloakroomCheckTray':800}


def main():
    SCENE.frame_set(1)
    brass,ivory = texture_sets()
    bell(brass)
    mask(ivory)
    tag(brass)
    gel()
    tray()
    spec = {key:(root,[root]+[o for o in col.objects if o!=root]) for key,(root,col) in TARGETS.items()}
    reports = export_targets(D,spec,stage=STAGE,aliases=ALIASES)
    for name,report in reports.items():
        cap = CAPS[name.removeprefix('SM_C7_')]
        assert report['源']['triangles']<=cap,(name,report['源']['triangles'],cap)
    if not STAGE:
        path = D/'Budget.json'
        budgets = json.loads(path.read_text())
        for name,report in reports.items():
            key = name.removeprefix('SM_C7_')
            lo,hi = report['源']['bounds_m']
            record = budgets.setdefault(key,{'用途':'替换衣帽间号牌托盘','活动节点':[]})
            record.update(尺寸米=[round(b-a,4) for a,b in zip(lo,hi)],面数=report['源']['triangles'],
                          预算=CAPS[key],材质=report['源']['materials'],通过=True)
        pipeline.js(path,budgets)
        write_materials(D,[GEL],per_asset={
            'SM_C7_ServiceBell':{'M_C7Puzzle_Brass':['T_C7P2_SpunStampedBrass','T_C7P2_SpunStampedBrass_Roughness']},
            'SM_C7_Item_Tag_Patina':{'M_C7Puzzle_Brass':['T_C7P2_SpunStampedBrass','T_C7P2_SpunStampedBrass_Roughness']},
            'SM_C7_Item_Mask':{'M_C7Puzzle_Ivory':['T_C7P2_Colombina','T_C7P2_Colombina_Roughness']},
        })
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.outliner.orphans_purge(do_local_ids=True,do_linked_ids=False,do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(D/('.03b/After.blend' if STAGE else 'C7_Props2.blend')),
                                relative_remap=True)


if __name__=='__main__':
    main()
