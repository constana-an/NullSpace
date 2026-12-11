"""Dressed stage light cabinet lens and cast-glass finish."""

import math
from pathlib import Path

import bpy
import numpy as np


LENS_RADIUS = .092


def save_map(folder, name, pixels):
    height, width = pixels.shape[:2]
    image = bpy.data.images.new(name, width=width, height=height, alpha=False)
    image.colorspace_settings.name = "Non-Color"
    rgba = np.ones((height, width, 4), np.float32)
    if pixels.ndim == 2:
        rgba[:,:,:3] = pixels[:,:,None]
    else:
        rgba[:,:,:3] = pixels
    image.pixels.foreach_set(rgba.reshape(-1))
    image.filepath_raw = str(folder/f"{name}.png")
    image.file_format = "PNG"
    image.save()
    image.pack()
    return image


def textures(base):
    folder = Path(base)/"Textures"
    folder.mkdir(exist_ok=True)
    v,u = np.mgrid[:256,:256]/255.
    x,y = u*2-1,v*2-1
    prof = np.hypot(x+.073,y-.064)
    core = np.exp(-5.2*prof**2)
    shoulder = np.exp(-2.0*prof**2)
    rings = .982+.018*np.cos(31*prof)
    ground = .11+.89*(.71*core+.29*shoulder)
    hot = save_map(folder,"T_C7P2_CabinetLens_Emission",np.clip(ground*rings,0,1))

    v,u = np.mgrid[:512,:256]/np.array([511.,255.])[:,None,None]
    x,y = u*math.tau,v*math.tau
    waviness = .28*np.sin(x*2.0+y*.70)+.19*np.cos(x*.7-y*1.4)
    glass = (.53*np.sin(29*x+waviness)+.29*np.sin(31*y+.78*x)
             +.17*np.cos(61*x-7*y)+.065*np.sin(117*y+36*x))
    dx = np.gradient(glass,axis=1)*.21
    dy = np.gradient(glass,axis=0)*.21
    n = np.dstack((-dx,-dy,np.ones_like(dx)))
    n = n / np.linalg.norm(n,axis=2,keepdims=True)*.5+.5
    normal = save_map(folder,"T_C7P2_CabinetPane_N",n)
    return hot, normal


def material(name, hot_map):
    mat=bpy.data.materials.new(name)
    mat.diffuse_color=(.69,.52,.32,1)
    m=mat.node_tree
    bsdf=next(node for node in m.nodes if node.type=="BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value=mat.diffuse_color
    bsdf.inputs["Roughness"].default_value=.57
    bsdf.inputs["Emission Strength"].default_value=8.4
    texture=m.nodes.new("ShaderNodeTexImage")
    texture.image=hot_map
    mixed=m.nodes.new("ShaderNodeMixRGB")
    mixed.blend_type="MULTIPLY"
    mixed.inputs[0].default_value=1
    mixed.inputs[2].default_value=(1,.69,.38,1)
    m.links.new(texture.outputs["Color"],mixed.inputs[1])
    m.links.new(mixed.outputs[0],bsdf.inputs["Emission Color"])
    return mat


def turned(mesh, v, root, name, x, z, cross_section, material, count, closed=False):
    verts=[(x+r*math.cos(i*math.tau/count),y,z+r*math.sin(i*math.tau/count))
           for y,r in cross_section for i in range(count)]
    faces=[]
    for stage in range(len(cross_section) if closed else len(cross_section)-1):
        a=stage*count
        b=((stage+1)%len(cross_section))*count
        faces.extend((a+i,a+(i+1)%count,b+(i+1)%count,b+i) for i in range(count))
    if not closed:
        faces += [tuple(range(count-1,-1,-1)),
                  tuple(range(len(verts)-count,len(verts)))]
    obj=mesh(name,verts,faces,material,v,root)
    for poly in obj.data.polygons:
        if len(poly.vertices)==4:
            poly.use_smooth=True
    return obj


def lamps(mesh, cyl, box, v, root, brass, iron, cold, live):
    for x in (-.314,0,.314):
        hot=x<0
        z=.784 if hot else .520
        cyl(v,root,'Reflector',x,.051,z,.110,.157,iron,'Y',24)
        turned(mesh,v,root,'LensRetainer',x,z,
            [(-.021,.090),(-.026,.114),(-.044,.119),(-.061,.110),(-.064,.095),
             (-.053,.086),(-.040,.089)],brass,32 if hot else 24,True)
        for a in (.32,2.41,4.50):
            cyl(v,root,'LensRetainerScrews',x+.106*math.cos(a),-.063,
                z+.106*math.sin(a),.007,.008,iron,'Y',10)
        obj=turned(mesh,v,root,'OpalLampLens' if hot else 'LampGlass',x,z,
            [(-.043,.088),(-.055,.092),(-.069,.079),(-.079,.055),(-.083,.021)],
            live if hot else cold,32 if hot else 24)
        if hot:
            obj["c7_cabinet_front_uv"]=True
        box(v,root,'LampSocketAngle',x,.116,.647 if hot else .406,.127,.095,.139,iron,.011)
        if hot:
            box(v,root,'RiserFoot',x,.090,.380,.215,.179,.030,iron,.008)
            box(v,root,'ReflectorRiser',x,.115,.521,.101,.107,.282,iron,.009)
            for side in (-1,1):
                cyl(v,root,'RiserFootScrews',x+side*.075,.082,.398,.011,.009,brass,'Z',8)
    for x in (-.48,.48):
        box(v,root,'CradleEndStops',x,.103,.360,.043,.287,.061,iron,.007)


def set_front_uv(obj):
    mesh=obj.data
    uv=mesh.uv_layers[0]
    lo=[min(v.co[i] for v in mesh.vertices) for i in (0,2)]
    hi=[max(v.co[i] for v in mesh.vertices) for i in (0,2)]
    for face in mesh.polygons:
        major=max(range(3),key=lambda i:abs(face.normal[i]))
        for index in face.loop_indices:
            co=mesh.vertices[mesh.loops[index].vertex_index].co
            if major==1:
                uv.data[index].uv=((co.x-lo[0])/(hi[0]-lo[0]),
                                   (co.z-lo[1])/(hi[1]-lo[1]))
            elif major==0:
                uv.data[index].uv=(co.y*.31+.46,(co.z-lo[1])*.84)
            else:
                uv.data[index].uv=((co.x-lo[0])*.84,co.y*.31+.46)
