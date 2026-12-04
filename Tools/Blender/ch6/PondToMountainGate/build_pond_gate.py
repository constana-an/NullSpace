"""Snow Inn dawn art assembly, following Act3_Dawn and the Water_01 optical layout."""
import json
import math
from pathlib import Path
import random
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
import numpy as np

ROOT = next((p for p in Path(__file__).resolve().parents if (p/"Assets/_Project/Data/Levels").is_dir()),
            Path("/Users/shijiean/Dev/NullSpace"))
sys.path.insert(0, str(ROOT/"Tools/Blender/ch6/inn"))
import igeom as geo
import ipal

OUT = Path(sys.argv[sys.argv.index("--")+1]).resolve()
OUT.mkdir(parents=True,exist_ok=True)
PARTS = ROOT/"Tools/Blender/parts"
SAMPLE = ROOT/"Assets/_Project/Data/Levels/Sandbox_SnowInn_Water_01.json"
DAWN = ROOT/"Documentation/GDD/c6/zones/Act3_Dawn_v0.1.md"
water01 = json.loads(SAMPLE.read_text())
pond, ledge = water01["rooms"]
assert pond["size"] == dict(x=16,y=6,z=14) and ledge["size"] == dict(x=6,y=4,z=8)
assert ledge["position"] == dict(x=-13.5,y=1.6,z=.5)
RNG = random.Random(229)
SCENE = bpy.context.scene
SCENE.unit_settings.system = "METRIC"
SCENE.unit_settings.scale_length = 1
for item in list(bpy.data.objects):
    bpy.data.objects.remove(item,do_unlink=True)


def xyz(p):
    return Vector((p["x"],p["z"],p["y"]))


def unity(p):
    return [round(float(p[0]),6),round(float(p[2]),6),round(float(p[1]),6)]


def collection(name):
    result = bpy.data.collections.new(name)
    SCENE.collection.children.link(result)
    return result


pond_origin = Vector((0,40,0))
ledge_origin = pond_origin+xyz(ledge["position"])
groups = {}
for key, label, offset, room in [
    ("PondBasin","01 / Stone pools and deck",pond_origin,"Room_POND"),
    ("PondWalls","02 / Timber enclosure and low window",pond_origin,"Room_POND"),
    ("PondGallery","03 / Gallery roof and inlet screen",pond_origin,"Room_POND"),
    ("Ledge","04 / Platform and stone retaining wall",ledge_origin,"Room_LEDGE"),
    ("MountainGate","05 / Mountain gate and rear crest",ledge_origin,"Room_LEDGE"),
    ("FloatB","06 / Optional platform skin",pond_origin,"Room_POND"),
]:
    groups[key] = (collection(label),offset,room)
preview = collection("07 / Preview water, membranes, cameras and lighting")
materials = {}
recipes = {}


def srgb(h):
    c=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c)


