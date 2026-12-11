"""吊杆楼梯底部。关卡地面为平面，楼梯只露出头顶以下的结构。"""
from sets.m3mach_architecture import BRASS, CLOTH, IRON, OAK, ROOF, STEEL, beam, rod, tube


def stair_soffit(mesh):
    start, run, rise = -2.94, 4.51, 1.09
    z_base = 2.43
    # Sloped plate girders support the visible underside of the treads.
    for x in (-2.639,-1.584):
        beam(mesh,(x,start-.04,z_base),(x,start+run+.08,z_base+rise),.117,.237)
        for side in (-1,1):
            beam(mesh,(x,start-.04,z_base+side*.114),
                 (x,start+run+.08,z_base+rise+side*.114),.185,.051,STEEL)
        for step in range(13):
            y = start+(step+.33)*run/13
            z = z_base+rise*(step+.33)/13
            for dz in (-.056,.051):
                rod(mesh,(x+.041,y,z+dz),(x+.083,y,z+dz),.018,STEEL,8)
    step_run = run/13
    for step in range(13):
        y = start+(step+.45)*step_run
        z = z_base+(step+.45)*rise/13+.083
        mesh.box((-2.113,y,z),(1.052,step_run-.024,.097),ROOF,bevel=.008)
        mesh.box((-2.113,y+step_run*.36,z-.053),(1.043,.031,.035),STEEL,bevel=.005)
    mesh.box((-2.123,2.247,3.69),(1.208,1.54,.228),IRON,bevel=.011)
    mesh.box((-2.115,2.695,3.55),(1.16,.134,.061),STEEL,bevel=.007)
    for y in (-1.81,.16,2.13):
        roof = z_base+rise*(y-start)/run
        beam(mesh,(-2.755,y,roof-.505),(-1.565,y,min(roof-.032,3.61)),.094,.107)
    tube(mesh,[(-1.53,-2.98,2.45),(-1.53,-2.48,2.58),(-1.53,1.82,3.62),
               (-1.56,2.41,3.68),(-1.56,3.032,3.68)],.027,IRON,12)


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    stair_soffit(mesh)
    # The stairs were being serviced. A spare nosing and the folded wipe still sit on the shelf.
    mesh.box((-2.459,-.278,.765),(.573,1.21,.075),OAK,bevel=.014,grain_axis=1)
    for y in (-.804,.237):
        beam(mesh,(-2.748,y,.395),(-2.219,y,.721),.062,.055)
    for y in (-.625,-.415):
        mesh.box((-2.552,y,.829),(.246,.143,.065),IRON,bevel=.013)
        mesh.box((-2.542,y,.865),(.221,.126,.028),STEEL,bevel=.007)
    mesh.box((-2.406,-.11,.825),(.32,.23,.065),CLOTH,bevel=.022)
    mesh.box((-2.391,-.093,.863),(.206,.143,.027),CLOTH,bevel=.006)
    rod(mesh,(-2.515,-.142,.88),(-2.246,.075,.867),.016,OAK,9,.013)
    rod(mesh,(-2.515,-.142,.88),(-2.568,-.185,.884),.026,BRASS,12)
