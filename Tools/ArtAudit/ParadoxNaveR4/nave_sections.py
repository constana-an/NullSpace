"""R4 review pieces only: two pairs at most, matched section, no wider stone bore."""
import math,sys,json
from pathlib import Path
root=Path.cwd()
sys.path.insert(0,str(root/'Tools/Blender/ParadoxSanctuary'))
from north_gallery import loft,export,kit,out,bpy,TRIM,STONE,WORN,BASALT,SHADE,COPPER
from mathutils import Vector
pi=math.pi

def p(t,n,z):
    return (75.61+(17.76+n)*math.sin(t),z,14.62+(7.66+n)*math.cos(t))

def block(aa,bb,Z,ZZ,rr,RR,role,s=.004):
    loft([[p(a,n,q) for a,n in ((aa,rr),(bb,rr),(bb,RR),(aa,RR))] for q in (Z,ZZ)],role,s)

def original_without_metal(z,a,b,sty):
    for t in (a,b):
        block(t-.009,t+.009,z-.123,z+1.07,-.164,.195,TRIM)
        if sty=='legacy':block(t-.003,t+.003,z-.095,z+1.042,-.191,-.151,COPPER)
    for q in (z,z+.947):
        for k in range(2):
            u=a+k*pi/32
            block(u+.003,u+pi/32-.003,q-.065,q+.065,-.115,.245,WORN)
            if sty=='legacy':block(u+.004,u+pi/32-.004,q-.021,q+.021,-.139,-.109,SHADE)

def splay(z,a,b,character):
    # 52-mm face, 110-mm relieved bed; the original inner edge stays where it was.
    # The same stone templates are used in both angular positions (two orientations of the old wall).
    for t,sign in ((a,-1),(b,1)):
        profile=[(.009,.195),(.009,-.154),(.005,-.164),(-.004,-.164),(-.009,-.112),
                 (-.006,-.06),(.005,.091),(.005,.195)]
        for i,(d,D) in enumerate(((z-.118,z+.302),(z+.311,z+.689),(z+.698,z+1.065))):
            loft([[p(t+sign*k,n,q) for k,n in profile] for q in (d,D)],TRIM if i==1 else WORN,.005)
    for q,sign in ((z,-1),(z+.947,1)):
        # The old aperture end is q; none of these profiles enters the measured open slot farther than 65 mm.
        profile=[(.065,.225),(.065,-.125),(.054,-.159),(.012,-.159),(-.048,-.112),
                 (-.061,-.053),(-.035,.089),(-.035,.231)]
        def sill(u,v,role,endmod=0):
            loft([[p(t,n,q+sign*(depth+shift)) for depth,n in profile]
                  for t,shift in [(u,0),(v,endmod)]],role,.006)
        if character=='stone':
            for u,v in ((a+.004,(a+b)*.5-.004),((a+b)*.5+.004,b-.004)):
                sill(u,v,WORN)
        else:
            # Real ashlar lock: truncated apex, visible wedge, no applied metal or graphic marker.
            # A 10-mm mortar seam matches both openings. Tone is the existing worn limestone, not emission.
            mid=(a+b)*.5
            lk=mid-.026; rk=mid+.026
            sill(a+.003,lk-.0012,STONE)
            sill(lk+.0012,rk-.0012,TRIM)
            sill(rk+.0012,b-.003,STONE)
            # Shape signature at the original outer surface: angled eased edge shoulders,
            # both entirely within the existing sill thickness and footprint.
            for t,s in ((lk-.012,-1),(rk+.012,1)):
                points=[(t-.007,.043,-.160),(t+.007,.043,-.160),(t+s*.004,.059,-.146)]
                loft([[p(th,n+up,q+sign*d) for th,d,n in points] for up in (0.,.011)],WORN,.001)

def angled_head(z,a,b,role):
    # Actual dressed stone intrados on the crown-facing end. It cuts an asymmetric
    # silhouette out of the real view without expanding the previous rectangular bore.
    # Six connected-looking closed voussoirs; the 6mm joints stay dark and historic.
    # Do not move any thresholds, and leave the long tapered lip in the original wall's depth.
    def curve(u,d):
        half=(abs(2*u-1))
        return a+.003+d*half**.80
    d=.060 if role=='strong' else .047
    N=6
    for i in range(N):
        u,v=(i+.012)/N,(i+1-.012)/N
        qs=[(u,0.),((u+v)*.5,.002),(v,0.)]
        rings=[]
        for t,w in qs:
            q=z+.062+t*.823
            h=curve(t,d)+w
            # Start beyond the former bar's cap; slight real bevel at the tip if viewed off-axis.
            rings.append([
                p(a-.008,-.109,q),p(h-.006,-.113,q),p(h,-.080,q),
                p(h-.002,-.016,q),p(h-.013,.153,q),p(a-.008,.167,q)])
        loft(rings,WORN if i in (1,4) else TRIM,.004)

def bays(indices,mode):
    for i in indices:
        z=20.106+1.976*i
        for j in (9,23):
            a,b=j*pi/32,(j+2)*pi/32
            if mode in ('quiet','legacy'): original_without_metal(z,a,b,mode)
            else:
                splay(z,a,b,'key' if mode in ('arch','strong') else mode)
                if mode in ('arch','strong'):angled_head(z,a,b,mode)

for name,indices,mode in (
    ('R4Legacy23',(2,3), 'legacy'),
    ('R4Quiet',(3,), 'quiet'),
    ('R4Splay',(3,), 'stone'),
    ('R4Key',(3,), 'key'),
    ('R4Rhythm',(2,3), 'key'),
    ('R4Arch',(3,), 'arch'),
    ('R4ArchRhythm',(2,3), 'strong'),
):
    kit.rng.seed(204021)
    bays(indices,mode)
    export(name)
print('[R4] preview only: six physically modeled variants and an exact legacy mask exported as isolated render parts')
