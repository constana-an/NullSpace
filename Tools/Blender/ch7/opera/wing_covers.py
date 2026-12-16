"""Two moving covers and their cases. Origins are the closed platform pivots, in metres.
Run from the project root with Blender -b --factory-startup -P Tools/Blender/ch7/opera/wing_covers.py.
"""
import math
from pathlib import Path
import sys

import bpy

sys.path.insert(0,str(Path(__file__).resolve().parent))
from geometry import Mesh
from ohash import ROOT
from sets.m2foh_architecture import chamfer_box, tube

BRASS, IRON, OAK = "HandledBrass", "Iron", "OiledOak"
MODEL = ROOT / "Assets/_Project/Art/Chapter7/OperaKit/m3mach/WingCovers.fbx"


def board(m,x,h,d,w,height,depth,mat,bevel=.005):
    chamfer_box(m,(x,-d,h),(w,depth,height),mat,min(bevel,min(w,height,depth)*.26),
                uv_scale=.74,grain_axis=0 if w>height else 2)


def stud(m,x,h,d,r=.012):
    tube(m,[(x,-d+.004,h),(x,-d-.004,h)],r,BRASS,8)


def pull(m,h,d):
    for sign in (-1,1):
        board(m,sign*.128,h,d,.048,.075,.015,IRON)
        stud(m,sign*.128,h+.023,d+.009,.007)
    tube(m,[(-.128,-d,h),(-.128,-d-.033,h),(-.108,-d-.049,h),
            (.108,-d-.049,h),(.128,-d-.033,h),(.128,-d,h)],.012,BRASS,12)


def guides(m,x,lo,hi):
    for sign in (-1,1):
        for u,d,w,depth,mat in ((x+.024,-.012,.043,.114,IRON),(x+.003,.059,.073,.016,IRON),
                                (x-.021,.068,.009,.008,BRASS)):
            board(m,sign*u,(lo+hi)/2,d,w,hi-lo,depth,mat)
        for z in (lo+.018,hi-.018):
            board(m,sign*(x+.004),z,.068,.085,.043,.019,BRASS)
            stud(m,sign*x,z,.078)


def winch():
    case,leaf = Mesh(),Mesh()
    # WinchBase, WinchLeft, WinchRight and WinchTop, relative to WinchCover (height 1.235).
    board(case,0,-.74,-.365,1.18,.87,.55,OAK,.012)
    board(case,0,-1.177,-.365,1.20,.109,.59,IRON)
    board(case,0,-.329,-.365,1.20,.088,.59,OAK)
    board(case,0,-.387,-.081,1.15,.018,.022,BRASS)
    board(case,0,.345,-.365,1.2,.12,.59,OAK)
    for s in (-1,1):
        board(case,s*.54,0,-.365,.12,.579,.59,OAK)
        board(case,s*.594,.262,-.071,.084,.078,.062,IRON)
        board(case,s*.54,-.754,-.092,.094,.745,.045,IRON)
        for h in (-.45,-1.057):
            stud(case,s*.54,h,-.068,.016)
        board(case,s*.24,-.757,-.091,.45,.68,.035,IRON)
        board(case,s*.24,-.757,-.069,.415,.643,.027,OAK)
        for i in (-1,0,1):
            board(case,s*.24+i*.113,-.757,-.054,.094,.562,.014,OAK)
    guides(case,.6,-.284,.992)
    # Recessed boards with rolling iron stiles and a turned brass drum.
    board(leaf,0,0,-.019,1.196,.565,.069,IRON)
    for i in range(-4,5):
        board(leaf,i*.112,.014,.016,.109,.428,.035,OAK)
    for sign in (-1,1):
        board(leaf,sign*.533,0,.029,.064,.537,.031,IRON)
        board(leaf,sign*.483,0,.037,.019,.468,.017,BRASS)
        board(leaf,0,sign*.249,.028,1.154,.066,.046,IRON)
        board(leaf,0,sign*.268,.048,1.137,.016,.014,BRASS)
        for z in (-.19,.19):
            stud(leaf,sign*.533,z,.046,.014)
    for r,d in ((.152,.035),(.119,.036)):
        points=[(r*math.cos(i*math.tau/32),-d,.031+r*math.sin(i*math.tau/32)) for i in range(33)]
        tube(leaf,points,.009,BRASS,6)
    for i in range(4):
        u,v=.114*math.cos(i*math.pi/4),.114*math.sin(i*math.pi/4)
        tube(leaf,[(-u,-.036,.031-v),(u,-.036,.031+v)],.008,IRON,6)
    stud(leaf,0,.031,.044,.036)
    pull(leaf,-.175,.036)
    return case,leaf


def roll():
    case,leaf = Mesh(),Mesh()
    guides(case,.875,-.202,.805)
    board(case,0,.819,-.025,1.87,.084,.152,OAK)
    board(case,0,.828,.056,1.848,.018,.023,BRASS)
    board(leaf,0,0,-.026,1.746,.396,.046,IRON)
    for i in range(6):
        board(leaf,0,-.113+i*.054,.012,1.738,.051,.049,OAK,.007)
    for s in (-1,1):
        board(leaf,0,s*.17,.017,1.741,.055,.062,IRON)
        board(leaf,0,s*.18,.048,1.712,.012,.011,BRASS)
        for x in (.285,.797):
            board(leaf,s*x,0,.039,.026,.367,.016,BRASS)
            for h in (-.116,.116):
                stud(leaf,s*x,h,.048,.009)
    pull(leaf,-.105,.039)
    return case,leaf


def export():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats={m:bpy.data.materials.new(m) for m in (BRASS,IRON,OAK)}
    count=0
    for key,parts in (("WinchCover",winch()),("PromptRoll",roll())):
        for role,buffer in zip(("Case","Leaf"),parts):
            obj=buffer.build(key+role,mats.__getitem__)
            assert [m.name for m in obj.data.materials]==list(mats)
            count+=len(obj.data.polygons)
            print(obj.name,len(obj.data.polygons))
    assert count<=12000, count
    bpy.ops.export_scene.fbx(filepath=str(MODEL),object_types={"MESH"},axis_forward="-Z",axis_up="Y",
                             apply_scale_options="FBX_SCALE_UNITS",bake_space_transform=True,
                             mesh_smooth_type="FACE",use_tspace=True,add_leaf_bones=False)


if __name__ == "__main__":
    export()
