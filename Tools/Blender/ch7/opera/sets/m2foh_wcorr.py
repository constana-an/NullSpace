"""西廊的迎客端、衣帽间转角和暂收的门厅器具。"""
from interiors import lathe
from sets.m2foh_architecture import CEILING, EDGE, GILT, WALNUT, folios, pedestal_table, rug, trim_band, tube


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    rug(shell,(0,0,0),1.46,9.32,turns=True,repeats=5)
    for x in (-4.26,-3.06,-1.73,-.4,.93,2.26,3.65,4.59):
        shell.box((x,0,3.713),(.101,3.505,.228),CEILING,bevel=.021)
        shell.box((x,0,3.598),(.055,3.22,.032),GILT,bevel=.007)
    for wall in ("North","South"):
        trim_band(shell,room,wall,3.514,.042,.081,EDGE,.033)
    # 衣帽员翻过一摞节目单，托盘旁放折好的伞套。
    x,y = .57,1.475
    pedestal_table(shell,x,y,.653,.247)
    folios(shell,x-.052,y,.653,14,stack=4)
    shell.box((x+.124,y-.029,.679),(.081,.196,.047),"M1bShawl",bevel=.021)
    for v in (y-.092,y+.025):
        shell.box((x+.126,v,.701),(.081,.019,.022),"TicketDeskLeather",bevel=.006)
    # 靠西端的回收篮和铜提手与地毯的暗端相接。
    x,y = -3.73,-1.34
    lathe(shell,(x,y,0),[(-.006,.146),(.041,.163),(.081,.169),(.335,.207),(.371,.215)],
          WALNUT,sides=20)
    lathe(shell,(x,y,.351),[(0,.22),(.022,.226),(.045,.215)],GILT,sides=20)
    for sign in (-1,1):
        tube(shell,[(x+sign*.197,y-.08,.322),(x+sign*.234,y-.066,.402),
                    (x+sign*.234,y+.066,.402),(x+sign*.197,y+.08,.322)],.013,GILT,8)