def pbr(key,h,rough,texture=None,metal=0,em=0):
    name="M_PG_"+key
    ipal.HEX[key]="#"+h
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    m.diffuse_color=(*srgb(h),1)
    m.roughness,m.metallic=rough,metal
    shader=next(n for n in m.node_tree.nodes if n.type=="BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value=m.diffuse_color
    shader.inputs["Roughness"].default_value=rough
    shader.inputs["Metallic"].default_value=metal
    if em:
        shader.inputs["Emission Color"].default_value=m.diffuse_color
        shader.inputs["Emission Strength"].default_value=em
    if texture:
        img=m.node_tree.nodes.new("ShaderNodeTexImage")
        img.image=texture
        mult=m.node_tree.nodes.new("ShaderNodeMixRGB")
        mult.blend_type="MULTIPLY"
        mult.inputs[0].default_value=1
        mult.inputs[2].default_value=m.diffuse_color
        m.node_tree.links.new(img.outputs["Color"],mult.inputs[1])
        m.node_tree.links.new(mult.outputs[0],shader.inputs["Base Color"])
    materials[key]=m
    recipes[name]={"baseColorSRGB":"#"+h,"smoothness":round(1-rough,2),"metallic":metal,
                   "emissionMultiplier":em,"baseMap":f"Textures/{texture.name}" if texture else None}
    return m


def tile_textures():
    dst=OUT/"Textures"
    dst.mkdir(exist_ok=True)
    n=512
    rng=np.random.default_rng(821)
    f=np.fft.fftfreq(n)*n
    freq=np.hypot(f[:,None],f[None,:])
    white=np.fft.fft2(rng.normal(size=(n,n)))

    def band(a,b):
        noise=np.fft.ifft2(white*((freq>=a)&(freq<b))).real
        return np.clip(noise/noise.std(),-3,3)

    low,mid,high=band(1,14),band(14,90),band(90,255)
    grain=np.sin(np.arange(n)[None,:]*(math.tau*42/n)+.71*low+.28*mid)
    data={"VolcanicStone":.79+.034*low+.037*mid+.022*high-.065*(high<-1.6),
          "Cedar":.83+.035*low+.020*mid+.03*grain+.008*high,
          "Plaster":.91+.025*low+.020*mid+.018*high}
    maps={}
    for key,pixels in data.items():
        fn=f"T_PG_{key}.png"
        buf=np.ones((n,n,4),dtype="float32")
        buf[:,:,:3]=np.clip(pixels,0,1)[:,:,None]
        temp=bpy.data.images.new(fn,n,n,alpha=False)
        temp.pixels.foreach_set(buf.ravel())
        temp.filepath_raw=str(dst/fn)
        temp.file_format="PNG"
        temp.save()
        bpy.data.images.remove(temp)
        im=bpy.data.images.load(str(dst/fn),check_existing=False)
        im.pack()
        im.filepath="//Textures/"+fn
        maps[key]=im
    return maps


textures=tile_textures()
for key,h,r,t in [
    ("Basalt","393E4A",.75,"VolcanicStone"),("BasaltBlue","535C67",.69,"VolcanicStone"),
    ("StoneEdge","75818A",.58,"VolcanicStone"),("BasinSlate","394D55",.60,"VolcanicStone"),
    ("BasinSlateLight","56686C",.67,"VolcanicStone"),("Cedar","996945",.57,"Cedar"),
    ("CedarDark","573926",.63,"Cedar"),("CedarHoney","AD8052",.54,"Cedar"),
    ("DeckWet","664E3C",.47,"Cedar"),("DeckWarm","72543D",.59,"Cedar"),
    ("Plaster","BBB3A2",.82,"Plaster"),("WallIndigo","454C5C",.81,"Plaster"),
    ("Paper","F2DBA0",.79,"Plaster"),("Ridge","353949",.67,"VolcanicStone"),
    ("Snow","E0E7EE",.88,"Plaster"),("DeepSnow","B8C9D2",.9,"Plaster"),
    ("GateShutter","927456",.65,"Cedar"),
]:
    pbr(key,h,r,textures[t])
pbr("Bronze","B89665",.38,metal=1)
pbr("Lamp","FFD79A",.46,em=2.3)
pbr("Lacquer","B6483B",.39)
pbr("SillBlack","282F34",.76)


def mesh(group,buf,bevel=0):
    obj=buf.build()
    for col in list(obj.users_collection):
        col.objects.unlink(obj)
    col,origin,_=groups[group]
    col.objects.link(obj)
    obj.location=origin
    me=obj.data
    keys=list(dict.fromkeys(buf.keys))
    for key in keys:
        me.materials.append(materials[key])
    for face,key in zip(me.polygons,buf.keys):
        face.material_index=keys.index(key)
    me.uv_layers.remove(me.uv_layers["Detail"])
    uv=me.uv_layers["Light"]
    uv.name="UV0_Tile"
    for face,key in zip(me.polygons,buf.keys):
        ax=max(range(3),key=lambda i:abs(face.normal[i]))
        ua,va=((1,2),(0,2),(0,1))[ax]
        # Timber grain stays parallel to the longer stock direction.
        l=face.loop_indices
        if key in ("Cedar","CedarDark","CedarHoney","DeckWet","DeckWarm","GateShutter"):
            us=[me.vertices[me.loops[i].vertex_index].co[ua] for i in l]
            vs=[me.vertices[me.loops[i].vertex_index].co[va] for i in l]
            if max(us)-min(us)>max(vs)-min(vs):
                ua,va=va,ua
            scales=(2.0,.62)
        else:
            scales=(1.0,1.0)
        for i in l:
            p=me.vertices[me.loops[i].vertex_index].co
            uv.data[i].uv=(p[ua]*scales[0],p[va]*scales[1])
    if bevel:
        mod=obj.modifiers.new("Chamfer","BEVEL")
        mod.width=bevel
        mod.segments=1 if bevel<.02 else 2
        mod.harden_normals=True
        normals=obj.modifiers.new("Face-weighted normals","WEIGHTED_NORMAL")
        normals.keep_sharp=True
    return obj


def boxes(group,name,parts,bevel=0):
    buf=geo.Buf(name)
    for center,size,key in parts:
        geo.box(buf,center,size,key)
    return mesh(group,buf,bevel)


def box(group,name,c,s,key,b=0):
    return boxes(group,name,[(c,s,key)],b)


def asset(group,asset_name,local,prefix,rotation=0):
    path=next(PARTS.rglob("SM_SnowInn_"+asset_name+".blend"))
    with bpy.data.libraries.load(str(path)) as (source,dest):
        dest.objects=source.objects
    col,origin,_=groups[group]
    imported=[o for o in dest.objects if o is not None and o.type=="MESH"]
    names={}
    for o in imported:
        col.objects.link(o)
        o.name=prefix+"_"+o.name
        transform=o.matrix_world.copy()
        o.matrix_world=Matrix.Translation(origin+Vector(local)) @ Matrix.Rotation(rotation,4,"Z") @ transform
        names[o.name]=o
        for i,m in enumerate(o.data.materials):
            original=bpy.data.materials.get(m.name.split(".")[0])
            if original and original != m:
                o.data.materials[i]=original
                m=original
            if m.name not in recipes:
                shader=next((n for n in m.node_tree.nodes if n.type=="BSDF_PRINCIPLED"),None)
                collinear=shader.inputs["Base Color"].default_value if shader else m.diffuse_color
                to_srgb=lambda c: 12.92*c if c<=.0031308 else 1.055*c**(1/2.4)-.055
                val="".join(f"{round(min(1,max(0,to_srgb(c)))*255):02X}" for c in collinear[:3])
                recipes[m.name]={"baseColorSRGB":"#"+val,
                    "smoothness":round(1-shader.inputs["Roughness"].default_value,2) if shader else .4,
                    "metallic":round(shader.inputs["Metallic"].default_value,2) if shader else 0,
                    "emissionMultiplier":0,"baseMap":None}
    return names


def basin():
    group="PondBasin"
    # Exterior floor split around the original 2.20m floor hatch.
    xmin,xmax,ymin,ymax=-8.25,8.25,-7.25,7.25
    hatch=pond["doors"][0]
    hx,hy=hatch["offset"],hatch["offsetZ"]
    a,b,c,d=hx-1.1,hx+1.1,hy-1.1,hy+1.1
    pieces=((xmin,a,ymin,ymax),(b,xmax,ymin,ymax),(a+.003,b-.003,ymin,c),(a+.003,b-.003,d,ymax))
    boxes(group,"POND_Substrate", [(((l+r)/2,(s+n)/2,-.138),(r-l,n-s,.220),"Basalt")
                                  for l,r,s,n in pieces],.004)
    rock=[]
    for item in pond["pools"]:
        x,y,z=xyz(item["center"])
        w,depth,_=xyz(item["size"])
        nx,ny=10,round(depth/.5)
        xa=[x-w/2+i*w/nx for i in range(nx+1)]
        ya=[y-depth/2+i*depth/ny for i in range(ny+1)]
        if item["id"]=="Pool_A":
            xa=sorted(set(xa+[a,b]))
            ya=sorted(set(ya+[c,d]))
        for l,r in zip(xa,xa[1:]):
            for s,n in zip(ya,ya[1:]):
                u,v=(l+r)/2,(s+n)/2
                if a<u<b and c<v<d:
                    continue
                rock.append(((u,v,-.016),(r-l-.008,n-s-.008,.032),
                             RNG.choices(("BasinSlate","BasinSlateLight","BasaltBlue"),(7,2,1))[0]))
    boxes(group,"POND_BasinSlate",rock,.003)

    for item in pond["fixtures"]:
        label=item["id"]
        if label=="Screen":
            continue
        origin,sz=xyz(item["center"]),xyz(item["size"])
        xx,yy,zz=origin
        w,depth,h=sz
        top=zz+h/2
        height=h-.065
        # All facing parts stay inside the fixture footprints and keep the top at the gameplay elevation.
        core=((xx,yy,zz-.0325),(w-.034,depth-.034,height),"Basalt")
        rim=((xx,yy,top-.1275),(w-.014,depth-.014,.153),"StoneEdge")
        boxes(group,"POND_"+label+"_Stone",[core,rim],.008)
        slats=[]
        count=max(6,round(w/.245))
        dl=w/count
        for i in range(count):
            tile_x=xx-w/2+(i+.5)*dl
            slat_low=-depth/2+.009
            slat_high=depth/2-.009
            if label=="Deck_S" and tile_x<-3:
                slat_high-=.175
            if label=="Deck_N":
                slat_low+=.175
            if label=="Deck_C" and i==0:
                dl_width=dl-.011-.171
                tile_x+=.0855
            else:
                dl_width=dl-.011
            slats.append(((tile_x,yy+(slat_low+slat_high)/2,top-.031),(dl_width,slat_high-slat_low,.062),
                          RNG.choice(("DeckWet","DeckWarm","DeckWarm","CedarDark"))))
        boxes(group,"POND_"+label+"_Hinoki",slats,.004)
    rim=[((hx+s*1.145,hy,.0033),(.085,2.38,.0038),"Lacquer") for s in (-1,1)]
    rim += [((hx,hy+s*1.145,.0046),(2.194,.085,.0042),"Lacquer") for s in (-1,1)]
    boxes(group,"POND_HatchFlushTrim",rim,.001)
    # Dark flush caps replace the wood visually at the edge, keeping the authored deck elevation.
    caps=[]
    for i in range(14):
        yy=-2.75+i*.5
        caps.append(((-2.915,yy,.868),(.159,.489,.064),"BasaltBlue" if i%4 else "StoneEdge"))
    for j in range(10):
        xx=-7.75+j*.5
        for yy in (-3.098,4.098):
            caps.append(((xx,yy,.868),(.489,.171,.064),"BasaltBlue" if j%4 else "StoneEdge"))
    boxes(group,"POND_WetStoneCoping",caps,.003)


basin()

# Permanent wall openings from Act 1 and Act 3, plus the sandbox low window.
# These values are recorded in the handoff so the art can follow eventual authored chapter JSON.
door_specs = [
    ("Socket_POND_S","South",-6.0,.9),
    ("Socket_POND_W","West",-5.5,.9),
    ("Socket_POND_E","East",2.5,.8),
    ("Socket_POND_R","North",1.5,.9),
    ("Socket_POND_UP","North",5.5,2.5),
]
win=pond["windows"][0]
wx=-8.125
win_center=win["offset"]
sill=win["elevation"]
ww,wh=win["width"],win["height"]
ledge_gate_x=3.125
clear_window= (win_center-ww/2,win_center+ww/2,sill,sill+wh)


def wall_box(side, along, height, width, depth, tall, inset=0):
    edge={"South":-7.125,"North":7.125,"West":-8.125,"East":8.125}[side]
    edge -= math.copysign(inset,edge)
    if side in ("South","North"):
        return (along,edge,height),(width,depth,tall)
    return (edge,along,height),(depth,width,tall)


def solid_wall(side, limit, cutouts):
    """Extrude a shared, watertight 2-D cell outline around the authored apertures."""
    xs=sorted({-limit,limit,*[v for l,r,_,_ in cutouts for v in (l,r)]})
    zs=sorted({0,.78,3.08,4.9,6.0,*[v for _,_,b,t in cutouts for v in (b,t)]})
    occupied={}
    for i,(l,r) in enumerate(zip(xs,xs[1:])):
        for j,(b,t) in enumerate(zip(zs,zs[1:])):
            a,h=(l+r)/2,(b+t)/2
            if not any(aa<a<bb and cc<h<dd for aa,bb,cc,dd in cutouts):
                occupied[(i,j)]=(l,r,b,t)
    buf=geo.Buf("POND_"+side+"_WallCore")
    origin=Vector(wall_box(side,0,0,1,1,1)[0])
    tangent=Vector((1,0,0) if side in ("North","South") else (0,1,0))
    up=Vector((0,0,1))
    normal=tangent.cross(up)
    for (i,j),(l,r,b,t) in occupied.items():
        q=origin+tangent*l+up*b
        a=tangent*(r-l)
        h=up*(t-b)
        depth=normal*.248
        near=q-depth/2
        far=q+depth/2
        color="WallIndigo" if t<=.78 else "Plaster"
        buf.quad(near,a,h,color,-normal)
        buf.quad(far,a,h,color,normal)
        for neighbor,start,edge,norm in (
            ((i-1,j),near,h,-tangent),((i+1,j),near+a,h,tangent),
            ((i,j-1),near,a,-up),((i,j+1),near+h,a,up),
        ):
            if neighbor not in occupied:
                buf.quad(start,edge,depth,color,norm)
    return mesh("PondWalls",buf)


def build_walls():
    group="PondWalls"
    sills=[]
    for side in ("North","South","West","East"):
        limit=8.25 if side in ("North","South") else 6.997
        cutouts=[(off-1.25,off+1.25,z,z+2.35) for _,wall,off,z in door_specs if wall==side]
        if side=="West":
            l,r,b,t=clear_window
            cutouts.append((l-.1,r+.1,b-.1,t+.1))
        xs=sorted({-limit,limit,*[k for l,r,_,_ in cutouts for k in (l,r)]})
        under,posts=[],[]
        for l,r in zip(xs,xs[1:]):
            zs=sorted({0,.78,3.08,4.9,6.0,*[k for a,b,c,d in cutouts if l>=a-1e-6 and r<=b+1e-6 for k in (c,d)]})
            for b,t in zip(zs,zs[1:]):
                x,z=(l+r)/2,(b+t)/2
                if any(a<x<r0 and b0<z<t0 for a,r0,b0,t0 in cutouts):
                    continue
                if t-b > .12:
                    n=max(1,round((r-l)/1.58))
                    step=(r-l)/n
                    for k in range(n):
                        u=l+(k+.5)*step
                        col="BasaltBlue" if z<.78 else ("Plaster" if z<4.9 else "CedarDark")
                        under.append((*wall_box(side,u,z,step-.021,.043,t-b-.025,.119),col))
                    if side not in ("West",) and b>=.78 and t-b>.65 and z<4.9:
                        for k in range(n-1):
                            u=l+(k+1)*step
                            posts.append((*wall_box(side,u,z,.078,.070,t-b-.022,.139),"CedarDark"))
        solid_wall(side,limit,cutouts)
        boxes(group,"POND_"+side+"_FacingPanels",under,.009)
        if posts:
            boxes(group,"POND_"+side+"_TimberBays",posts,.009)
        # Keep the visual perimeter in the room; snow and cap sit above the tall enclosure.
        sills += [(*wall_box(side,0,5.945,limit*2-.027,.355,.13),"CedarDark"),
                  (*wall_box(side,0,6.058,limit*2-.040,.352,.111),"Snow")]
    boxes(group,"POND_ParapetSnowAndCap",sills,.013)
    girts=[]
    # Regular west wall framing keeps the low aperture distinguishable from the paper shutters.
    for a,b in ((-6.98,-4.25),(-4.25,-1.20),(-1.20,2.20),(2.20,4.85),(4.85,6.98)):
        for z in (3.44,4.87):
            girts.append((*wall_box("West",(a+b)/2,z,b-a-.016,.068,.113,.158),"CedarDark"))
    for yy in (-4.19,-2.62,-1.238,2.238,3.71,5.15,6.84):
        z=3.751 if yy < -1.20 and yy > -4.25 else 3.228
        tall=2.192 if z>3.7 else 3.232
        girts.append((*wall_box("West",yy,z,.126,.075,tall,.166),"CedarHoney"))
    boxes(group,"POND_WestTimberGirts",girts,.009)
    asset(group,"ReflectionWindow",(wx,win_center,sill),"POND_LowWindow",math.pi/2)
    # Behind the west wall, solid shoulders block oblique direct views from the other doorway.
    shoulders=[]
    for a,b in ((-7.24,-1.055),(2.055,7.24)):
        shoulders.append(((-8.397,(a+b)/2,2.58),(.33,b-a,5.18),"Basalt"))
    boxes(group,"POND_WestExteriorStoneReturns",shoulders,.011)
    # The sample trim is shallower than the 0.25m wall; add a dark reveal only outside the clear rays.
    dark=[]
    for s in (-1,1):
        dark.append(((wx,win_center+s*(ww/2+.053),sill+wh/2),(.247,.100,wh-.004),"SillBlack"))
    dark.append(((wx,win_center,sill-.052),(.247,ww-.004,.100),"SillBlack"))
    dark.append(((wx,win_center,sill+wh+.052),(.247,ww-.004,.100),"SillBlack"))
    boxes(group,"POND_LowWindowStoneReveals",dark,.003)


build_walls()


def gallery():
    group="PondGallery"
    # Recessed roof over the north gallery, clear of all reachable gates and the mirror sightline.
    roof_origin=(.3,5.84,5.27)
    cover=[(roof_origin,(15.24,2.22,.23),"CedarDark"),
           ((.3,5.92,5.43),(15.281,2.16,.145),"Ridge"),
           ((.3,5.82,5.559),(15.263,2.06,.112),"Snow"),
           ((.3,4.686,5.237),(15.285,.092,.255),"CedarHoney")]
    boxes(group,"POND_GalleryEave",cover,.019)
    rafters=[((i*.55,5.81,5.114),(.102,2.3,.135),"CedarHoney") for i in range(-12,14)]
    hang=[]
    for x in (-6.65,-2.15,2.88,6.64):
        hang += [((x,5.33,4.980),(.046,.046,.29),"Bronze"),
                 ((x,5.33,4.63),(.34,.34,.41),"Lamp"),
                 ((x,5.33,4.859),(.423,.423,.079),"CedarDark"),
                 ((x,5.33,4.410),(.393,.393,.062),"CedarDark")]
    boxes(group,"POND_EaveRafters",rafters,.006)
    boxes(group,"POND_GalleryAndon",hang,.008)
    # The north screen is 1.5 x 2.2 x 0.2 in the dawn spec, 0.5m narrower than the sandbox.
    b=(7.25,5.4,3.6)
    screen=[(b,(1.498,.178,2.2),"CedarDark")]
    for i in range(8):
        screen.append(((6.575+i*.19285,5.313,3.624),(.130,.025,2.114),
                        "CedarHoney" if i%3==0 else "Cedar"))
    boxes(group,"POND_Screen_Blocker",screen,.007)
    # Small snow banks along inaccessible upper eave borders, away from the playing surfaces.
    bank=[]
    for x in [-6.9,-5.5,-4.1,-2.7,3.0,5.3,6.8]:
        bank.append(((x,6.47,5.588),(RNG.uniform(.8,1.43),.71,.106),"DeepSnow"))
    boxes(group,"POND_EaveSnowBanks",bank,.035)


gallery()


def mountain_ledge():
    group="Ledge"
    box(group,"LEDGE_FlagstoneBase",(0,0,-.14),(6.50,8.48,.26),"Basalt",.013)
    floor=[]
    for i in range(8):
        for j in range(10):
            floor.append((((i-3.5)*.805,(j-4.5)*.84,-.024),(.795,.83,.048),
                          "BasaltBlue" if RNG.randrange(4) else "BasinSlate"))
    boxes(group,"LEDGE_Flagstones",floor,.007)
    # Stone face seen looking straight through the slot. Its cap stays below the portal sill.
    core=((2.93,0,-.804),(.45,8.22,1.6),"Basalt")
    box(group,"LEDGE_Retaining_Core",*core,.009)
    blocks=[]
    for row in range(4):
        for col in range(8):
            y=(col-3.5)*.99+(.14 if row%2 else 0)
            c=(3.17,y,-1.385+row*.386)
            blocks.append((c,(.12,.977,.367),"BasaltBlue" if RNG.randrange(4) else "Ridge"))
    boxes(group,"LEDGE_Retaining_StoneCourses",blocks,.019)
    box(group,"LEDGE_Retaining_Cap",(3.156,0,-.045),(.307,8.06,.067),"StoneEdge",.010)
    for sign in (-1,1):
        asset(group,"MountainGateRockScreen",(1.05,sign*3.04,-.011),
              "LEDGE_Rock_"+("North" if sign>0 else "South"),sign*math.pi/2)
    scene_gate=asset("MountainGate","MountainGate",(ledge_gate_x,0,0),"LEDGE_Gate",math.pi/2)
    lintel=scene_gate["LEDGE_Gate_Lacquered_Head"]
    lintel.location.x-=.0045
    for vertex in lintel.data.vertices:
        vertex.co.x *= .993
    asset("MountainGate","MountainGateRearPlaque",(ledge_gate_x+.282,0,2.465),
          "LEDGE_BackPlaque",math.pi/2)
    # Low carved brass mark as a material cue on the same red gate posts; upper crest is for the walkout.
    etch=[]
    for sign in (-1,1):
        etch.append(((ledge_gate_x+.102,sign*1.128,.406),(.011,.024,.265),"Bronze"))
    boxes("MountainGate","LEDGE_LowJambInlay",etch,.003)


mountain_ledge()

# Optional float is exported at the existing moving platform's pivot.
fl=pond["platforms"][0]
_,_,room_name=groups["FloatB"]
groups["FloatB"]=(groups["FloatB"][0],pond_origin+xyz(fl["center"]),room_name)
fx,fy,fh=xyz(fl["size"])
box("FloatB","POND_FloatB_Frame",(0,0,fh/2-.033),(fx,fy,fh-.066),"CedarDark",.028)
boxes("FloatB","POND_FloatB_Cedar",
    [(((i-5.5)*fx/12,0,fh-.033),(fx/12-.013,fy-.022,.066),"CedarHoney" if i%3 else "DeckWet")
     for i in range(12)],.006)
bpy.context.view_layer.update()

water_mat=bpy.data.materials.new("Preview / Pool_A live reflection")
water_mat.use_nodes=True
nodes,links=water_mat.node_tree.nodes,water_mat.node_tree.links
nodes.clear()
out=nodes.new("ShaderNodeOutputMaterial")
gloss=nodes.new("ShaderNodeBsdfAnisotropic")
gloss.inputs["Color"].default_value=(*srgb("B0D6D3"),1)
gloss.inputs["Roughness"].default_value=.005
skin=nodes.new("ShaderNodeBsdfDiffuse")
skin.inputs["Color"].default_value=(*srgb("405D62"),1)
mix=nodes.new("ShaderNodeMixShader")
mix.inputs[0].default_value=.81
links.new(skin.outputs[0],mix.inputs[1])
links.new(gloss.outputs[0],mix.inputs[2])
links.new(mix.outputs[0],out.inputs["Surface"])
noise=nodes.new("ShaderNodeTexNoise")
noise.inputs["Scale"].default_value=2.9
noise.inputs["Detail"].default_value=3
noise.inputs["Roughness"].default_value=.62
tc=nodes.new("ShaderNodeTexCoord")
links.new(tc.outputs["Object"],noise.inputs["Vector"])
ripple=nodes.new("ShaderNodeBump")
ripple.inputs["Strength"].default_value=0
ripple.inputs["Distance"].default_value=.105
links.new(noise.outputs["Fac"],ripple.inputs["Height"])
links.new(ripple.outputs["Normal"],gloss.inputs["Normal"])
links.new(ripple.outputs["Normal"],skin.inputs["Normal"])


def preview_plane(name,origin,width,depth,material):
    me=bpy.data.meshes.new(name)
    me.from_pydata([(-width/2,-depth/2,0),(width/2,-depth/2,0),(width/2,depth/2,0),(-width/2,depth/2,0)],[],[(0,1,2,3)])
    obj=bpy.data.objects.new(name,me)
    preview.objects.link(obj)
    obj.location=origin
    obj.data.materials.append(material)
    return obj


pool=pond["pools"][0]
px,py,_=xyz(pool["center"])
pw,pd,_=xyz(pool["size"])
surface=pool["fullLevel"]
water=preview_plane("Preview_WaterA",pond_origin+Vector((px,py,surface)),pw,pd,water_mat)
# The model contains the physical aperture. Runtime owns the shutter and portal membranes.
# These simple substitutes are only present in the editable Blender preview collection.
def preview_boxes(group,name,parts,bevel=0):
    ob=boxes(group,name,parts,bevel)
    groups[group][0].objects.unlink(ob)
    preview.objects.link(ob)
    return ob


z=.011
preview_boxes("PondBasin","Preview_PoolHatchMembrane",
              [((px,py,-.027),(2.199,2.199,.038),"BasinSlate")],.003)
gate_shutter=preview_boxes("MountainGate","Preview_GateMembrane",
    [((ledge_gate_x+.020,(i-3.5)*.272,.108+z),(.057,.266,.236),"CedarDark") for i in range(8)]
    +[((ledge_gate_x+.011,(i-3.5)*.272,1.206),(.068,.266,1.96),"GateShutter") for i in range(8)]
    +[((ledge_gate_x+.051,0,.53),(.044,2.19,.092),"CedarDark"),
      ((ledge_gate_x+.052,0,1.68),(.044,2.19,.117),"CedarDark")],.004)
preview_trim=[]
for _,side,offset,elev in door_specs:
    preview_trim.append((*wall_box(side,offset,elev+1.175,2.50,.22,2.35),"CedarDark"))
    for i in range(6):
        span=offset+(i-2.5)*.342
        for j in range(4):
            preview_trim.append((*wall_box(side,span,elev+.32+j*.54,.30,.034,.454,.112),"Paper"))
preview_boxes("PondWalls","Preview_UnlinkedShutters",preview_trim,.002)

def cam(label,local_eye,local_target,lens):
    d=bpy.data.cameras.new(label)
    o=bpy.data.objects.new(label,d)
    preview.objects.link(o)
    o.location=pond_origin+Vector(local_eye)
    o.rotation_euler=(pond_origin+Vector(local_target)-o.location).to_track_quat("-Z","Y").to_euler()
    d.lens=lens
    d.clip_end=140
    return o


look=(-2.5,.5,2.55)
shots={
    "01_Courtyard":cam("01 / Courtyard from the south deck",(2.3,-5.8,2.70),(-4.30,2.45,1.65),25),
    "02_Direct":cam("02 / Look straight through the slot",look,(-8.125,.5,1.10),55),
    "03_Calm":cam("03 / Water clue, verified lookout",look,(-7.85,.5,.738),35),
    "06_Gate":cam("06 / Mountain gate assembly, isolated",(-7.2,-1.52,3.34),(-10.385,.5,3.12),25),
}


def light(label,local,target,power,color,size=None,other=None):
    d=bpy.data.lights.new(label,"SUN" if size is None else "AREA")
    o=bpy.data.objects.new(label,d)
    preview.objects.link(o)
    o.location=pond_origin+Vector(local)
    o.rotation_euler=(pond_origin+Vector(target)-o.location).to_track_quat("-Z","Y").to_euler()
    d.energy,d.color=power,srgb(color)
    if size is None:
        d.angle=math.radians(4)
    elif other is not None:
        d.shape,d.size,d.size_y="RECTANGLE",size,other
    else:
        d.shape,d.size="DISK",size
    return o


light("Dawn / winter sun",(8,-10,10),(-2,2,1),2.8,"FFD7AB")
light("Dawn / cool courtyard sky",(0,-.5,8.3),(0,1,0),1900,"DBEAFF",14)
light("Dawn / low west fill",(-3,-1.8,4.61),(-8,1.3,.8),230,"D6E6FF",5,6)
for x in (-6.65,-2.15,2.88,6.64):
    light("Dawn / gallery andon",(x,5.19,4.19),(x,5.4,.4),43,"FFC688",.46)
light("Dawn / gate bounce",(-8.67,-1.5,4.75),(-10.375,.5,2.35),98,"FFD0A0",2,2.1)
light("Dawn / red threshold edge",(-8.95,.9,2.57),(-10.40,.5,1.85),82,"FFCD9B",1.45)
light("Dawn / stone slit fill",(-8.55,.6,1.48),(-10.3,.55,.47),18,"BCD2E8",1.1)
world=bpy.data.worlds.new("Dawn / clear winter sky")
SCENE.world=world
world.use_nodes=True
n,l=world.node_tree.nodes,world.node_tree.links
bg=next(x for x in n if x.type=="BACKGROUND")
tc=n.new("ShaderNodeTexCoord")
separate=n.new("ShaderNodeSeparateXYZ")
ramp=n.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position=0
ramp.color_ramp.elements[0].color=(*srgb("B9D0DD"),1)
ramp.color_ramp.elements[1].position=.8
ramp.color_ramp.elements[1].color=(*srgb("687FA2"),1)
flip=n.new("ShaderNodeMath")
flip.operation="MULTIPLY"
flip.inputs[1].default_value=-1
l.new(tc.outputs["Normal"],separate.inputs[0])
l.new(separate.outputs["Z"],flip.inputs[0])
l.new(flip.outputs[0],ramp.inputs[0])
l.new(ramp.outputs[0],bg.inputs["Color"])
bg.inputs["Strength"].default_value=.55

geo.setup_cycles(40,bounces=4)
SCENE.cycles.glossy_bounces=4
SCENE.cycles.use_denoising=True
SCENE.cycles.use_adaptive_sampling=True
SCENE.cycles.transparent_max_bounces=6
SCENE.render.resolution_x,SCENE.render.resolution_y=1360,850
SCENE.render.image_settings.file_format="PNG"
SCENE.view_settings.view_transform="AgX"
SCENE.view_settings.look="AgX - Medium High Contrast"
SCENE.view_settings.exposure=.49
SCENE.camera=shots["03_Calm"]
SCENE.render.filepath="//Previews/03_Calm.png"
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=="VIEW_3D":
            a=area.spaces.active
            a.region_3d.view_perspective="CAMERA"
            a.overlay.show_overlays=False
            a.shading.color_type="MATERIAL"
bpy.context.view_layer.update()


def bvh(objects):
    """BVH over evaluated static geometry, before FBX conversion."""
    dg=bpy.context.evaluated_depsgraph_get()
    verts,faces,names=[],[],[]
    for obj in objects:
        o=obj.evaluated_get(dg)
        me=o.to_mesh()
        start=len(verts)
        verts.extend(o.matrix_world @ v.co for v in me.vertices)
        for f in me.polygons:
            faces.append(tuple(start+i for i in f.vertices))
            names.append(obj.name)
        o.to_mesh_clear()
    return BVHTree.FromPolygons(verts,faces),names


static=[o for key,(col,origin,room) in groups.items() for o in col.objects]
tree,tree_names=bvh(static)


def path_clear(p,q):
    ray=q-p
    return tree.ray_cast(p,ray.normalized(),ray.length-.003)[0] is None


def folded_path(eye,gate):
    virtual=eye.copy()
    virtual.z=surface*2-eye.z
    f=(surface-virtual.z)/(gate.z-virtual.z)
    point=virtual.lerp(gate,f)
    valid=abs(point.x-px)<=pw/2 and abs(point.y-pond_origin.y-py)<=pd/2
    return (valid and path_clear(eye,point) and path_clear(point,gate)),point


def verify_optics():
    target_x=ledge_origin.x+ledge_gate_x+.083
    targets=[Vector((target_x,ledge_origin.y+i,ledge_origin.z+j))
             for i in np.linspace(-1.04,1.04,13) for j in np.linspace(.075,2.12,17)]
    eye=pond_origin+Vector(look)
    reachable=[(t,folded_path(eye,t)[1]) for t in targets if folded_path(eye,t)[0]]
    assert len(reachable)>=12,len(reachable)
    assert not any(path_clear(eye,t) for t in targets)
    a=pond_origin+Vector((wx+.02,win_center,sill+wh*.5))
    ray=(a-eye).normalized()
    hit,_,idx,_=tree.ray_cast(eye,ray,14)
    assert hit is not None and tree_names[idx].startswith("LEDGE_Retaining"),(hit,tree_names[idx] if idx is not None else None)
    count=0
    # Sample the documented decks, float, gallery and drained floor at three player heights.
    for x in np.linspace(-7.6,7.6,20):
        for y in np.linspace(-6.6,6.6,18):
            floor=0 if x<-3 and -3<y<4 else 1.6 if x>3 and .5<y<4.5 else 2.5 if x>3 and y>4.5 else .9
            for jump in (0,.55,1.1):
                dry_eye=pond_origin+Vector((x,y,floor+1.65+jump))
                for target in targets[::4]:
                    assert not path_clear(dry_eye,target), (unity(dry_eye),unity(target))
                    count+=1
    # Check clear aperture at nine points across times five in height, through both faces of the wall.
    for y in np.linspace(clear_window[0]+.006,clear_window[1]-.006,9):
        for z in np.linspace(sill+.006,sill+wh-.006,5):
            p=pond_origin+Vector((wx+.20,y,z))
            assert path_clear(p,p+Vector((-.40,0,0))), (y,z)
    for across in np.linspace(-1.094,1.094,9):
        for height in np.linspace(.012,2.194,9):
            p=ledge_origin+Vector((ledge_gate_x+.52,across,height))
            assert path_clear(p,p+Vector((-1.08,0,0))), ("mountain gate clearance",across,height)
    return {"lookoutEyeUnityWorld":unity(eye),"directLookHits":tree_names[idx],
            "directBlockedFromScriptedLookout":len(targets),"directBlockedOverSampledRoutes":count,
            "validReflectedGateTargetsFromLookout":len(reachable),"gateSamplesFromLookout":len(targets),
            "clearLowWindowRays":45,"clearMountainGateRays":81,
            "reflectionBounceWorldUnity":[unity(p) for _,p in reachable],
            "reflectedGateWorldHeightRange":[round(min(t.z for t,_ in reachable),3),round(max(t.z for t,_ in reachable),3)]}


optics=verify_optics()
print("Optics:",{k:v for k,v in optics.items() if k!="reflectionBounceWorldUnity"},flush=True)
(OUT/"OpticsQA.json").write_text(json.dumps(optics,indent=2)+"\n")
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"PondToMountainGate.blend"),relative_remap=False)

