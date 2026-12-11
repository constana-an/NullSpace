"""引座梯的石踏面、连续扶手和交班长凳。"""

from mathutils import Vector

from geometry import xyz
from sets.m2foh_architecture import (
    CEILING, DARK_STONE, EDGE, GILT, STONE, WALNUT,
    folios, handrail, rug, staircase, trim_band, tube, wall_box,
)


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    steps = staircase(shell,room["fixtures"][:-1],-1)
    p,s = xyz(room["fixtures"][-1]["center"]),xyz(room["fixtures"][-1]["size"])
    shell.box(p,s,STONE,bevel=.008,uv_scale=1.17)
    rug(shell,(p.x,p.y,4.699),1.69,2.39,turns=True)
    rug(shell,(.42,4.74,0),1.45,3.76,turns=True,repeats=2)
    rail_steps = [(p+Vector((0,-.016,0)),s) for p,s in steps]
    handrail(shell,rail_steps,.069,-1,-3.17)
    handrail(shell,steps,-2.256,-1,-4.33,wall_mounted=True)
    for step,size in steps:
        height = step.z+size.z/2
        shell.box((.046,step.y,height-.049),(.114,size.y-.006,.088),DARK_STONE,bevel=.008)
    for wall in ("North","South","West","East"):
        for z,h,dp,mat in ((.133,.22,.079,EDGE),(.79,.091,.113,WALNUT),
                           (7.45,.145,.282,CEILING),(7.33,.047,.188,GILT)):
            trim_band(shell,room,wall,z,h,dp,mat,.038)
    for y in (-5.18,-3.19,-1.19,.81,2.81,4.81):
        # 高位木肋拉出上楼纵深。
        shell.box((0,y,7.427),(4.813,.173,.34),CEILING,bevel=.02)
        shell.box((0,y,7.251),(4.51,.095,.05),EDGE,bevel=.009)
    for y,z in ((2.47,.66),(.91,1.65),(-.65,2.66),(-2.21,3.66),(-4.06,4.73)):
        wall_box(shell,room,"West",y,z+.259,.017,.95,.069,.51,WALNUT)
        wall_box(shell,room,"West",y,z+.259,.057,.79,.04,.36,EDGE)
    # 交班长凳、节目册和带背带的无灯工具包，设在引座梯脚旁。
    x,y = 1.75,1.86
    shell.box((x,y,.459),(.59,1.01,.087),WALNUT,bevel=.015,grain_axis=1)
    for u in (x-.22,x+.22):
        for v in (y-.407,y+.407):
            shell.box((u,v,.215),(.07,.07,.432),WALNUT,bevel=.01)
    folios(shell,x+.03,y+.266,.502,-16,stack=3)
    shell.box((x-.06,y-.202,.628),(.32,.296,.258),"TicketDeskLeather",bevel=.042)
    shell.box((x-.074,y-.26,.725),(.29,.235,.071),"CloakBrown",bevel=.021)
    tube(shell,[(x-.14,y-.24,.734),(x-.125,y-.24,.794),(x+.015,y-.24,.794),
                (x+.05,y-.24,.733)],.016,WALNUT,8)
