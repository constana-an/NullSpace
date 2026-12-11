"""把 Blender 提取的截线与关卡内墙叠画成一张平面图、两张剖面图。"""
import argparse
from pathlib import Path

import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.collections import LineCollection, PolyCollection
from matplotlib.patches import Rectangle

from ohash import read

DARK = "#111a25"
LABEL = "#e4eaf2"
GRID = "#344457"
REFERENCE = "#8393a8"
PALETTE = ("#649bff","#5bd3b1","#ffd176","#ed91dc","#76e2fa","#ff9f6f")


def size(room, axis):
    return room["size"][axis]


def left(room, axis):
    return room["position"][axis] - (size(room,axis)/2 if axis!="y" else 0)


def color(room):
    y = room["position"]["y"]
    return PALETTE[0 if y<0 else 1 if y==0 else 2 if y<3 else 3 if y<6 else 4]


def box(ax, room, x, y, width, height, label, fontsize=8):
    col = color(room)
    ax.add_patch(Rectangle((x,y),width,height,facecolor=col,edgecolor="none",alpha=.095))
    ax.add_patch(Rectangle((x,y),width,height,fill=False,edgecolor=col,lw=1.25))
    if label:
        label_x, label_y = {"STAGE":(.5,.76),"UNDER":(.5,.36),"FLY":(.5,.83),
                            "LOGE13":(.5,.82),"WINGL":(.36,.32),"WINGR":(.66,.32),
                            "MEZZ":(.18,.50)}.get(label,(.5,.5))
        ax.text(x+width*label_x,y+height*label_y,label,color=col,ha="center",va="center",
                fontsize=fontsize,backgroundcolor=DARK,clip_on=True)


def axes(ax):
    ax.set_facecolor(DARK)
    ax.set_aspect("equal")
    ax.grid(color=GRID,lw=.52)
    ax.set_axisbelow(True)
    ax.tick_params(colors=LABEL,labelsize=8)
    for spine in ax.spines.values():
        spine.set_color(GRID)


def foot(fig,text):
    fig.text(.075,.033,text,color=LABEL,fontsize=9)


def plot_plan(rooms,data,out):
    fig,(ax,house)=plt.subplots(1,2,figsize=(16,13),width_ratios=(2,1.21),facecolor=DARK)
    fig.subplots_adjust(left=.065,right=.965,top=.905,bottom=.087,wspace=.12)
    for graph in (ax,house):
        axes(graph)
        graph.add_collection(PolyCollection(data["plan"],facecolor=REFERENCE,
                                             edgecolor=REFERENCE,alpha=.23,lw=.14))
        for room in rooms:
            key=room["roomId"].removeprefix("Room_")
            if graph is ax and key.startswith("LOGE") and key!="LOGE13":
                label=""
            else:
                label=key[4:] if key.startswith("LOGE") and key!="LOGE13" else key
            box(graph,room,left(room,"x"),left(room,"z"),size(room,"x"),size(room,"z"),label,
                fontsize=7 if graph is house else 8)
        graph.axvline(.22,color="#6daaf8",ls="--",lw=.7,alpha=.75)
        graph.axhline(24.225,color="#b8a2eb",ls="--",lw=.7,alpha=.75)
        graph.set_xlabel("X (m)  +X 东",color=LABEL)
    ax.set_ylabel("Z (m)  +Z 北 / 舞台方向",color=LABEL)
    ax.set_xlim(-48,28)
    ax.set_ylim(-21,76)
    house.set_xlim(-22,14)
    house.set_ylim(12,44)
    house.set_title("观众厅局部 · 01–12 为包厢",color=LABEL,pad=14)
    fig.suptitle("歌剧院 | 35 间房的内墙与参考地图",color=LABEL,fontsize=20,ha="left",x=.065,y=.97)
    foot(fig,"灰色 · 冻结参考碰撞网格的平面投影    彩线 · 关卡内墙    虚线 · 剖面位置    各楼层叠画")
    fig.savefig(out,dpi=175,facecolor=DARK)
    plt.close(fig)


def plot_section(rooms,data,out,name,axis,cut,title):
    fig,ax=plt.subplots(figsize=(16,5.1),facecolor=DARK)
    fig.subplots_adjust(left=.075,right=.96,top=.84,bottom=.22)
    axes(ax)
    ax.add_collection(LineCollection(data["sections"][name],color=REFERENCE,alpha=.62,lw=.7))
    projected = "z" if axis=="x" else "x"
    for room in rooms:
        if left(room,axis)<cut<left(room,axis)+size(room,axis):
            label=room["roomId"].removeprefix("Room_")
            box(ax,room,left(room,projected),left(room,"y"),size(room,projected),size(room,"y"),label)
            for f in room.get("fixtures",[]):
                if not f.get("size"):
                    continue
                p,s=f["center"],f["size"]
                if abs(room["position"][axis]+p[axis]-cut) <= s[axis]/2:
                    a=room["position"][projected]+p[projected]-s[projected]/2
                    b=room["position"]["y"]+p["y"]
                    ax.plot([a,a+s[projected]],[b+s["y"]/2]*2,color=color(room),alpha=.8,lw=1.15)
    ax.set_ylim(-4.5,16)
    ax.set_xlim((-20,75) if projected=="z" else (-23,16))
    ax.set_ylabel("Y (m)  高程",color=LABEL)
    ax.set_xlabel("Z (m)  +Z 北" if projected=="z" else "X (m)  +X 东",color=LABEL)
    fig.suptitle(title,color=LABEL,fontsize=19,ha="left",x=.075,y=.94)
    foot(fig,"灰线 · 参考地图碰撞三角面的实际截线    彩线 · 关卡房间内表面与相交的固定碰撞顶面")
    fig.savefig(out,dpi=170,facecolor=DARK)
    plt.close(fig)


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("level",type=Path)
    p.add_argument("data",type=Path)
    p.add_argument("output",type=Path)
    a=p.parse_args()
    mac_font=Path("/System/Library/Fonts/Hiragino Sans GB.ttc")
    if mac_font.is_file():
        font_manager.fontManager.addfont(mac_font)
        plt.rcParams["font.family"]=font_manager.FontProperties(fname=mac_font).get_name()
    plt.rcParams["axes.unicode_minus"]=False
    a.output.mkdir(parents=True,exist_ok=True)
    rooms=read(a.level)["rooms"]
    data=read(a.data)["overlay"]
    plot_plan(rooms,data,a.output/"Alignment_Plan.png")
    plot_section(rooms,data,a.output/"Alignment_Longitudinal.png","longitudinal","x",.22,
                 "歌剧院 | 纵剖面 X = +0.22 m")
    plot_section(rooms,data,a.output/"Alignment_Transverse.png","transverse","z",24.225,
                 "歌剧院 | 横剖面 Z = 24.225 m")


if __name__=="__main__":
    main()
