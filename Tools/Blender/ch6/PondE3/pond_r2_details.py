"""E3b local details. Executed by build_pond_e3.py after the original engine bounds were authored."""
# Study apertures in local XY, elevation Z. None of these pieces has physics components.
pbr('R2StoneA','7C8586',.53,textures['VolcanicStone'])
pbr('R2StoneB','929590',.58,textures['VolcanicStone'])
pbr('R2StoneC','8B8D88',.57,textures['VolcanicStone'])
pbr('R2WarmLinen','BA785A',.84,textures['Plaster'])
pbr('R2EcruLinen','DCD2BA',.85,textures['Plaster'])
pbr('R2Hoop','615447',.36,metal=.23)
pbr('R2Wainscot','775A40',.64,textures['Cedar'])
pbr('R2CreamSnow','E9EDF0',.88,textures['Plaster'])
localrng=random.Random(6032)
stone_keys=('R2StoneA','R2StoneC','R2StoneB','R2StoneC','R2StoneA')
A=(-8.,-3.,-3.,4.)
B=(3.,8.,.5,4.5)
# A/C widths 0.35–0.40 m. The nearest face has ≥ 9 mm clearance from the actual
# water rectangle. Do not put any sill on the low-window W edge of Pool A.
spans=[
 ('A_N',-7.98,-3.009,4.009, 1,'x',.395,.91),
 ('A_S',-7.936,-3.028,-3.041,-1,'x',.386,.924),
 ('A_E',-2.989,3.995,-2.979, 1,'y',.365,.91),
 ('B_S',3.021,7.968,.468,-1,'x',.355,.91),
 ('B_W',.49,4.50,2.990,-1,'y',.355,.91),
]
for ix,(tag,l,r,edge,s,axis,w,deck) in enumerate(spans):
    arr=[]
    n=max(1,round((r-l)/.58)); delta=(r-l)/n
    for i in range(n):
        key=stone_keys[(i+2*ix)%len(stone_keys)]
        a=l+(i+.5)*delta
        width=w+localrng.uniform(-.013,.013)
        h=localrng.uniform(.138,.162)
        c=(a,edge+s*width*.5,deck+.026-h*.5) if axis=='x' else (edge+s*width*.5,a,deck+.026-h*.5)
        size=(delta-.009,width,h) if axis=='x' else (width,delta-.009,h)
        arr.append((c,size,key))
    boxes('PondBasin','E3b_DressedStone_'+tag,arr,.010)
# Supplemental edging already adds a 0.15 m dressed face; the substrate
# contributes a lower shadow instead of a second intersecting slab.
# Lower wall cladding. Repeat the original door/window cut intervals; no strip
# crosses a jamb, sash, sill, switch or the back of the hot-spring mechanics.
for side in ('South','North','West','East'):
    lim=7.89 if side in ('South','North') else 6.85
    cuts=[(v-1.28,v+1.28,z-.015,z+2.38) for _,wall,v,z in door_specs if wall==side]
    if side=='West':
        l,r,b,t=clear_window
        cuts.append((l-.13,r+.13,b-.13,t+.13))
    panels=[]; bars=[]
    brows=sorted({-lim,lim,*[v for l,r,_,_ in cuts for v in (l,r)]})
    for l,r in zip(brows,brows[1:]):
        if r-l<.14: continue
        mid=(l+r)*.5
        floor=2.50 if side=='North' and mid>3.02 else .90
        if side=='West': continue # separate western sash, columns and threshold already carry a lower rail
        if side=='East' and .51<mid<4.49: floor=.03
        low=max(.14,floor+.045); high=floor+.88
        if any(L<mid<R and low<T and high>Bb for L,R,Bb,T in cuts):
            continue
        n=max(1,round((r-l)/.196)); dx=(r-l)/n
        for i in range(n):
            a=l+(i+.5)*dx
            panels.append((*wall_box(side,a,(low+high)*.5,dx-.008,.042,high-low-.017,.155),
                           'R2Wainscot' if i%5!=2 else 'DeckWarm'))
        bars.append((*wall_box(side,mid,high+.028,r-l-.022,.069,.093,.168),'CedarDark'))
        bars.append((*wall_box(side,mid,low+.018,r-l-.022,.056,.069,.166),'CedarDark'))
    for level in (3.18,4.43):
        for l,r in zip(brows,brows[1:]):
            if any(L<(l+r)*.5<R and B0-.14<level<T+.14 for L,R,B0,T in cuts):continue
            # Existing West wall already carries its low-window framing and two lintels.
            if side=='West':continue
            bars.append((*wall_box(side,(l+r)*.5,level,r-l-.041,.076,.143,.126),'CedarDark'))
    if panels:boxes('PondWalls','E3b_'+side+'_HinokiWainscot',panels,.003)
    if bars:boxes('PondWalls','E3b_'+side+'_WainscotAndGirt',bars,.004)

