import bpy, json, os, sys
from pathlib import Path
p=Path(bpy.data.filepath).parent
skill=Path(os.environ['HOME'])/'.codex/plugins/cache/blender-agent-skills/blender-agent-skills/1.4.2/skills/blender-asset-qa/scripts'
sys.path.insert(0,str(skill))
import qa_check
report={}
bpy.context.scene.frame_set(1)
for c in bpy.data.collections:
    if c.name.startswith('C7_') and c.name.endswith('_VIS'):
        names=[o.name for o in c.objects if o.type=='MESH']
        r=qa_check.run(objects=names,profile='game',eps=.0003,tol=.03,uv=True)
        print(c.name,r.keys(),r.get('errors'),flush=True)
        report[c.name]=r
(p/'MeshQA.json').write_text(json.dumps(report,indent=2,default=str)+'\n')
