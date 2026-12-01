"""Checks W3's compiled threshold (bdynamic.turn_cube, concealed doors) on Room.fbx. No Blender, no Unity; not part of
any room hash. Geometry only: it says nothing about how the opening looks.

The threshold must cover the whole hole (opening + frame) at sill height, look up into the opening, start at the
wall's inner face (so the infill hides it from inside), and share its plane with no other face of the room or frame.

Usage: python3 threshold_check.py [Room.fbx ...]      (default: Room_W3 and Room_W3@Night)   exit 0 = all pass
"""
import array
import os
import struct
import sys
import zlib


def nodes(b):
    ver=struct.unpack_from('<I',b,23)[0]; big=ver>=7500; H='<QQQB' if big else '<IIIB'; hs=25 if big else 13
    def prop(p):
        t=chr(b[p]); p+=1
        if t in 'YCIFDL':
            f={'Y':'<h','C':'<b','I':'<i','F':'<f','D':'<d','L':'<q'}[t]; return struct.unpack_from(f,b,p)[0],p+struct.calcsize(f)
        if t in 'SR':
            n=struct.unpack_from('<I',b,p)[0]; return b[p+4:p+4+n],p+4+n
        n,enc,cl=struct.unpack_from('<III',b,p); raw=b[p+12:p+12+cl]
        if enc: raw=zlib.decompress(raw)
        a=array.array({'f':'f','d':'d','l':'q','i':'i','b':'b'}[t]); a.frombytes(raw[:n*a.itemsize]); return a,p+12+cl
    def rd(p):
        end,np,pl,nl=struct.unpack_from(H,b,p)
        if end==0: return None,p+hs
        name=b[p+hs:p+hs+nl].decode(); q=p+hs+nl; props=[]
        for _ in range(np):
            v,q=prop(q); props.append(v)
        ch=[]
        while q<end:
            c,q=rd(q)
            if c is None: break
            ch.append(c)
        return (name,props,ch),end
    out=[];p=27
    while True:
        n,p=rd(p)
        if n is None: return out
        out.append(n)
def load(b):
    res={}
    ns=nodes(b); obj=[n for n in ns if n[0]=='Objects'][0]
    models={n[1][0]:n for n in obj[2] if n[0]=='Model'}; geo={n[1][0]:n for n in obj[2] if n[0]=='Geometry'}
    con=[n for n in ns if n[0]=='Connections'][0]
    for c in con[2]:
        a,d=c[1][1],c[1][2]
        if a in geo and d in models:
            g={x[0]:x for x in geo[a][2]}
            m=models[d]; nm=m[1][1].split(b'\0')[0].decode()
            P=[x for x in m[2] if x[0]=='Properties70']
            xf={p[1][0].decode():list(p[1][4:]) for p in P[0][2] if p[1][0] in(b'Lcl Translation',b'Lcl Rotation',b'Lcl Scaling')} if P else {}
            res[nm]=dict(v=g['Vertices'][1][0],i=g['PolygonVertexIndex'][1][0],xf=xf,node=geo[a])
    return res
def polys(g):
    v=g['v'];o=[];cur=[]
    for k in g['i']:
        e=k<0
        if e:k=-k-1
        cur.append((v[3*k],v[3*k+1],v[3*k+2]))
        if e:o.append(cur);cur=[]
    return o


HALF_W, TOP, INNER, OUTER = 1.25, 2.35, 4.0, 4.30      # W3: 2.2 m opening + 0.15 frame; 8 m cube, 0.25 wall + 0.05
EPS = 2e-3


def up_area(q):
    """(normal.y, area) of a polygon."""
    n = [0.0, 0.0, 0.0]
    for k in range(1, len(q) - 1):
        a, b = ([q[k + j][i] - q[0][i] for i in range(3)] for j in (0, 1))
        n[0] += a[1] * b[2] - a[2] * b[1]
        n[1] += a[2] * b[0] - a[0] * b[2]
        n[2] += a[0] * b[1] - a[1] * b[0]
    length = sum(x * x for x in n) ** 0.5
    return (n[1] / length if length else 0.0), length / 2


def span(q, i):
    return min(p[i] for p in q), max(p[i] for p in q)


def in_sill(q):
    """The polygon lies in the sill plane and overlaps the threshold's rectangle by more than an edge."""
    x, z = span(q, 0), span(q, 2)
    return all(abs(p[1]) < EPS for p in q) and min(x[1], HALF_W) - max(x[0], -HALF_W) > EPS \
        and min(z[1], OUTER) - max(z[0], INNER) > EPS


def check(path, frame):
    parts, errors = load(open(path, "rb").read()), []
    sill = [q for q in polys(parts["Shell"]) if in_sill(q)]
    area = sum(up_area(q)[1] for q in sill)
    want = 2 * HALF_W * (OUTER - INNER)
    if abs(area - want) > 1e-3:
        errors.append(f"threshold area {area:.4f}, expected {want:.4f} (missing, short, or a second face in its plane)")
    if any(up_area(q)[0] < 0.999 for q in sill):
        errors.append("a threshold face does not look up into the opening")
    if any(span(q, 2)[0] < INNER - EPS or span(q, 2)[1] > OUTER + EPS or max(map(abs, span(q, 0))) > HALF_W + EPS for q in sill):
        errors.append("a threshold face leaves the opening")
    infill = [q for q in polys(parts["Conceal_Socket_W3_S"])]
    pts = [p for q in infill for p in q]
    if any(abs(p[2] - INNER) > EPS for p in pts) or abs(span(pts, 0)[0] + HALF_W) > EPS or abs(span(pts, 0)[1] - HALF_W) > EPS \
            or abs(span(pts, 1)[0]) > EPS or abs(span(pts, 1)[1] - TOP) > EPS \
            or abs(sum(up_area(q)[1] for q in infill) - 2 * HALF_W * TOP) > 1e-3:
        errors.append("the infill does not cover the whole hole in front of the threshold")
    for name, g in parts.items():
        if name != "Shell" and any(in_sill(q) for q in polys(g)):
            errors.append(f"{name} has a face in the threshold's plane")
    for name, g in load(open(frame, "rb").read()).items():
        at_door = [[(x, y, z + INNER + 0.125) for (x, y, z) in q] for q in polys(g)]
        if any(in_sill(q) for q in at_door):
            errors.append(f"{name} has a face in the threshold's plane")
    return errors


def main(argv):
    root = os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 4, "Assets", "_Project", "Art")
    frame = os.path.join(root, "Models", "Ch5", "Props", "SM_Ch5_DoorFrame_220x220x15.fbx")
    rooms = argv or [os.path.join(root, "CompiledBoullee", "Level_C5_Monument", r, "Room.fbx") for r in ("Room_W3", "Room_W3@Night")]
    failed = 0
    for path in rooms:
        errors = check(path, frame)
        failed += bool(errors)
        print(("FAIL " if errors else "PASS ") + path + "".join("\n  " + e for e in errors))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
