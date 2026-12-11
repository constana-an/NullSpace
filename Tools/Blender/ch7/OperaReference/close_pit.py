"""The orchestra's rehearsal pages and close-view stand hardware."""

import math

import numpy as np

FINISH = ("FFFFFF",0,.81,"RehearsalScore",0)
HERO_STANDS = {(0,42.41),(-1.85,40.867),(-2.04,42.68),(1.90,42.68)}


def manuscript(write):
    size_x,size_y=1024,720
    v,u=np.mgrid[:size_y,:size_x]/np.array([size_y,size_x])[:,None,None]
    rng=np.random.default_rng(71)
    grain=rng.normal(0,.009,(size_y,size_x))
    edge=np.exp(-17*np.minimum(v,1-v))*.036+np.exp(-35*np.abs(u-.5))*.054
    mottled=.004*np.sin(47*u+39*v)+.006*np.cos(15*u+24*v)
    stock=np.array([.825,.770,.638])+(.009*np.sin(math.tau*u)+grain+mottled-edge)[...,None]
    mask=np.zeros_like(u)

    def region(x0,x1,y0,y1):
        return (slice(max(0,int(y0*size_y)-2),min(size_y,int(y1*size_y)+3)),
                slice(max(0,int(x0*size_x)-2),min(size_x,int(x1*size_x)+3)))

    def line(x,y,a,b,r=.00135):
        ix=region(min(x,a)-r,max(x,a)+r,min(y,b)-r,max(y,b)+r)
        dx,dy=u[ix]-x,v[ix]-y
        sx,sy=a-x,b-y
        t=np.clip((dx*sx+dy*sy)/max(sx*sx+sy*sy,1e-10),0,1)
        d=np.hypot(dx-sx*t,dy-sy*t)
        mask[ix]=np.maximum(mask[ix],np.clip((r+.0006-d)/.0012,0,1))

    def ellipse(x,y,rx,ry,tilt=.36,open_center=False):
        bound=max(rx,ry)*1.12
        ix=region(x-bound,x+bound,y-bound,y+bound)
        dx,dy=u[ix]-x,v[ix]-y
        co,si=math.cos(tilt),math.sin(tilt)
        r=np.hypot((dx*co+dy*si)/rx,(-dx*si+dy*co)/ry)
        ink=np.clip((1.078-r)*8.4,0,1)
        if open_center:
            ink*=np.clip((r-.45)*12,0,1)
        mask[ix]=np.maximum(mask[ix],ink)

    for page in (0,1):
        x0=page*.50+.040
        end=x0+.417
        for system in range(4):
            y=.775-system*.173
            staff=.0121
            for bar in range(5):
                line(x0,y+bar*staff,end,y+bar*staff,.00079)
            # A drawn treble clef and three strong barlines per system.
            clef=[(.019,-.021),(.030,-.013),(.034,.006),(.027,.030),(.018,.046),
                  (.018,.059),(.029,.073),(.037,.077),(.037,.055),(.030,.044),
                  (.015,.031),(.011,.018),(.017,.007),(.029,.005),(.036,.011),
                  (.035,.023),(.024,.027),(.018,.019)]
            for a,b in zip(clef,clef[1:]):
                line(x0+a[0],y+a[1],x0+b[0],y+b[1],.0017)
            for bar in (.156,.279,.416):
                line(x0+bar,y,x0+bar,y+4*staff)
            for measure in range(3):
                phase=2*page+system+measure
                start=x0+.056+measure*.124
                tune=[1,3,4,3,0,1,4,2,3,5,4,1]
                for k in range(5):
                    xx=start+k*.018
                    yy=y+.00605*tune[(phase+k*2)%len(tune)]
                    stem_up=yy<y+.023
                    ellipse(xx,yy,.0068,.0046,.37,k==4 and measure%2==1)
                    edge_x=xx+(.0059 if stem_up else -.0059)
                    height=yy+(.030 if stem_up else -.029)
                    line(edge_x,yy,edge_x,height,.00105)
                    if k==0 or k==2:
                        line(edge_x,height,edge_x+.006,height-.006,.00125)
                        line(edge_x+.006,height-.006,edge_x+.006,height-.015,.00125)
            # Opening rules identify the voices without adding text to the props.
            line(x0+.002,y-.013,x0+.026,y-.013,.00062)
        line(x0+.003,.875,end-.006,.875,.00105)
        line(x0+.126,.902,x0+.277,.902,.00260)
    ink=np.array([.138,.100,.069])
    write("RehearsalScore",stock*(1-.88*mask[:,:,None])+ink*.88*mask[:,:,None])