QA=Path.home()/".codex/plugins/cache/blender-agent-skills/blender-agent-skills/1.4.0/skills/blender-asset-qa/scripts"
if "--qa" in sys.argv or "--export" in sys.argv:
    sys.path.insert(0,str(QA))
    import qa_check
    batches={"Pond":["PondBasin","PondWalls","PondGallery"],"GateLedge":["Ledge","MountainGate"],"FloatB":["FloatB"]}
    audits={}
    for label,keys in batches.items():
        names=[o.name for k in keys for o in groups[k][0].objects]
        audits[label]=qa_check.run(objects=names,profile="game",tol=.036)
        print(label,len(audits[label]["errors"]),"QA errors",flush=True)
    (OUT/"MeshQA.json").write_text(json.dumps(audits,indent=2)+"\n")

if "--export" in sys.argv:
    assert all(a["pass"] for a in audits.values())
    folder=OUT/"FBX"
    folder.mkdir(exist_ok=True)
    assets,roundtrip={},{}
    def signature(o):
        ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        m=ev.to_mesh()
        m.calc_loop_triangles()
        v=np.array([ev.matrix_world @ vert.co for vert in m.vertices])
        result=(len(m.loop_triangles),v.min(axis=0),v.max(axis=0),
                {s.material.name.split(".")[0] for s in ev.material_slots})
        ev.to_mesh_clear()
        return result
    for key,(col,origin,room) in groups.items():
        objects=list(col.objects)
        bpy.ops.object.select_all(action="DESELECT")
        for o in objects:
            o.location-=origin
            o.select_set(True)
        bpy.context.view_layer.update()
        expected={o.name:signature(o) for o in objects}
        path=folder/f"SM_PG_{key}.fbx"
        bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={"MESH"},
                                apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",
                                bake_space_transform=True,mesh_smooth_type="FACE",use_triangles=True,
                                use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,path_mode="STRIP")
        assert path.stat().st_size
        for o in objects:
            o.location+=origin
        previous=set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=str(path))
        bpy.context.view_layer.update()
        new=[o for o in bpy.data.objects if o not in previous and o.type=="MESH"]
        assert len(new)==len(expected),(key,len(new),len(expected))
        max_error=0
        tris=0
        for o in new:
            count,lo,hi,slots=signature(o)
            expected_count,a,b,expected_slots=expected[o.name.rsplit(".001",1)[0]]
            assert count==expected_count and slots==expected_slots, (o.name,count,expected_count,slots,expected_slots)
            max_error=max(max_error,float(np.abs(lo-a).max()),float(np.abs(hi-b).max()))
            tris+=count
        assert max_error < .0001,(key,max_error)
        for o in new:
            bpy.data.objects.remove(o,do_unlink=True)
        assets[key]={"file":str(path.relative_to(OUT)),"roomId":room,"anchorUnityWorld":unity(origin),
                     "unityRoomLocalPosition":unity(origin-pond_origin) if key=="FloatB" else [0,0,0],
                     "meshCount":len(expected),"triangles":tris,
                     "materialSlots":sorted({s.material.name for o in objects for s in o.material_slots})}
        roundtrip[key]={"meshCount":len(new),"triangles":tris,"maxLocalBoundsErrorM":max_error}
    handoff={"designedRooms":["Room_POND","Room_LEDGE"],"layoutReference":str(DAWN.relative_to(ROOT)),
             "testedPrototype":str(SAMPLE.relative_to(ROOT)),
             "staticRoomLocalFBX":True,"parts":assets,"materialRecipes":recipes,
             "reflectionWindow":{"room":"Room_POND","wall":"West","unityRoomLocalSill":[wx,sill,win_center],
                                 "clearWidthM":ww,"clearHeightM":wh},
             "waterA":{"unityRoomLocalCenter":[px,surface,py],"sizeXZ":[pw,pd],"gameplayWiredInUnity":True},
             "gate":{"socket":"Socket_LEDGE_01","unityRoomLocalSill":[ledge_gate_x,0,0],
                     "unityWorldSill":unity(ledge_origin+Vector((ledge_gate_x,0,0))),"clearWidthHeightM":[2.2,2.2]},
             "otherPondSockets":door_specs}
    (OUT/"UnityHandoff.json").write_text(json.dumps(handoff,indent=2)+"\n")
    (OUT/"FBXRoundtrip.json").write_text(json.dumps(roundtrip,indent=2)+"\n")

