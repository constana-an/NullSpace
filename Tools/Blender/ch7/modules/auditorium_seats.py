"""Close-view geometry for the single auditorium seat, with its existing hinge axis."""

from collections import defaultdict
import math
from pathlib import Path
import sys

import bpy
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parent))
from c7_03b_common import Geometry, atlas_uv, bake_ao, bind_images, image_file, pipeline, triangulate


KEY = "SM_C7_StallSeat"
SLOT = "M_C7M_OxbloodVelvet"
FABRIC = SLOT+"_03b_Seats"
IRON, BRASS, WOOD, VELVET, WELT = range(5)


def velvet_maps(directory):
    (directory/"Textures").mkdir(parents=True,exist_ok=True)
    size = 1024
    v,u = np.mgrid[:size,:size]/size
    rng = np.random.default_rng(150)
    f = np.fft.fftfreq(size)
    source = np.fft.fft2(rng.standard_normal((size,size)))

    def field(short, long):
        noise = np.fft.ifft2(source*np.exp(-(short*f[None,:])**2-(long*f[:,None])**2)).real
        return np.tanh(noise/noise.std()*.62)

    nap = .76*field(17,32)+.24*field(37,90)
    threads = np.sin(math.tau*(119*u+121*v))*np.sin(math.tau*(123*u-110*v))
    stock = np.where((v<.50)[...,None],pipeline.rgba("94283E")[:3],pipeline.rgba("9C2B41")[:3])
    centred = (v*2)%1
    hem = np.minimum.reduce([u,1-u,centred,1-centred])
    woven = (1+.15*nap+.032*threads)*(1-.20*np.exp(-hem*31))
    roughness = .80-.064*nap+.022*threads
    albedo = image_file(directory,"T_C7M_StallVelvet",stock*woven[...,None])
    rough = image_file(directory,"T_C7M_StallVelvet_Roughness",np.repeat(roughness[...,None],3,axis=2),True)
    material = bpy.data.materials.get(FABRIC) or bpy.data.materials[SLOT].copy()
    material.name = FABRIC
    material["FBX材质名"] = SLOT
    material["源材质名"] = FABRIC
    material.diffuse_color = pipeline.rgba("902741")
    bind_images(material,albedo,rough,sheen=.15,bump=.00019)
    return material


def rounded_outline(width, height, corner, detail):
    points = []
    centers = ((width-corner,height-corner),(-width+corner,height-corner),
               (-width+corner,-height+corner),(width-corner,-height+corner))
    for i,(x,y) in enumerate(centers):
        for j in range(detail):
            angle = (i+j/(detail-1))*math.pi*.5
            points.append((x+corner*math.cos(angle),y+corner*math.sin(angle)))
    return points


def kept_iron(me, low):
    """Keep the original fixed castings, floor feet and their hardware."""
    link = defaultdict(list)
    for edge in me.edges:
        a,b = edge.vertices
        link[a].append(b)
        link[b].append(a)
    faces_at = defaultdict(set)
    for p in me.polygons:
        for i in p.vertices:
            faces_at[i].add(p.index)
    unseen = set(range(len(me.vertices)))
    geometry = Geometry()
    while unseen:
        vertices = [unseen.pop()]
        for i in vertices:
            for j in link[i]:
                if j in unseen:
                    unseen.remove(j)
                    vertices.append(j)
        faces = [me.polygons[i] for i in sorted({f for vi in vertices for f in faces_at[vi]})]
        slots = {me.materials[f.material_index].name for f in faces}
        width = max(me.vertices[i].co.x for i in vertices)-min(me.vertices[i].co.x for i in vertices)
        top = max(me.vertices[i].co.z for i in vertices)
        iron = slots=={"M_C7M_CastIron"} and width<.29 and top<.553
        bolt = slots=={"M_C7M_PatinatedBrass"} and top<.10 and not low
        if iron or bolt:
            indices = {v:i for i,v in enumerate(vertices)}
            geometry.add([tuple(me.vertices[i].co) for i in vertices],
                         [tuple(indices[i] for i in f.vertices) for f in faces],
                         IRON if iron else BRASS,[f.use_smooth for f in faces])
    return geometry


def box(geometry, at, dimensions, slot):
    x,y,z = at
    a,b,c = (d*.5 for d in dimensions)
    geometry.rows([[(x+u*a,y+v*b,z+h) for u,v in ((-1,-1),(1,-1),(1,1),(-1,1))]
                   for h in (-c,c)],slot,sharp_bands=(0,))


