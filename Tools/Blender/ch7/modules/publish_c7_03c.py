"""在审图签核后，发布经 Blender 回读的明确白名单文件。"""
import hashlib
import json
import os
import re
import shutil
import sys
from pathlib import Path

D=Path(__file__).resolve().parent
W=D/'.03c'
read=lambda p:json.loads(p.read_text())
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()

def put(source,target):
    temp=target.with_name(target.name+'.03c-tmp')
    shutil.copy2(source,temp)
    os.replace(temp,target)

def main():
    assert (W/'qa_done').exists(),'Blender QA 未完成'
    assert (W/'render_done').exists() and (W/'visual_approved').exists(),'需要先查完同机位审图'
    assert (W/'HANDOFF_c7_03c.md').is_file(),'还没有中文交接'
    q=read(W/'AssetQA_03c.json')
    assert q['pass'] and len(q['results'])==47,q
    fb=read(W/'FBX_RoundTrip_03c.json')
    qa=read(W/'Interfaces_UV2_AO_03c.json')
    names={k+'.fbx' for k in fb}
    assert len(fb)==46 and set(qa)==set(fb)
    assert all(v['通过'] for v in fb.values())
    assert all(v['原接口一致'] and all(d['通过'] for d in v['网格']) for v in qa.values())
    new=read(W/'RailRuns_03c.json')
    renders={p.name:p.stat().st_size for p in (D/'review').glob('*_03c.jpg')}
    for n in ('c7m_stalls','c7m_stalls_stage','c7m_stalls_rear_close','c7m_cloak','c7m_cloak_hem',
              'c7m_foyer','c7m_landing_rail','c7m_court_steps')+tuple(
                n.removeprefix('SM_C7_BalustradeRun_')+'_'+k for n,v in new.items()
                for k in (('start','end','turn') if len(v['路径米'])>2 else ('start','end'))):
        assert all(renders.get(f'{n}_{phase}_03c.jpg',0)>2000 for phase in ('before','after')), n
    assert sha(D/'C7_Modules.blend')==sha(W/'Before.blend'),'共享源文件在任务期间变了，请勿覆盖'
    old={l.split('  ')[1].removeprefix('export/'):l.split('  ')[0]
         for l in (W/'baseline.sha256').read_text().splitlines()}
    assert {p.name:sha(p) for p in (D/'export').glob('*.fbx')}==old,'共享 FBX 在任务期间变了，请勿覆盖'
    assert sha(D/'placements.json')==sha(W/'placements.before.json'),'共享摆位在任务期间变了，请勿覆盖'
    p=D/'placements.json'
    raw=p.read_text().rstrip()
    assert '栏杆整段' not in read(p) and raw.endswith('}')
    placed=raw[:-1].rstrip()+',\n  "栏杆整段": '+json.dumps(new,ensure_ascii=False,indent=2).replace('\n','\n  ')+'\n}\n'
    current=read(p)
    result=json.loads(placed); assert result.pop('栏杆整段')==new and result==current
    (W/'placements.publish.json').write_text(placed)
    for n in names:
        put(W/'export'/n,D/'export'/n)
    for n in ('T_C7M_StallVelvet','T_C7M_StallVelvet_Roughness'):
        put(W/'Textures'/(n+'.png'),D/'Textures'/(n+'.png'))
    put(W/'After.blend',D/'C7_Modules.blend')
    put(W/'placements.publish.json',p)
    for n in ('FBX_RoundTrip_03c.json','AssetQA_03c.json','Interfaces_UV2_AO_03c.json','CoatDiagnosis_03c.json',
              'HANDOFF_c7_03c.md'):
        put(W/n,D/n)
    untouched={n:h for n,h in old.items() if n not in names}
    assert all(sha(D/'export'/n)==h for n,h in untouched.items())
    assert all(sha(D/'export'/n)==sha(W/'export'/n) for n in names)
    (D/'SHA256_03c.json').write_text(json.dumps({'未列FBX哈希一致':untouched,
            '本轮FBX哈希':{n:sha(D/'export'/n) for n in sorted(names)}},ensure_ascii=False,indent=2)+'\n')
    (W/'delivered').touch()
    print(f'已发布：{len(names)} 个 FBX；其余 {len(untouched)} 个逐件哈希一致。')

if __name__=='__main__':
    main()