if "--render" in sys.argv:
    pic=OUT/"Previews"
    pic.mkdir(exist_ok=True)
    if "--quick" in sys.argv:
        SCENE.render.resolution_percentage=56
        SCENE.cycles.samples=12
    for kind in ("01_Courtyard","02_Direct","03_Calm","04_Ripples","05_Empty","06_Gate"):
        SCENE.camera=shots.get(kind,shots["03_Calm"])
        water.hide_render=kind in ("05_Empty","06_Gate")
        ripple.inputs["Strength"].default_value=.83 if kind=="04_Ripples" else 0
        gloss.inputs["Roughness"].default_value=.19 if kind=="04_Ripples" else .005
        isolate=kind=="06_Gate"
        for key,(col,_,_) in groups.items():
            col.hide_render=isolate and key not in ("Ledge","MountainGate")
        for ob in preview.objects:
            if ob.type=="MESH" and "Unlinked" in ob.name:
                ob.hide_render=isolate
        SCENE.render.filepath=str(pic/(kind+".png"))
        bpy.ops.render.render(write_still=True)
    for col,_,_ in groups.values():
        col.hide_render=False

if "--review" in sys.argv:
    sys.path.insert(0,str(QA))
    import review_shots
    for key,sets,mode in [("Pond",("PondWalls","PondBasin","PondGallery"),"random"),
                          ("Gate",("Ledge","MountainGate"),"random"),
                          ("Window",("PondWalls",),"wire")]:
        names=[o.name for k in sets for o in groups[k][0].objects if key!="Window" or "LowWindow" in o.name]
        review_shots.run(objects=names,out=str(OUT/f"QA_{key}.png"),mode=mode,
                         views=["front","three_quarter"],res=450)