def side_plate(geometry, x, profile, half_width, slot):
    geometry.rows([[(x+dx,y,z) for y,z in profile] for dx in (-half_width,half_width)],
                  slot,sharp_bands=(0,))


def arm_and_hinge(geometry, low):
    for side in (-1,1):
        x=side*.29
        if low:
            box(geometry,(x,.005,.022),(.103,.425,.044),IRON)
        handle = ((-.245,.020,.592,.017),(-.221,.032,.595,.024),
                  (-.097,.035,.599,.027),(.14,.030,.601,.028),(.263,.022,.603,.018))
        if low:
            handle = handle[::2]
        geometry.rows([[(x+w*math.cos(j*math.tau/8),y,z+h*math.sin(j*math.tau/8))
                        for j in range(8)] for y,w,z,h in handle],WOOD)
        if not low:
            side_plate(geometry,x,[(-.132,.488),(-.133,.549),(-.112,.585),
                                    (-.055,.575),(-.054,.512),(-.084,.491)],.013,IRON)
            side_plate(geometry,x,[(.026,.421),(.050,.476),(.170,.455),
                                    (.225,.426),(.239,.401),(.204,.374),(.118,.382)],.023,IRON)
            # Fixed bushing and washer sit around the untouched seat pivot.
            geometry.rows([[(side*p,.200+r*math.cos(j*math.tau/8),.408+r*math.sin(j*math.tau/8))
                            for j in range(8)] for p,r in
                           ((.258,.029),(.270,.037),(.305,.037),(.316,.029),(.325,.024))],
                          [IRON]*16+[BRASS]*16+[IRON,BRASS],sharp_bands=(0,3))
            box(geometry,(side*.253,.142,.384),(.027,.058,.032),IRON)
        else:
            side_plate(geometry,x,[(.040,.43),(.069,.465),(.218,.432),(.217,.384),(.095,.394)],.022,IRON)


def backrest(geometry, low):
    ca,sa = math.cos(.11),math.sin(.11)

    def back(u,v,offset,front=False):
        y=.282+offset*ca+v*sa
        z=.772-offset*sa+v*ca
        # Clearance for the rising seat pan at the bottom of the rider's back pad.
        if front:
            y=max(y,.217-.013*max(0,min(1,(z-.570)/.194)))
        return (u,y,z)

    detail = 2 if low else 3
    shell = ((-.037,.261,.288,.064),(-.018,.273,.301,.070),
             (.023,.271,.299,.067),(.040,.256,.286,.063))
    if low:
        shell = (shell[0],shell[2],shell[-1])
    geometry.rows([[back(u,v,d) for u,v in rounded_outline(w,h,r,detail)]
                   for d,w,h,r in shell],WOOD)
    rear = ((.032,.245,.270,.059),(.042,.247,.272,.063),
            (.055,.237,.263,.067),(.058,.217,.239,.058))
    front = ((-.020,.242,.266,.056),(-.044,.247,.274,.066),
             (-.077,.243,.270,.073),(-.092,.219,.244,.067))
    for profile, facing in ((rear,False),(front,True)):
        if low:
            profile=(profile[0],profile[-1])
        rings=[]
        for row,(d,w,h,r) in enumerate(profile):
            circle=[]
            for u,v in rounded_outline(w,h,r,detail):
                press = math.exp(-((u/.175)**2)-((v+.035)/.234)**2)
                shift = (.0065 if facing else -.0026)*press if row==len(profile)-1 else 0
                circle.append(back(u,v,d+shift,facing))
            rings.append(circle)
        n=len(rings[0])
        slots = [WELT]*n+[VELVET,VELVET] if low else [VELVET]*n+[WELT]*n+[VELVET]*n+[VELVET,VELVET]
        geometry.rows(rings,slots)
    # Brass carrier. The individual enamel face is generated in the opera model.
    profile=((.323,.059,.025,.008),(.347,.062,.027,.008),(.3615,.059,.025,.008))
    if low:
        profile=(profile[0],profile[-1])
    geometry.rows([[(x,y,.908+z) for x,z in rounded_outline(w,h,r,2)]
                   for y,w,h,r in profile],BRASS,sharp_bands=(0,1))


