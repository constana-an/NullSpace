"""可选的雪宿房间编译器。原编译入口不变；配置记录本源码的哈希。"""
import hashlib
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent


def room_options(level_path, room_id):
    level = json.loads(Path(level_path).read_text(encoding="utf-8-sig"))
    dressing = HERE.parents[3] / "Assets/_Project/Data/Styles/SnowInnDressing.json"
    opts = json.loads(dressing.read_text(encoding="utf-8-sig"))["levels"].get(level["levelId"], {}).get(room_id, {})
    return level, opts


def enabled(opts):
    use = (opts.get("openSky", False) or not opts.get("axisWallPanels", True)
           or not opts.get("lampPanels", True) or opts.get("courtyardWindows", "shoji") != "shoji")
    if use:
        digest = hashlib.sha256(Path(__file__).read_bytes().replace(b"\r\n", b"\n")).hexdigest()
        if opts.get("compilerOptionsDigest") != digest:
            raise ValueError("compilerOptionsDigest 不匹配；请更新启用此功能的房间配置后重编")
    elif "compilerOptionsDigest" in opts:
        raise ValueError("未启用选项的房间不应声明 compilerOptionsDigest")
    return use


def run(level_path, room_id):
    sys.path.insert(0, str(HERE))
    import compile_inn_room as base
    level, opt = room_options(level_path, room_id)
    if not enabled(opt):
        raise ValueError("请用原版编译器编译未开启选项的房间")
    room = next(r for r in level["rooms"] if r["roomId"] == room_id)
    G, P, V = base.G, base.Pt, base.V

    if opt.get("openSky", False):
        if room.get("ceiling") is not False or not room.get("pools"):
            raise ValueError("openSky 要求原关卡是露天池间")
        if opt.get("ownedSurfaces") != "artPartsBasinWallsGallery":
            raise ValueError("没有明确指定现有池岸、墙和看台的独占所有权")
        def skip(*_):
            pass

        def pond_bake(R, B, rng, drawn):
            return [("area", ((0.0, -1.5, R.H + 1.7), (0.0, .7, .9),
                              230.0, min(R.W, R.D) * .8, "#F5F4FF"))]

        # 只输出新增陈设，不输出任何已由旧件绘制的表面、天花、梁格或吊灯。
        base.wall_inner = base.wall_outer = base.window_dress = base.bath_wainscot = base.slabs = skip
        base.fixtures = skip
        base.dressing = pond_bake

    if not opt.get("axisWallPanels", True) or not opt.get("lampPanels", True):
        if not (room.get("rotation") or {}).get("allowedAxes") or room.get("windows"):
            raise ValueError("此版轴墙选项仅应用于无真窗的轴室")
        def axis_dressing(R, B, rng, drawn):
            W, D, H = R.W, R.D, R.H
            lights = [
                ("area", ((-W*.25, -D*.3, H-.6), (W*.1, D*.2, 0.0), 90., 3., "#9C9AD8")),
                ("area", ((0., 0., H/2), (0., 0., 0.), 220., W*.5, "#FFF0DC")),
            ]
            for side in ("East", "West", "North", "South"):
                if R.flat(side):
                    continue
                o, U, up, N, length, shift, _, _ = base.wall_frame(R, side, True)
                base.axis_disc(B, o, U, up, N, length, H)
                if opt.get("axisWallPanels", True):
                    cuts = [(a+shift-.2, b+shift+.2) for a,b,v0,v1,_,_ in R.wall_holes(side) if v0 < 2.3]
                    gap = base.DISC_BACK + .2 if H/2 - base.DISC_BACK < 2.4 else .9
                    for a,b in base.runs(length, cuts + [(length/2-gap, length/2+gap)]):
                        if b-a > .8:
                            P.shoji(B["relief"], o+U*(a+.1)+up*.12+N*.04, U, up, b-a-.2, 2.1, N, proud=.03)
                for u in (1.3, length-1.3):
                    c = o + U*u + up*(H-1.1)
                    if opt.get("lampPanels", True):
                        G.box(B["relief"], c+N*.015, base._size(U,up,N,.5,.7,.03), "wood", skip=base._back(N))
                        G.box(B["relief"], c+N*.032, base._size(U,up,N,.4,.6,.006), "shoji_out", skip=base._back(N))
                    # 保留原版照度和位置，仅离线烘焙。
                    lights.append(("point", (f"Lantern{side}{u:.0f}", c+N*.3, 110., "#FFDDB0", .25)))
            return lights
        base.dressing = axis_dressing

    style = opt.get("courtyardWindows", "shoji")
    if style != "shoji":
        if style != "darkGlazing" or not room.get("footprints"):
            raise ValueError("darkGlazing 只可用于脚印庭院")
        original_yard_wall = base.yard_wall
        def dark_yard_wall(R, B, side):
            old = P.shoji
            def glaze(buf, origin, U, up, w, h, N, **_):
                c = origin + U*(w/2) + up*(h/2)
                def pane(du,dv,z,sw,sh,sd,key):
                    G.box(buf, c+U*du+up*dv+N*z, base._size(U,up,N,sw,sh,sd), key, skip=base._back(N))
                pane(0,0,.006,w-.10,h-.10,.014,"iron")
                for s in (-1,1):
                    pane(s*(w/2-.049),0,.021,.098,h,.044,"wood")
                    pane(0,s*(h/2-.049),.022,w-.196,.098,.046,"wood")
                pane(0,-h/2-.036,.040,w+.095,.075,.082,"wood_m")
                pane(0,h*.27,.014,w-.20,.024,.002,"navy")
            try:
                P.shoji = glaze
                original_yard_wall(R, B, side)
                return []  # 不加纸窗背光；院内其他灯和雪保留。
            finally:
                P.shoji = old
        base.yard_wall = dark_yard_wall
    base.main()


if __name__ == "__main__":
    if len(sys.argv) == 4 and sys.argv[1] == "--select":
        _, options = room_options(sys.argv[2], sys.argv[3])
        print("compile_inn_room_options.py" if enabled(options) else "compile_inn_room.py")
    else:
        start = sys.argv.index("--") + 1
        run(*sys.argv[start:start+2])