def pages(area, mesh, authored_uvs, x, y, base, tilt=0):
    bm=mesh(area,"StudioScoreLeaves","RehearsalScore")
    authored_uvs.add(bm)
    uv=bm.loops.layers.uv.verify()
    width,height=.196,.241 if tilt else .199
    for side in (-1,1):
        cols=8
        rows=3
        sheets=[]
        uv_by_vertex={}
        for layer in (0,1):
            grid=[]
            for j in range(rows+1):
                row=[]
                vv=j/rows
                for i in range(cols+1):
                    uu=i/cols
                    xx=side*(.006+width*uu)
                    zz=base+.872+height*vv
                    lift=(.005*uu**4*vv**3+.003*math.sin(uu*math.pi))
                    vert=bm.verts.new((x+xx,y-.029+tilt*(zz-base-.872)-lift+layer*.0037,zz))
                    row.append(vert)
                    uv_by_vertex[vert]=(.5+side*(.009+.486*uu),.011+.974*vv,layer)
                grid.append(row)
            sheets.append(grid)
        def add(verts,edge=False):
            f=bm.faces.new(verts)
            for l in f.loops:
                u,v,layer=uv_by_vertex[l.vert]
                if edge=="horizontal":
                    u,v=(.03+.16*u,.05+.025*layer)
                elif edge=="vertical":
                    u,v=(.03+.021*layer,.05+.14*v)
                l[uv].uv=(u,v)
        a,b=sheets
        for grid in (a,b):
            for j in range(rows):
                for i in range(cols):
                    add((grid[j][i],grid[j][i+1],grid[j+1][i+1],grid[j+1][i]))
        for j in (0,rows):
            for i in range(cols):
                add((a[j][i],a[j][i+1],b[j][i+1],b[j][i]),"horizontal")
        for i in (0,cols):
            for j in range(rows):
                add((a[j][i],a[j+1][i],b[j+1][i],b[j][i]),"vertical")


def fastener(area,tube,part,at,axis,r=.010):
    tube(area,part,"PatinatedTrim",
         [tuple(v-n*.004 for v,n in zip(at,axis)),tuple(v+n*.005 for v,n in zip(at,axis))],r,8)


