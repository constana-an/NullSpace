from pathlib import Path
import bpy,sys,json,math
from mathutils import Vector
P=Path.cwd()
sys.path.insert(0,str(Path.home()/'.codex/plugins/cache/blender-agent-skills/blender-agent-skills/1.4.2/skills/blender-asset-qa/scripts'))
import qa_check
rows={}
for path in sorted(P.glob('C7QD2_*.blend')):
    bpy.ops.wm.open_mainfile(filepath=str(path));o=bpy.context.scene.objects[0]
    name=o.name
    def inspect(o):
        bpy.context.view_layer.update()
        me=o.data; assert len(me.uv_layers)==2
        uv=me.uv_layers['UV2_Lightmap'];n=math.ceil(math.sqrt(len(me.polygons)))
        occupied=set(); ao=me.color_attributes.get('BakedAO')
        assert ao and len(ao.data)==len(me.loops)
        for f in me.polygons:
            us=[uv.data[i].uv.copy() for i in f.loop_indices]
            assert len(us)==3
            assert all(0<u.x<1 and 0<u.y<1 for u in us)
            cells={(int(u.x*n),int(u.y*n)) for u in us}
            assert len(cells)==1
            cell=cells.pop();assert cell not in occupied;occupied.add(cell)
            assert abs((us[1]-us[0]).cross(us[2]-us[0]))>1e-9
        assert all(m.node_tree and any(n.type=='TEX_IMAGE' and n.image for n in m.node_tree.nodes) for m in me.materials)
        qr=qa_check.run(objects=[o.name],profile='game')
        return dict(tris=len(me.polygons),size=[round(x,5) for x in o.dimensions],
                    uv2_islands=len(occupied),ao_min=round(min(a.color[0] for a in ao.data),3),
                    slots=[m.name for m in me.materials],warnings=qr['warnings'],errors=qr['errors'],
                    floating=qr['floating'],enclosed=qr['enclosed'])
    src=inspect(o)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(P/'export'/f'{name}.fbx'))
    o=bpy.context.scene.objects[0]
    assert len(bpy.context.scene.objects)==1 and o.name==name
    dst=inspect(o)
    assert src['size']==[dst['size'][0],dst['size'][2],dst['size'][1]] and src['tris']==dst['tris'] and src['slots']==dst['slots'],(src,dst)
    rows[name]={'source':src,'fbx':dst}
    print('RESULT',name,json.dumps(dst),flush=True)
(P/'AssetQA.json').write_text(json.dumps(rows,indent=2)+'\n')
sys.exit(int(any(q['source']['errors'] or q['fbx']['errors'] or q['source']['floating'] or q['fbx']['floating'] for q in rows.values())))

