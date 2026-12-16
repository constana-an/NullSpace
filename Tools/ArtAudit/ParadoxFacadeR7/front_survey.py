"""Surveys the actual imported render and collision envelope, no files are modified."""
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from collections import defaultdict
import bpy,sys
dirname=Path(sys.argv[-1])
def load(file):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(file));bpy.context.view_layer.update()
def data(obj):
    return [tuple((-u.x,u.z,-u.y)) for v in obj.data.vertices for u in (obj.matrix_world@v.co,)]
def bounds(coords):
    return tuple((round(min(v[i] for v in coords),4),round(max(v[i] for v in coords),4)) for i in range(3))
def hit(trees,a,b):
    d=Vector(b)-Vector(a);span=d.length;d.normalize(); rows=[]
    for name,tree in trees:
        q,n,i,l=tree.ray_cast(Vector(a),d,span)
        if q:rows.append([round(l,3),name,tuple(round(k,3) for k in q)])
    return sorted(rows)[:8]
def survey(file):
    load(file)
    trees=[]
    for o in bpy.context.scene.objects:
        if o.type!='MESH' or not o.data.vertices:continue
        v=data(o);(x,X),(y,Y),(z,Z)=bounds(v)
        if x>-8 or X<-16 or y>22 or Y<9 or z>-32 or Z<-48.5:continue
        ps=[p.vertices[:] for p in o.data.polygons]
        tree=BVHTree.FromPolygons(v,ps);trees.append((o.name,tree))
        print('OBJECT',o.name,bounds(v),len(v),len(ps))
        if 'Tower_Shaft' in o.name and 'Collision' not in file.name:
            heads=list(range(len(v)))
            def root(i):
                while i!=heads[i]:
                    i,heads[i]=heads[i],heads[heads[i]]
                return i
            def link(a,b):heads[root(b)]=root(a)
            mem={}
            for i,p in enumerate(v):
                k=tuple(round(s,4) for s in p)
                if k in mem:link(i,mem[k])
                else:mem[k]=i
            for face in ps:
                for i in face[1:]:link(face[0],i)
            groups=defaultdict(list)
            for i,face in enumerate(ps):
                groups[root(face[0])].append(i)
            out=[]
            for g in groups.values():
                coords=[v[j] for idx in g for j in ps[idx]]
                (a,A),(b,B),(c,C)=bounds(coords)
                if a<-12.0 and A>-13.35 and b<20.3 and B>9 and c<-34.9 and C>-48:
                    out.append((len(g),a,A,b,B,c,C))
            for g in sorted(out,key=lambda b:(b[3],b[5],b[1])):print('WALL_PART',*g)
    for z in (-35,-36,-37,-38.5,-40.0,-42,-44.0,-46.0,-47.2):
      for y in (11.3,12.3,14.5,15.5,16.5,17.8,18.5,19.7,20.05):
        print('RAY',z,y,hit(trees,(-20,y,z),(-6.7,y,z))[:5])
    for z in (-36.5,-39.5,-41.4,-43,-45.8):
      for x in (-12.5,-11.7,-10.8,-9.65,-8.2):
        print('FLOOR',z,x,hit(trees,(x,19.31,z),(x,10.43,z))[:4])
survey(dirname/'Lookdev/ParadoxV103_Lookdev.fbx')
survey(dirname/'ParadoxV103_Collision.fbx')