# Both lengths of long roof and the parapet opening receive a readable snow edge.
snow=[]
for side,lim,h in [('North',8.17,6.124),('South',8.17,6.124),('East',7.00,6.114),('West',7.00,6.114)]:
    n=round(lim*2/1.02); d=lim*2/n
    for i in range(n):
        z=h+.008*math.sin(i*1.52)
        snow.append((*wall_box(side,-lim+(i+.5)*d,z,d-.003,.405+.010*math.cos(i*.8),.079,.035),'R2CreamSnow'))
boxes('PondWalls','E3b_ContinuousParapetSnow',snow,.012)
boxes('PondGallery','E3b_SnowOnCoveredEave',[
  ((-7.25+i*.772,4.775,5.448+.008*math.sin(i)),(.777,.287,.083),
   'R2CreamSnow' if i%5 else 'Snow') for i in range(20)],.010)

def toroidal_band(buf,x,y,z,r0,r1,key,h=.018,n=16):
    for i in range(n):
        a=i*math.tau/n;b=(i+1)*math.tau/n
        def p(r,t,d):return (x+r*math.cos(t),y+r*math.sin(t),z+d)
        for sign in (-1,1):
            q=sign*h/2
            buf.poly([p(r0,a,q),p(r1,a,q),p(r1,b,q),p(r0,b,q)],key,(0,0,sign))
        mid=(a+b)/2
        buf.poly([p(r1,a,-h/2),p(r1,b,-h/2),p(r1,b,h/2),p(r1,a,h/2)],key,(math.cos(mid),math.sin(mid),0))
        buf.poly([p(r0,a,-h/2),p(r0,b,-h/2),p(r0,b,h/2),p(r0,a,h/2)],key,(-math.cos(mid),-math.sin(mid),0))

# Hinoki bucket with open interior, hoops and separated scoop; all tucked into
# the NW corner behind the north garden edge, never in the pool or route.
x,y=-7.54,6.56
b=geo.Buf('E3b_NorthAlcoveHinokiBucket')
geo.cyl(b,(x,y,.936),.156,.067,'CedarDark',segs=16)
for i in range(16):
    a=i*math.tau/16
    geo.box(b,(x+.167*math.cos(a),y+.167*math.sin(a),1.073),(.023,.063,.279),
            'CedarHoney' if i%3 else 'DeckPale',rot=Matrix.Rotation(a,3,'Z'))
for h in (.964,1.168):
    toroidal_band(b,x,y,h,.171,.193,'R2Hoop')
geo.cyl(b,(x+.136,y-.108,1.228),.045,.036,'CedarHoney',segs=10)
geo.box(b,(x+.026,y-.108,1.236),(.209,.025,.023),'DeckPale')
mesh('PondGallery',b)
boxes('PondGallery','E3b_WashStool',[
  ((-7.48,5.985,1.168),(.405,.338,.076),'DeckPale'),
  *[((-7.48+x,5.985+y,1.022),(.065,.061,.233),'CedarHoney') for x in (-.142,.142) for y in (-.110,.110)]
],.008)
boxes('PondGallery','E3b_TowelRailTimber',[
  ((-3.91,6.939,2.31),(.941,.103,.073),'CedarHoney'),
  *[((x,6.983,2.296),(.093,.122,.147),'CedarDark') for x in (-4.335,-3.485)]
],.004)
boxes('PondGallery','E3b_FoldedEcruTowel',[
  ((-4.096,6.881,2.074),(.319,.024,.431),'R2EcruLinen'),
  ((-4.093,6.923,2.215),(.302,.023,.212),'R2EcruLinen'),
  ((-4.094,6.905,2.324),(.314,.066,.024),'R2EcruLinen')
],.004)
boxes('PondGallery','E3b_FoldedTerracottaTowel',[
  ((-3.698,6.878,2.106),(.274,.023,.358),'R2WarmLinen'),
  ((-3.7,6.927,2.219),(.262,.022,.204),'R2WarmLinen'),
  ((-3.696,6.904,2.325),(.269,.073,.025),'R2WarmLinen')
],.004)
# Keep the native door hatch under its original geometry; avoid a shared plane
# between the floor tile lip and its redundant low-poly art trim.
bpy.data.objects.remove(bpy.data.objects['POND_HatchFlushTrim'],do_unlink=True)