def seat_pan(low):
    geometry=Geometry()
    detail=2 if low else 3
    wood = ((-.026,.238,.215,.050),(.010,.255,.232,.065),(.031,.243,.220,.061))
    if low:
        wood=(wood[0],wood[-1])
    geometry.rows([[(x,y-.215,z) for x,y in rounded_outline(w,d,r,detail)]
                   for z,w,d,r in wood],0)
    pad = ((.016,.240,.224,.063),(.033,.262,.245,.074),(.060,.263,.245,.076),
           (.089,.249,.232,.077),(.113,.212,.190,.064))
    if low:
        pad=(pad[0],pad[2],pad[-1])
    rings=[]
    for i,(h,w,d,r) in enumerate(pad):
        ring=[]
        for x,y in rounded_outline(w,d,r,detail):
            front_back = y-.218
            press = .015*math.exp(-((x+.015)/.145)**2-((y-.036)/.108)**2)
            rear_clearance = .055*math.exp(-((front_back+.035)/.129)**2)
            strength=max(0,(h-.043)/.070)
            ring.append((x,front_back,h-strength*(press+rear_clearance)))
        rings.append(ring)
    # The rounded shoulder reads as the stitched edge with the velvet roughness variation.
    geometry.rows(rings,1)
    if not low:
        # The moving pawl supports the pan through the fixed bushing.
        for side in (-1,1):
            side_plate(geometry,side*.245,
                       ((-.123,.036),(-.103,.006),(-.028,-.023),(.013,-.014),
                        (.020,.011),(-.028,.019)),.014,2)
    return geometry


def upholster(obj, me, seat):
    obj.data=me
    for face in me.polygons:
        if me.materials[face.material_index].name == FABRIC and len(face.vertices)>4:
            face.use_smooth = True
    triangulate(me)

    def fabric_uv(_,face,material,point):
        if material.name!=FABRIC:
            return None
        u=.5+point.x/(.545 if seat else .534)
        t=.5+(point.y+.218)/.510 if seat else .5+(point.z-.770)/.617
        if seat and abs(face.normal.z)<.43:
            t=.035+point.z*.96 if face.normal.y<0 else .89-point.z*.83
        u=max(.014,min(.986,u))
        t=max(.017,min(.983,t))
        return (u,.019+.467*t+(0 if seat else .493))
    atlas_uv(obj,fabric_uv)


def refine(directory):
    velvet=velvet_maps(directory)
    mats=[bpy.data.materials[name] for name in ("M_C7M_CastIron","M_C7M_PatinatedBrass","M_C7M_Walnut")]
    wool=bpy.data.materials["M_C7M_Wool"]
    targets={}
    for lod in (0,1):
        name=f"{KEY}_LOD{lod}"
        collection=bpy.data.collections[name]
        collection.hide_viewport=collection.hide_render=False
        root=next(o for o in collection.objects if o.type=="EMPTY" and not o.parent)
        fixed=next(o for o in collection.objects if o.type=="MESH" and o.parent==root)
        moving=next(o for o in collection.objects if o.type=="MESH" and o.parent!=root)
        base=fixed.get("C7SeatStructureSource")
        if base is None:
            base=fixed.data
            fixed["C7SeatStructureSource"]=base
        geometry=kept_iron(base,lod==1)
        arm_and_hinge(geometry,lod==1)
        backrest(geometry,lod==1)
        upholster(fixed,geometry.mesh(fixed.name+"_Refined",mats+[velvet,wool]),False)
        upholster(moving,seat_pan(lod==1).mesh(moving.name+"_Refined",[mats[2],velvet]+([] if lod else [mats[0]])),True)
        bake_ao(collection.objects,.109)
        targets[name]=(root,list(collection.objects))
    return targets,velvet


def export(directory, targets, material):
    alias=bpy.data.materials[SLOT]
    alias.name=SLOT+"_TrimAtlas"
    material.name=SLOT
    try:
        records=pipeline.export_pack(directory,targets)
    finally:
        material.name=FABRIC
        alias.name=SLOT
    if not all(value["通过"] for value in records.values()):
        raise RuntimeError("The auditorium seats failed the FBX round trip.")
    return records


if __name__=="__main__":
    directory=Path(sys.argv[sys.argv.index("--")+1])
    bpy.context.scene.frame_set(1)
    targets,fabric=refine(directory)
    export(directory,targets,fabric)
    for name in targets:
        collection=bpy.data.collections[name]
        collection.hide_viewport=collection.hide_render=name.endswith("LOD1")
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(directory/"C7_Modules.blend"),compress=True)
