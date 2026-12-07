"""C6-E5b: POND 独占外观。其他房间继续由原入口生成，保持缓存有效。"""
import hashlib
import math
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE))
from compile_inn_room_options import room_options, enabled

LEVEL = "Level_C6_SnowInn"
ROOM = "Room_POND"
SURFACE = HERE.parents[3] / "Assets/_Project/Art/Models/Parts/SnowInnPondE3"
COVER = ("Walls", "Basin", "Gallery")

def receiver_inputs():
    return {part: hashlib.sha256((SURFACE / f"SM_E3_Pond{part}.fbx").read_bytes()).hexdigest() for part in COVER}


def check(level_path, room_id):
    level, opt = room_options(level_path, room_id)
    if level["levelId"] != LEVEL or room_id != ROOM or not opt.get("pondNightE4"):
        raise ValueError("C6-E4 只用于雪宿 POND")
    if not enabled(opt) or opt.get("ownedSurfaces") != "artPartsBasinWallsGallery":
        raise ValueError("POND 必须沿用露天房的表面独占设置")
    digest = hashlib.sha256(Path(__file__).read_bytes().replace(b"\r\n", b"\n")).hexdigest()
    if opt["pondNightE4"].get("digest") != digest:
        raise ValueError("POND 专用源码已变化，请更新其 digest")
    if opt["pondNightE4"].get("receiverInputs") != receiver_inputs():
        raise ValueError("POND E5 受光面源模型指纹失配")
    return opt["pondNightE4"]

