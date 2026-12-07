"""用同机位、同环境灯和单面材质复查当前 FBX 的三项修订。"""
import bpy
import json
import os
import math
import sys
from pathlib import Path
from mathutils import Vector
D=Path(__file__).resolve().parent
sys.dont_write_bytecode=True
sys.path.insert(0,str(D))
from review_c7_03b import setup, camera, light, drop
from rework_c7_03c import W
L=json.loads((W/'placements.before.json').read_text())
RUNS=json.loads((W/'RailRuns_03c.json').read_text())
REF=D.parent/'OperaReference'/'C7_OperaReference.blend'
from rework_c7_03b import COLORS

def scene(name,sectors,omit):
    s=setup(name)
    s.render.use_persistent_data=True
    with bpy.data.libraries.load(str(REF),link=True) as (src,dst):
        dst.collections=[n for n in src.collections if n[:2] in sectors and n[2:3]=='_']
        dst.worlds=[n for n in src.worlds if n=='Opera house late evening']
    for c in dst.collections:
        into=bpy.data.collections.new(c.name+'审图')
        s.collection.children.link(into)
        for o in c.all_objects:
            if o.name not in omit and not any('_'+tag+'_' in o.name for tag in omit):
                into.objects.link(o)
    if dst.worlds:s.world=dst.worlds[0]
    return s

def col(name):
    return bpy.data.collections['SM_C7_'+name+'_LOD0']

def adapt(drop_root):
    for o in drop_root.children:
        for s in o.material_slots:
            m=s.material
            if not m or not m.use_nodes:continue
            name=m.name+'｜URP'
            m2=bpy.data.materials.get(name)
            if not m2:
                m2=m.copy();m2.name=name
                m2.use_backface_culling=True
                nt=m2.node_tree
                b=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
                b.inputs['Sheen Weight'].default_value=0
                for link in list(b.inputs['Normal'].links):nt.links.remove(link)
                if b.inputs['Base Color'].links:
                    original=b.inputs['Base Color'].links[0].from_socket
                    attribute=nt.nodes.new('ShaderNodeVertexColor')
                    attribute.layer_name='AO'
                    mult=nt.nodes.new('ShaderNodeMixRGB')
                    mult.blend_type='MULTIPLY';mult.inputs[0].default_value=1
                    nt.links.new(original,mult.inputs[1])
                    nt.links.new(attribute.outputs['Color'],mult.inputs[2])
                    nt.links.new(mult.outputs[0],b.inputs['Base Color'])
            s.link='OBJECT';s.material=m2

def plant(sc,c,at,angles=(0,0,0),color=None):
    r=drop(sc,c,at,angles,color=color);adapt(r);return r

def render(s,name,cam,size=(1050,645)):
    if only and not any(x in name for x in only):return
    camera(s,*cam)
    bpy.context.window.scene=s
    if (D/'review'/f'{name}_{state}_03c.jpg').is_file() and os.getenv('C7_03C_KEEP'):
        return
    s.render.resolution_x,s.render.resolution_y=size
    s.render.resolution_percentage=100
    s.render.filepath=str(D/'review'/f'{name}_{state}_03c.jpg')
    bpy.ops.render.render(write_still=True)
    print('已出：',name,state,flush=True)

def seats():
    rows=L['放置']['StallSeat']
    s=scene('座椅',('03','04','05','06','13','90'),{tag for row in rows for tag in row['原部件']})
    for r in rows:plant(s,col('StallSeat'),r['位置'],(0,0,r['绕Z弧度']))
    render(s,'c7m_stalls',L['审图机位']['c7m_stalls'])
    render(s,'c7m_stalls_stage',((.0,44.6,2.44),(.0,27.6,1.34),27))
    render(s,'c7m_stalls_rear_close',((.88,30.28,1.52),(2.50,31.11,.87),56))

def clothes():
    keys=[k for k in L['放置'] if k.startswith('HangingCoat_')]
    rows=[r for k in keys for r in L['放置'][k]]
    s=scene('挂衣',('08','90'),{tag for row in rows for tag in row['原部件']})
    for r in rows:
        label=next(k for k,v in COLORS.items() if v.lower()==str(r['sRGB']).lstrip('#').lower()) if isinstance(r['sRGB'],str) else r['颜色']
        plant(s,col(r['模块']),r['位置'],(0,r['绕Y弧度'],r['绕Z弧度']),label)
    light(s,'衣帽间柔光',(-13.2,8.07,2.22),(-13.4,9.97,1.45),78,1.58,(1,.877,.719))
    render(s,'c7m_cloak',L['审图机位']['c7m_cloak'])
    render(s,'c7m_cloak_hem',((-13.43,9.12,1.04),(-13.44,9.93,.96),31))

def rails(area):
    rs={n:r for n,r in RUNS.items() if r['区'] in area}
    omit={q for r in rs.values() for q in r['旧渲染器']}
    s=scene('栏杆'+area[0],area+('90',),omit)
    if state=='after':
        for n in rs:plant(s,bpy.data.collections[n+'_LOD0'],(0,0,0))
    else:
        for key in ('Balustrade_Spindle','Balustrade_Handrail','Balustrade_Slope','Balustrade_Newel'):
            for r in L['放置'][key]:
                if r['区域'] not in area:continue
                root=plant(s,col(key),r['位置'],(0,0,r['绕Z弧度']))
                root.scale=r['缩放']
                if '升高' in r:
                    rise=r['升高']; name=key.split('_')[1]
                    for o in root.children:
                        o.data=o.data.copy()
                        for v in o.data.vertices:
                            v.co.z += (rise/r['缩放'][2]-(.459 if name=='Slope' else 0))*v.co.x
    if area[0]=='01':
        render(s,'c7m_foyer',L['审图机位']['c7m_foyer'])
        render(s,'c7m_landing_rail',((8.65,11.89,4.97),(5.20,10.65,4.13),30))
    else:
        render(s,'c7m_court_steps',((-25.26,3.30,1.50),(-23.80,2.24,.90),25))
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
            render(s,n.removeprefix('SM_C7_BalustradeRun_')+'_'+tag,(cam,t,44),(600,440))

if __name__=='__main__':
    state=sys.argv[-1]
    only=set(os.environ.get('C7_03C_VIEWS','').split(','))-{''}
    if not only or any('stalls' in x for x in only):seats()
    if not only or any('cloak' in x for x in only):clothes()
    if not only or any('rail' in x or 'foyer' in x or x.startswith(('01','02')) for x in only):rails(('01','02'))
    if not only or any('court' in x or x.startswith('08') for x in only):rails(('08',))
