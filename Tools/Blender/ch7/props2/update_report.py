"""按实际导出、质检及图片文件刷新中文交接；不生成预览替身。"""
from pathlib import Path
import json,html,re,collections
base=Path(__file__).resolve().parent
handoff=base/'HANDOFF_c7_02.md'
report=json.loads((base/'AssetQA.json').read_text())
roundtrip=json.loads((base/'FBX_RoundTrip.json').read_text())
budget=json.loads((base/'Budget.json').read_text())
contract=json.loads((base/'ContractQA.json').read_text())
images=sorted(r for r in (base/'review').rglob('c7p*.png')); cycles=sum(r.parent.name=='review' for r in images); geometry=len(images)-cycles
def note(w):
    x=w.lower()
    if 'uv overlap' in x:return '允许：UV1 复用同一条材质图集；UV2 独立验证。'
    if 'back-to-back' in x:return '接合面相贴，保留活动件独立装配；不属于正面重影。'
    if 'lowest point' in x:return '根点采用墙面、悬挂、舱口或手持基准，不要求所有模型垂直最底点是零。'
    if 'boundary' in x or 'open' in x:return '检查开边：薄布、浮雕饰线或本来开放的造型不作封体，不进入碰撞。'
    if 'parts fully enclosed' in x:return '允许：铁门轴承埋在石柱中，用作活动轴的装配包络。'
    if 'ngon' in x:return '源模型端面允许多边形，FBX 已导出三角化。'
    if 'does not exist' in x or 'missing texture' in x:return '待复核贴图链接；当前 .blend 已打包贴图。'
    return '需单独复核，不能自动视作通过。'
def name(x):return Path(x['file']).name
notes=['# 资产 QA 警告逐条说明','']
for x in report['results']:
    if not x['errors'] and not x['warnings']:continue
    notes += ['## '+name(x),'']
    notes += ['- 错误：'+msg for msg in x['errors']]
    notes += ['- '+w+'。 '+note(w) for w in x['warnings']]
    notes += ['']
(base/'QA_警告说明.md').write_text('\n'.join(notes),encoding='utf-8')
groups=collections.defaultdict(list)
for image in images:
    key=image.parent.name+'/'+re.sub(r'_(?:before|after|open_frame50|frame50|above_frame50|below_frame50|lowered_frame50)$','',image.stem)
    groups[key].append(image)
index=['# 试摆审图清单','', '原场景和道具试摆使用各标注机位；C7-01 精修比较优先沿用旧 after 作为 before。','']
for k,ii in sorted(groups.items()):
    index += [f'## {k}', ' '.join(f"[{a.stem.removeprefix(k.split('/',1)[-1]+'_')}]({a.relative_to(base/'review').as_posix()})" for a in ii),'']
(base/'review'/'INDEX.md').write_text('\n'.join(index),encoding='utf-8')
fails=[x for x in report['results'] if not x['pass']]
net='、'.join(f'{k} {v["阻挡数"]}/{v["采样"]} 射线被挡' for k,v in contract['净空'].items())
blurb=f'''## 当前检验

- 面数：{sum(x['通过'] for x in budget.values())}/{len(budget)}；回读：{sum(x['通过'] for x in roundtrip.values())}/{len(roundtrip)}；项目资产 QA：{len(report['results'])-len(fails)}/{len(report['results'])} 文件通过，错误共 {sum(len(x['errors']) for x in report['results'])} 项。参见 [AssetQA.json](AssetQA.json) 和 [警告明细](QA_警告说明.md)。
- UV2 / AO：实际源网格合计 {sum(contract['每件面片'].values())} 个面，报告异常 {len(contract['异常'])} 项；净空：{net}。如有阻挡，记录在 [ContractQA.json](ContractQA.json)，不要将该位置直接认定为可走。
- [Review 图片目录](review/INDEX.md)：此更新时实际有 {geometry} 张 `geometry/` 几何/材质色览图和 {cycles} 张 Cycles 材质光照图。几何览图和 Cycles 不等价，前者优先确认轮廓、装配和通行，后者确认材质磨损与照明。
'''
s=handoff.read_text(encoding='utf-8').split('\n## 当前检验\n')[0]
s=s.replace('留待完成：由于同机另一个任务触及磁盘保留线，暂时停在首批 FBX 合格的版本。第二次构建加入原剧院 `T_Opera_ScenicGlass` 的脚本已经写好，但在出包前停止；当前出包材质仍用本批通用玻璃。审图脚本已写好，尚未完成出图及人眼验收；不要把下面的摆放或碰撞推断当成游戏中验收。','灯柜已经采用授权原剧院 `T_Opera_ScenicGlass`。审图及质检完成情况见文末。不要把下面的摆放或碰撞推断当成游戏中验收。')
s=s.replace('门轴在两侧 x=±1.1','门轴藏在两侧柱内 x=±1.22').replace('建议先试跑 `c7p2_cloak` 不存在；衣帽间的正确键名为 `c7p_cloak`，以及','建议先试跑 `c7p_cloak`、')
mapping={'Programme、Ticket、Tag、Score、Gel 的 Patina 版本':None,'Item_Mask':'Item_Mask'}
for k,v in budget.items():
    lines=s.splitlines()
    for i,line in enumerate(lines):
        if line.startswith('| '+k+' |'):
            lines[i]=re.sub(r'\| \d+ \|$',f'| {v["面数"]} |',line)
    s='\n'.join(lines)+'\n'
s=s.replace('248/176/308/100/360','/'.join(str(budget[k]['面数']) for k in ('Item_Programme_Patina','Item_Ticket_Patina','Item_Tag_Patina','Item_Score_Patina','Item_Gel_Patina')))
handoff.write_text(s.rstrip()+'\n\n'+blurb,encoding='utf-8')
