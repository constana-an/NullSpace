"""栏杆饰面三方审图。改前重用 03c 实际整段画面；改后／原版用同机位 Blender。"""
import json
import os
from pathlib import Path
import sys
import bpy
from mathutils import Vector

D=Path(__file__).resolve().parent
sys.dont_write_bytecode=True
sys.path.insert(0,str(D))
from review_c7_03c import scene, plant, camera

def cameras(rs,area):
    layout=json.loads((D/'placements.json').read_text())
    if area[0]=='01':
        p=layout['审图机位']['c7m_foyer']
        yield 'c7m_foyer',p,(1050,645)
        yield 'c7m_landing_rail',((8.65,11.89,4.97),(5.20,10.65,4.13),30),(1050,645)
    else:
        yield 'c7m_court_steps',((-25.26,3.30,1.50),(-23.80,2.24,.90),25),(1050,645)
    for n,r in rs.items():
        line=list(map(Vector,r['路径米']))
        lookpoints=[('start',0),('end',len(line)-1)]
        if len(line)>2:
            lookpoints.append(('turn',min(range(1,len(line)-1),key=lambda i:
                (line[i]-line[i-1]).normalized().dot((line[i+1]-line[i]).normalized()))))
        for tag,i in lookpoints:
            a,b=line[max(0,i-1)],line[min(len(line)-1,i+1)]
            v=(b-a).normalized()
            t=line[i]+Vector((0,0,.92))
            if tag=='start':t+=v*.11
            if tag=='end':t-=v*.11
            off=Vector((-v.y,v.x,0)).normalized()
            if (abs(t.x+off.x)>abs(t.x) and r['区']!='08') or (r['区']=='08' and off.x>0):off.negate()
            cam=t+off*.71+Vector((0,0,.48))+v*(.32 if tag!='end' else -.32)
            yield n.removeprefix('SM_C7_BalustradeRun_')+'_'+tag,(cam,t,44),(600,440)

def run(phase):
    doc=json.loads((D/'placements.json').read_text())['栏杆整段']
    wanted=set(os.environ.get('C7_03D_VIEWS','').split(','))-{''}
    for area in (('01','02'),('08',)):
        rs={n:r for n,r in doc.items() if r['区'] in area}
        omit={name for r in rs.values() for name in r['旧渲染器']}
        s=scene('03d '+phase+area[0],area+('90',),set() if phase=='reference' else omit)
        if phase=='after':
            for n in rs:plant(s,bpy.data.collections[n+'_LOD0'],(0,0,0))
        for name,cam,size in cameras(rs,area):
            if wanted and not any(x in name for x in wanted):continue
            if phase=='reference' and not name.startswith('c7m_'):continue
            out=D/'review'/f'{name}_{phase}_03d.jpg'
            if out.exists() and os.getenv('C7_03D_KEEP'):continue
            camera(s,*cam)
            bpy.context.window.scene=s
            s.render.resolution_x,s.render.resolution_y=size
            s.render.resolution_percentage=100
            s.render.filepath=str(out)
            bpy.ops.render.render(write_still=True)
            print('出图',name,phase,flush=True)

if __name__=='__main__':run(sys.argv[-1])