def install(config):
    import compile_inn_room as base
    G, P = base.G, base.Pt
    # 只改本次 Python 进程中使用的色板，不写共享文件。
    G.P.HEX.update(pond_plaster="#EDE4D5", pond_lattice="#574231", pond_mute="#BBC0C1",
                   pond_lamp="#FFC88B", pond_indigo="#384361", pond_indigo_l="#4A5570", pond_cane="#896545")
    G.P.DETAIL.update(pond_plaster=1, pond_lattice=3, pond_cane=3)
    G.P.HEX.update(e5_lime="#E0DFDC", e5_cedar="#705A47", e5_rail="#574A43",
                   e5_canopy="#786146", e5b_frieze="#594A43", e5_deck="#837064", e5_deck_wet="#7A685F", e5_deck_dark="#6D605B",
                   e5_rim="#7E8588", e5_rim_mid="#898983", e5_rim_dark="#747F83",
                   e5_paper_border="#EFC48C", e5_paper_core="#FFF0D3", e5_paper_mid="#FCE4BC")
    G.P.DETAIL.update(e5_lime=1, e5_cedar=3, e5_rail=3, e5_canopy=3, e5b_frieze=3,
                      e5_deck=3, e5_deck_wet=3, e5_deck_dark=3, e5_rim=2, e5_rim_mid=2, e5_rim_dark=2)
    for k, power in (("e5_paper_border", .58), ("e5_paper_mid", .84), ("e5_paper_core", 1.)):
        G.P.EMIT[k] = config["paperEmission"] * power

    def install_receivers(out, drawn):
        import bpy
        from mathutils import Vector
        v = Vector
        inward = {"North":v((0,-1,0)), "South":v((0,1,0)), "West":v((1,0,0)), "East":v((-1,0,0))}
        tri_count = 0
        for part in COVER:
            prior = set(bpy.data.objects)
            bpy.ops.import_scene.fbx(filepath=str(SURFACE / f"SM_E3_Pond{part}.fbx"))
            added = set(bpy.data.objects)-prior
            pieces = []
            for o in sorted(added,key=lambda ob:ob.name):
                if o.type!="MESH": continue
                name=o.name
                side=next((f for f in inward if "_"+f in name),None)
                plaster = part=="Walls" and name.endswith("_WallCore")
                trim = part=="Walls" and ("_TimberBays" in name or name=="POND_WestTimberGirts" or "_WainscotAndGirt" in name)
                deck = part=="Basin" and name.startswith("POND_Deck_") and name.endswith("_Hinoki")
                coping = part=="Basin" and name.startswith("E3b_DressedStone_")
                canopy = part=="Gallery" and name in ("POND_EaveRafters","POND_GalleryEave")
                if not (plaster or trim or deck or coping or canopy): continue
                o.data.calc_loop_triangles()
                for t in o.data.loop_triangles:
                    pts=[o.matrix_world@o.data.vertices[i].co for i in t.vertices]
                    n=(pts[1]-pts[0]).cross(pts[2]-pts[0])
                    if n.length<.00013: continue
                    n.normalize()
                    mat=o.data.materials[t.material_index].name.removeprefix("M_PG_").split(".",1)[0]
                    axis=max(abs(q) for q in n)
                    if not canopy and axis<.998: continue
                    if plaster:
                        if mat != "Plaster" or n.dot(inward[side])<.998: continue
                        # Use the continuous interior wall with the original door/window cuts, not
                        # just the planar centres of individually bevelled decorative panels.
                        key="e5b_frieze" if min(p.z for p in pts)>4.899 else "e5_lime"
                    elif trim:
                        if n.dot(inward[side])<.998 and abs(n.z)>.001: continue
                        # outward back faces are buried, not additional visible wall area
                        if n.dot(inward[side])<-.1: continue
                        key="e5_cedar" if mat=="CedarHoney" else "e5_rail"
                    elif deck:
                        if n.z<.998: continue
                        key={"CedarDark":"e5_deck_dark","DeckWet":"e5_deck_wet"}.get(mat,"e5_deck")
                    elif coping:
                        if n.z<.998: continue
                        key={"R2StoneA":"e5_rim_dark","R2StoneB":"e5_rim_mid","R2StoneC":"e5_rim"}.get(mat,"e5_rim")
                    else:
                        if n.z>-.65 or mat not in ("CedarHoney","CedarDark"): continue
                        key="e5_canopy"
                    # Upper visual surfaces mirror the E3 aperture, joints, panels and existing path exactly.
                    # A few mm bias forwards keeps original artwork and every collision untouched.
                    pieces.append((pts,n,key,.008 if plaster else .003 if key.startswith("e5_deck") else .005))
            bpy.ops.object.select_all(action="DESELECT")
            for o in added: bpy.data.objects.remove(o,do_unlink=True)
            for pts,n,key,bias in pieces:
                # WallCore is 3.5 mm behind the E3 panel face; a shared receiver 8 mm
                # forward covers both the plane and the recessed bevel/channel. Others unchanged.
                out.poly([p+n*bias for p in pts],key,n)
            tri_count+=len(pieces)
            if not pieces: raise RuntimeError(f"E5 {part} 未找到受光面")
        drawn.append(f"E5_ExistingSurfaces_LightReceivers_{tri_count}")

    original_pack = G.pack
    def pond_pack(objects, density):
        # A new packing run starts from the same metre-space UVs, not a rescaled atlas.
        import numpy as np
        coords=[]
        for o in objects:
            layer=o.data.uv_layers["Light"]
            data=np.empty(2*len(layer.data),dtype=np.float32)
            layer.data.foreach_get("uv",data)
            coords.append(data)
        atlas,actual=original_pack(objects,density,min_res=2048,max_res=2048)
        if actual<63.0:
            for o,data in zip(objects,coords):
                o.data.uv_layers["Light"].data.foreach_set("uv",data)
            atlas,actual=original_pack(objects,density,min_res=4096,max_res=4096)
        if not actual>=63.0:
            raise RuntimeError(f"POND 光图密度太低: {actual:.3g} texels/m")
        return atlas, actual
    G.pack = pond_pack

    def skip(*_):
        return None

    def pond_bake(R, B, rng, drawn):
        out = B["relief"]
        install_receivers(B["shell"], drawn)
        lights = [("area", ((0., -1.5, R.H + 1.7), (0., .7, .9), 230., min(R.W, R.D) * .8, "#F5F4FF"))]

        def mount(side):
            o, U, Z, N, _, shift, _, _ = base.wall_frame(R, side, True)
            def loc(along, height, inset):
                return o + U * (shift + along) + Z * height + N * inset
            return loc, U, Z, N

        def box(side, a, v, inset, width, height, depth, mat):
            loc, U, Z, N = mount(side)
            G.box(out, loc(a, v, inset), base._size(U,Z,N,width,height,depth), mat, skip=base._back(N))

        def partition(side, a, bottom, top):
            box(side,a,(top+bottom)*.5,.069,.155,top-bottom,.122,"wood_m")
            for z in (bottom+.08,top-.08):
                box(side,a,z,.144,.180,.079,.035,"wood")

        def transom(side, a, w, bottom, top, key):
            h=top-bottom
            loc,U,Z,N=mount(side)
            # 有实木框和实体灰底的高窗，放在原实体墙前，既不透视也不造假开口。
            box(side,a,(top+bottom)*.5,.012,w+.194,h+.175,.150,"pond_plaster")
            P.shoji(out,loc(a-w*.5,bottom,.082),U,Z,w,h,N,paper=key,
                    cell_u=.288,cell_v=.326,bar=.035,frame=.083,proud=.014)
            box(side,a,top+.062,.079,w+.20,.089,.12,"wood_m")
            box(side,a,bottom-.072,.104,w+.24,.084,.16,"wood_l")
            for du in (-w*.24,0.,w*.24):
                box(side,a+du,bottom-.133,.073,.061,.055,.081,"wood_m")

        def rafters(side, start, end, z):
            import math
            for i in range(round((end-start)/.63)+1):
                l=start+i*.63
                box(side,l,z,.122,.12,.136,.229,"wood_m")
                box(side,l,z-.005,.239,.100,.112,.047,"wood_l")

        def blind(side, a, bottom, top):
            w=1.30
            h=top-bottom
            box(side,a,(top+bottom)*.5,.028,w+.13,h+.17,.050,"wood_m")
            for i in range(30):
                v=bottom+(i+.5)*h/30
                box(side,a,v,.058,w,.022,.029,"pond_cane" if i % 4 else "wood_l")
            for du in (-.42, .42):
                box(side,a+du,(top+bottom)*.5,.076,.017,h,.019,"navy")
            box(side,a,top+.031,.094,w+.126,.066,.112,"wood_l")
            box(side,a,bottom-.011,.092,w+.060,.052,.077,"wood_m")

        def banner(side, a, z):
            loc,U,Z,N=mount(side)
            box(side,a,z+.329,.133,1.17,.070,.058,"wood_m")
            for da in (-.54,.54):
                box(side,a+da,z+.328,.071,.065,.060,.135,"wood")
            # 竹杆下两幅靛蓝布，底边轻微起伏；没有文字、红框或交互图形。
            for left in (-.546,.023):
                for i in range(12):
                    width=.52/12
                    u=left+i*width
                    nd=lambda j:.106+.021*((j%4-1.5)**2/2.25)
                    low=lambda j:z-.266+.014*((j%5)/4)
                    pts=[loc(a+u,low(i),nd(i)),loc(a+u+width,low(i+1),nd(i+1)),
                         loc(a+u+width,z+.300,nd(i+1)),loc(a+u,z+.300,nd(i))]
                    out.poly(pts,"pond_indigo" if i%4<3 else "pond_indigo_l",N)

        for a in (-7.32,-4.49,-2.20,.05,3.12,7.41):
            if a<.30 or a>7.35:partition("North",a,3.30 if a>7 else 2.15,5.37)
            else:partition("North",a,3.40,5.36)
        for a in (-6.03,-3.12,-.90,.73,4.16,6.24):
            partition("East",a,2.13 if a<-.9 else 3.29,5.38)
        rafters("North",-7.65,7.68,5.64)
        rafters("East",-6.54,6.54,5.64)
        transom("North",-5.92,2.46,3.49,4.31,"pond_mute")
        transom("North",-1.15,1.64,3.56,4.32,"pond_mute")
        transom("East",-4.52,2.55,3.49,4.34,"pond_mute")
        blind("East",5.18,4.56,5.30)
        banner("North",-3.36,3.93)
        banner("East",-.01,3.94)
        drawn.extend(["E4_North_Kumiko", "E4_East_Kumiko", "E4_East_BambooBlind", "E4_IndigoNoren", "E4_Rafters"])

        def paper(side, a, h, scale=1., depth=.16):
            # Nine recessed paper panels with tonal falloff, behind real dark timber ribs.
            # Rear is open so the forward standoff has unobstructed bounce onto lime plaster.
            s=scale
            box(side,a,h,.081*s,.48*s,.65*s,.128*s,"wood")
            for i in range(3):
                for j in range(3):
                    k="e5_paper_core" if i==j==1 else "e5_paper_mid" if 1 in (i,j) else "e5_paper_border"
                    box(side,a+(i-1)*.115*s,h+(j-1)*.152*s,depth*s,.111*s,.148*s,.034*s,k)
            for d in (-.183,-.0575,.0575,.183):
                box(side,a+d*s,h,(depth+.025)*s,.015*s,.495*s,.030*s,"wood_m")
            for d in (-.258,-.076,.076,.258):
                box(side,a,h+d*s,(depth+.018)*s,.416*s,.017*s,.037*s,"wood_l")
            for d in (-.31,.31):
                box(side,a,h+d*s,(depth-.005)*s,.461*s,.064*s,.174*s,"wood")
            for d in (-.214,.214):
                box(side,a+d*s,h,(depth-.017)*s,.039*s,.572*s,.131*s,"wood_m")
        for side, a, h, power in config["lanterns"]:
            loc, U, Z, N = mount(side)
            paper(side,a,h,1.07)
            # Place the light source far enough in front to illuminate original broad walls,
            # not just the backplate. One soft core and a tall wall-facing fill.
            lights.append(("point",(f"E5_Wash_{side}_{a}",loc(a,h+.05,.76).to_tuple(),power,"#FFFFFF",.32)))
            lights.append(("area",(loc(a,h-.12,.82),loc(a,h,.004),power*.42,1.26,"#FFD09A")))
            drawn.append(f"E5_Wash_{side}_{a}")
        for side, a, h, power in config["eaves"]:
            loc, U, Z, N = mount(side)
            paper(side,a,h,.69,depth=1.02)
            # The slender wall bracket supports the raised lantern, clear of the circulation space.
            box(side,a,h+.187,.366,.039,.052,.666,"wood_m")
            box(side,a,h+.218,.694,.025,.120,.029,"wood")
            # A long, grazing pool in the soffit visually joins the lamps,
            # while the narrower source spills down across the wall and sill.
            lights.append(("point",(f"E5_Eave_{side}_{a}",loc(a,h-.065,.85).to_tuple(),power,"#FFFFFF",.30)))
            lights.append(("area",(loc(a,h+.15,.82),loc(a,h+.88,.27),power*.22,1.6,"#FFCD93")))
            drawn.append(f"E5_Eave_{side}_{a}")
        for side, along, h, energy in config["canopyWash"]:
            loc, U, Z, N=mount(side)
            lights.append(("area",(loc(along,h-.59,1.37),loc(along,h+.25,.08),energy,3.25,"#FFE2BA")))
        assert len(config["lanterns"])+len(config["eaves"]) in range(6,10)
        return lights

    base.wall_inner = base.wall_outer = base.window_dress = base.bath_wainscot = base.slabs = skip
    base.fixtures = skip
    base.dressing = pond_bake
    base.main()

if __name__ == "__main__":
    if len(sys.argv)==4 and sys.argv[1]=="--select":
        level, room = sys.argv[2], sys.argv[3]
        check(level,room)
        print("compile_pond_e4.py")
    else:
        i=sys.argv.index("--")+1
        install(check(*sys.argv[i:i+2]))
