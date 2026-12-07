"""C6-E4: POND 独占外观。其他房间继续由原入口生成，保持缓存有效。"""
import hashlib
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE))
from compile_inn_room_options import room_options, enabled

LEVEL = "Level_C6_SnowInn"
ROOM = "Room_POND"

def check(level_path, room_id):
    level, opt = room_options(level_path, room_id)
    if level["levelId"] != LEVEL or room_id != ROOM or not opt.get("pondNightE4"):
        raise ValueError("C6-E4 只用于雪宿 POND")
    if not enabled(opt) or opt.get("ownedSurfaces") != "artPartsBasinWallsGallery":
        raise ValueError("POND 必须沿用露天房的表面独占设置")
    digest = hashlib.sha256(Path(__file__).read_bytes().replace(b"\r\n", b"\n")).hexdigest()
    if opt["pondNightE4"].get("digest") != digest:
        raise ValueError("POND 专用源码已变化，请更新其 digest")
    return opt["pondNightE4"]

def install(config):
    import compile_inn_room as base
    G, P = base.G, base.Pt
    # 只改本次 Python 进程中使用的色板，不写共享文件。
    G.P.HEX.update(pond_plaster="#EDE4D5", pond_lattice="#574231", pond_mute="#BBC0C1",
                   pond_lamp="#FFC88B", pond_indigo="#384361", pond_indigo_l="#4A5570", pond_cane="#896545")
    G.P.DETAIL.update(pond_plaster=1, pond_lattice=3, pond_cane=3)
    G.P.EMIT["pond_lamp"] = config["paperEmission"]
    original_pack = G.pack
    def pond_pack(objects, density):
        # 露天池厅的密集小窗格与细椽比旧版多；256² 的岛间距会将整套 UV 压成零面积。
        atlas, actual = original_pack(objects, density, min_res=1024)
        if not 5.0 < actual < 80.0:
            raise RuntimeError(f"POND 光图投影无效: {actual:.3g} texels/m")
        return atlas, actual
    G.pack = pond_pack

    def skip(*_):
        return None

    def pond_bake(R, B, rng, drawn):
        out = B["relief"]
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
            box(side,a,(top+bottom)*.5,.027,w+.194,h+.175,.044,"pond_plaster")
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

        for side, a, h, power in config["lanterns"]:
            loc, _, _, N = mount(side)
            # 背板以现有墙为支点。暖纸朝内并从两个侧面可见，便于平面镜反射。
            box(side,a,h,.021,1.06,.92,.032,"pond_plaster")
            box(side,a,h,.068,.47,.66,.098,"wood")
            box(side,a,h,.134,.365,.483,.107,"pond_lamp")
            for da in (-.184,.184):
                box(side,a+da,h,.179,.038,.506,.036,"wood_m")
            for dh in (-.25,.25):
                box(side,a,h+dh,.137,.431,.045,.205,"wood_m")
            box(side,a,h+.283,.128,.454,.053,.228,"wood")
            box(side,a,h-.291,.122,.392,.063,.185,"wood")
            box(side,a,h-.017,.190,.357,.023,.015,"wood_l")
            k=f"E4_Paper_{side}_{str(a).replace('-','M').replace('.','_')}"
            lights.append(("point",(k,loc(a,h-.08,.325).to_tuple(),power,"#FFFFFF",.16)))
            drawn.append(k)
        assert len(config["lanterns"]) in range(3,7)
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