def hero(area,box,tube,extrude,lathe,mesh,authored_uvs,light,x,y,base):
    def at(dx,dy,z):
        return (x+dx,y+dy,base+z)

    lathe(area,"StudioStandLowerPost","BackstageSteel",x,y,
          [(base+.043,.039),(base+.061,.040),(base+.092,.028),(base+.648,.024),
           (base+.675,.031),(base+.697,.027)],16,smooth=True)
    lathe(area,"StudioStandInnerPost","RigSteel",x,y,
          [(base+.670,.018),(base+.931,.018),(base+.959,.020)],16,smooth=True)
    for dx,dy in ((0,-.184),(-.182,.131),(.182,.131)):
        tube(area,"StudioStandLeg","BackstageSteel",[at(0,0,.085),at(dx*.46,dy*.46,.047),
             at(dx*.89,dy*.89,.028),at(dx,dy,.026)],.017,8,frame=(0,0,1))
        box(area,"StudioStandFootPad","SceneryRubber",at(dx,dy,.010),(.052,.043,.026),bevel=.008)
    box(area,"StudioStandHeightCollar","BackstageEnamel",at(0,0,.692),(.081,.075,.062),bevel=.009)
    fastener(area,tube,"StudioStandHeightPin",at(.045,.008,.689),(1,0,0),.014)
    box(area,"StudioStandHeightWing","PatinatedTrim",at(.068,.008,.688),(.038,.031,.015),bevel=.005)
    box(area,"StudioStandTiltYoke","BackstageSteel",at(0,.034,.960),(.120,.087,.075),bevel=.010)
    for side in (-1,1):
        fastener(area,tube,"StudioStandTiltPins",at(side*.066,.033,.960),(side,0,0),.016)
    tilt=.155
    points=[at(-.231,-.025,.842),at(.231,-.025,.842),at(.231,.021,1.134),at(-.231,.021,1.134)]
    extrude(area,"StudioStandDesk","GalleryWalnut",points,(0,.043,0),True)
    box(area,"StudioStandPageLedge","WorkOak",at(0,-.049,.851),(.471,.084,.042),bevel=.007)
    for sign in (-1,1):
        dx=sign*.174
        tube(area,"StudioStandPageSprings","PatinatedTrim",[
             at(dx,-.064,.845),at(dx,-.081,.863),at(dx*.97,-.062,.887),at(dx*.89,-.041,.915)],
             .0085,9,frame=(1,0,0))
        fastener(area,tube,"StudioStandLedgeScrews",at(sign*.205,-.094,.851),(0,-1,0),.009)
    pages(area,mesh,authored_uvs,x,y,base,tilt)

    box(area,"StudioLampClampFixed","BackstageEnamel",at(.119,.020,1.115),
        (.084,.067,.053),bevel=.008)
    box(area,"StudioLampClampMoving","PatinatedTrim",at(.118,.045,1.086),
        (.063,.040,.026),bevel=.005)
    fastener(area,tube,"StudioLampJawThread",at(.117,.070,1.099),(0,1,0),.014)
    tube(area,"StudioLampClampTHandle","RigSteel",
         [at(.090,.077,1.097),at(.145,.077,1.097)],.007,8)
    for dx,dy,z in ((.120,.014,1.155),(.102,-.003,1.225)):
        tube(area,"StudioLampArmPivot","PatinatedTrim",[at(dx-.022,dy,z),at(dx+.022,dy,z)],
             .018,12)
    tube(area,"StudioLampArmLower","BackstageSteel",[
         at(.120,.020,1.135),at(.121,.013,1.154),at(.101,.001,1.224)],
         .013,10,frame=(1,0,0))
    tube(area,"StudioLampArmUpper","BackstageSteel",[
         at(.102,-.001,1.225),at(.063,-.047,1.267),at(.014,-.066,1.268)],
         .012,10,frame=(1,0,0))
    # The hood extends below the rim so the downlight reads as a lamp, not a bare bar.
    hood=[at(-.128,-.117,1.217),at(-.112,-.115,1.267),at(-.084,-.113,1.292),
          at(.056,-.113,1.292),at(.094,-.115,1.267),at(.114,-.117,1.217)]
    extrude(area,"StudioLampFoldedHood","BackstageEnamel",hood,(0,.079,0),True)
    box(area,"StudioLampOpalDiffuser","ChandelierFlame",at(-.009,-.081,1.216),
        (.189,.056,.016),bevel=.007)
    light("PitScoreLamp",at(-.009,-.084,1.205),8,(1,.87,.64),.080,.59,
          target=at(-.009,-.022,.987),unity=.067,angle=100)
    box(area,"StudioLampCableGland","BackstageEnamel",at(-.087,-.037,1.250),
        (.023,.029,.026),bevel=.006)
    tube(area,"StudioLampCord","SceneryRubber",[
         at(-.087,-.022,1.250),at(-.082,.018,1.227),at(-.053,.055,1.195),
         at(-.029,.068,1.141),at(-.016,.073,1.062),at(.023,.066,.994),
         at(.036,.033,.938),at(.034,.027,.729)],.0064,8,frame=(1,0,0))
    for dx,dy,z in ((-.023,.069,1.107),(.022,.066,.993)):
        box(area,"StudioLampCordCleats","PatinatedTrim",at(dx,dy,z),(.032,.025,.020),bevel=.004)


def podium(area,box,tube,lathe,level,front):
    lathe(area,"StudioPodiumNoseline","GalleryWalnut",0,42.53,
        [(level+.111,.711),(level+.128,.724),(level+.159,.721),(level+.179,.708)],64)
    for i in range(12):
        a=math.tau*i/12
        normal=(math.cos(a),math.sin(a),0)
        fastener(area,tube,"StudioPodiumNoselinePins",
            (.724*normal[0],42.53+.724*normal[1],level+.145),normal,.010)
    # End knobs follow the actual opening handrails, clear of the stair tread.
    for x in (-9.50,-7.90):
        for y,z,sign in ((37.13,1.03,-1),(40.34,level+1.03,1)):
            profile=[(y+sign*d,r) for d,r in ((-.040,.077),(-.018,.092),(.010,.093),
                                             (.039,.076),(.064,.050),(.084,.017))]
            lathe(area,"StudioPitRailEnds","GalleryWalnut",x,z,profile,24,"y",smooth=True)
