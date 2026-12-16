"""Box corridors. All dimensions are local metres, outside the lacquered working frame."""
import math

from geometry import xyz
from interiors import EDGE, GILT, WALNUT, holes_for, wall_offset
from sets.m2foh_architecture import chamfer_box as block, tube


def casing(mesh, u, half, facing=1):
    # The 150 mm runtime jamb belongs to the door. The wood stop starts 4 mm beyond it.
    # The west run has no counter separating the player from the jambs.
    # Keep the projecting plinth inside 70 mm from the wall.
    scale = .43 if facing<0 else 1
    # Stand proud of the curved skirting where it returns behind the left jamb.
    advance = .012 if facing<0 else 0
    def piece(y,z,depth,width,height,thick,mat,bevel=.004,grain=2,back=0):
        depth = depth*scale+advance
        thick *= scale
        if facing<0 and back:
            # Return the backs into the curved skirting without moving the front.
            depth -= back/2
            thick += back
        block(mesh,(facing*(1.5-depth),y,z),(thick,width,height),mat,bevel,grain_axis=grain)

    for side in (-1,1):
        y = u+side*(half+.251)
        piece(y,1.235,.034,.194,2.254,.114,WALNUT,.009,back=.039)
        piece(y,1.258,.093,.126,1.91,.028,EDGE)
        for s in (-1,1):
            piece(y+s*.071,1.262,.102,.016,1.956,.022,GILT,.003)
            piece(y+s*.036,1.29,.109,.018,1.77,.018,WALNUT)
        piece(y,.124,.061,.228,.268,.162,EDGE,.009,back=.031)
        piece(y,.271,.077,.236,.037,.144,GILT)
        piece(y,.316,.069,.211,.059,.135,WALNUT)
        piece(y,2.242,.069,.226,.056,.145,GILT)
        piece(y,2.31,.064,.218,.094,.137,EDGE)
        # A carved sunburst below the entablature.
        for i in range(-2,3):
            angle=i*.34
            tube(mesh,[(facing*(1.5-.119*scale-advance),y,2.012),(facing*(1.5-.119*scale-advance),y+.102*math.sin(angle),2.012+.154*math.cos(angle))],
                 .008,GILT,6)
        piece(y,2.008,.119,.056,.049,.025,GILT,.008)

    for z,w,h,inset,depth,mat in (
            (2.391,.729,.071,.060,.158,EDGE),(2.435,.762,.025,.073,.151,GILT),
            (2.501,.684,.119,.037,.134,WALNUT),(2.57,.76,.038,.071,.151,EDGE),
            (2.601,.804,.027,.076,.158,GILT),(2.638,.839,.051,.068,.167,WALNUT)):
        piece(u,z,inset,2*half+w,h,depth,mat,.006,1)
    for i in range(-6,7):
        piece(u+i*.205,2.50,.106,.078,.072,.031,EDGE,.006)
        piece(u+i*.205,2.50,.124,.039,.039,.014,GILT,.004)


def corridor_trim(mesh, room, config):
    for door in room["doors"]:
        if door["wall"] == "East" or door["label"] == "206":
            facing = 1 if door["wall"]=="East" else -1
            casing(mesh,door["offset"],door.get("width",2.2)/2,facing)
        elif door["label"] == "207":
            # This pocket returns into the fire wall. Stop the cap before the corner.
            for u in (3.265,5.935):
                block(mesh,(-1.482,u,1.251),(.073,.119,2.31),EDGE,.008,grain_axis=2)
                block(mesh,(-1.444,u,1.258),(.018,.024,2.274),GILT,.004)
            block(mesh,(-1.436,4.58,2.416),(.143,2.795,.128),WALNUT,.009,grain_axis=1)
            block(mesh,(-1.383,4.58,2.488),(.078,2.812,.031),GILT,.004,grain_axis=1)

    for lamp in config["sconces"]:
        side = 1 if lamp["wall"]=="East" else -1
        y,z = lamp["offset"],lamp["height"]
        wall = 1.5-wall_offset(y,6,config["corridorBend"],holes_for(room,lamp["wall"]))
        def at(d,u,h):
            return (side*(wall-d),y+u,z+h)
        block(mesh,at(.012,0,-.045),(.048,.318,.57),EDGE,.019,grain_axis=2)
        for s in (-1,1):
            block(mesh,at(.035,s*.128,-.046),(.018,.019,.507),GILT,.004)
            for h in (-.276,.187):
                tube(mesh,[at(.034,s*.103,h),at(.055,s*.103,h)],.017,GILT,8)
        tube(mesh,[at(.039,0,-.266),at(.089,0,-.252),at(.156,0,-.19),
                   at(.191,0,-.104),at(.193,0,-.065)],.015,GILT,10)


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    corridor_trim(mesh,room,config)
    # A shallow lower lip leaves the window free for discovery of 206 from the stalls.
    for y in (-4.915,-2.085):
        block(mesh,(1.46,y,1.392),(.131,.128,2.658),EDGE,.008,grain_axis=2)
        block(mesh,(1.389,y,1.383),(.023,.019,2.536),GILT,.004)
    for z,depth,height,mat in ((.039,.215,.099,WALNUT),(2.812,.173,.122,EDGE),
                               (2.899,.206,.052,GILT)):
        block(mesh,(1.438,-3.5,z),(depth,2.951,height),mat,.007,grain_axis=1)
    # Side facing the player. Keep the clip and its full top face free.
    x,y,_ = xyz(next(f for f in room["fixtures"] if f["id"]=="Lectern_LC1")["center"])
    for z,w,d,h,mat in ((.043,.597,.499,.098,EDGE),(.113,.572,.486,.046,GILT),
                        (.156,.575,.49,.049,WALNUT),(.882,.594,.493,.063,EDGE),
                        (.916,.589,.498,.015,GILT)):
        block(mesh,(x,y,z),(d,w,h),mat,.005,grain_axis=1)
    block(mesh,(x+.232,y,.512),(.028,.39,.553),"TicketDeskLeather",.009)
    for s in (-1,1):
        block(mesh,(x+.233,y+s*.222,.51),(.034,.058,.675),EDGE,.006,grain_axis=2)
        block(mesh,(x+.245,y+s*.187,.51),(.011,.013,.569),GILT,.002)
        block(mesh,(x+.244,y,.51+s*.28),(.012,.376,.014),GILT,.002)
    # Bound selvage and intermittent stitches. Keep clear of the centre of the runner.
    for s in (-1,1):
        for offset,w,mat in ((1.124,.028,"TicketDeskLeather"),(1.104,.009,GILT)):
            block(mesh,(s*offset,0,.002),(w,11.16,.009),mat,.002)
        for i in range(-10,11):
            block(mesh,(s*1.123,i*.525,.007),(.018,.097,.005),"RoomAgedBrass",.001)
