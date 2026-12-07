"""制作三联审图、中文交接和白名单发布。"""
import hashlib,json,os,shutil,sys,zipfile
from pathlib import Path
from PIL import Image,ImageDraw
D=Path(__file__).resolve().parent
W=D/'.03d'
P='SM_C7_BalustradeRun_'
read=lambda p:json.loads(p.read_text())
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()

def manifest():
    rs=read(D/'placements.json')['栏杆整段']
    overview=['c7m_foyer','c7m_landing_rail','c7m_court_steps']
    detail={n.removeprefix(P):('start','end')+ (('turn',) if len(v['路径米'])>2 else ()) for n,v in rs.items()}
    return rs,overview,detail

def compose(names,tag,phases,at):
    img=Image.new('RGB',(470*len(phases),330*len(names)),(27,25,24))
    pen=ImageDraw.Draw(img)
    for row,n in enumerate(names):
        for j,phase in enumerate(phases):
            with Image.open(D/'review'/f'{n}_{phase}_03d.jpg') as im:
                im.load(); im.thumbnail((455,298))
                img.paste(im,(j*470+(470-im.width)//2,row*330+23))
            pen.text((j*470+8,row*330+5),n+' | '+phase.upper(),fill='white')
    img.save(at/f'{tag}_03d.jpg',quality=92)

def prepare():
    _,overview,detail=manifest()
    names=overview+[n+'_'+p for n,parts in detail.items() for p in parts]
    for n in names:
        shutil.copy2(D/'review'/f'{n}_after_03c.jpg',D/'review'/f'{n}_before_03d.jpg')
    for n in overview:
        compose([n],n+'_compare',('reference','before','after'),D/'review')
    for i in range(0,len(names),5):
        compose(names[i:i+5],f'audit_{i//5+1:02d}',('before','after'),W)
    print('审图',len(names),'组前/后，3 张原版参照，3 张三联',flush=True)

def atomic(src,dest):
    tmp=dest.with_name(dest.name+'.03d-transfer')
    shutil.copy2(src,tmp);os.replace(tmp,dest)

def publish():
    assert all((W/name).is_file() for name in ('qa_done','visual_approved','final_render_done'))
    conn=read(W/'Connectivity_03d.json')
    assert len(conn)==24 and all(d['根矩阵与03c一致'] and d['扶手网格连续闭合'] for d in conn.values())
    qa=read(W/'AssetQA_03d.json')
    assert qa['pass'] and len(qa['results'])==25
    rt=read(W/'FBX_RoundTrip_03d.json')
    uv=read(W/'Interfaces_UV2_AO_03d.json')
    assert len(rt)==24 and len(uv)==24 and all(x['通过'] for x in rt.values()) and all(x['通过'] for x in uv.values())
    src=read(W/'ReferenceUV_03d.json')
    rs,overview,detail=manifest()
    assert len(src)==42 and set(src)=={m for v in rs.values() for m in v['旧渲染器']}
    expected={f"{k}_LOD{v}.fbx" for k in rs for v in (0,1)}
    old={p.removeprefix('export/'):h for h,p in (z.split('  ') for z in (W/'baseline.sha256').read_text().splitlines())}
    assert sha(D/'C7_Modules.blend')==sha(W/'Before.blend'),'共享 Blender 源已更新，暂停覆盖'
    assert sha(D/'placements.json')==(W/'placements.sha256').read_text().split()[0],'摆位表在别处更新'
    for p,h in old.items():
        assert sha(D/'export'/p)==h,f'共享 FBX 在别处变更: {p}'
    assert {p.name for p in (W/'export').glob('*.fbx')}==expected
    names=overview+[n+'_'+p for n,parts in detail.items() for p in parts]
    for n in names:
        for phase in ('before','after')+(('reference','compare') if n in overview else ()):
            with Image.open(D/'review'/f'{n}_{phase}_03d.jpg') as im:im.verify()
    budget=read(W/'Budgets_03d.json')
    assert all(b['0']['三角面']<=1.5*b['0']['03c'] for b in budget.values())
    tables=[
        '# C7-03d · 整段栏杆饰面与比例交接',
        '',
        '只修改 12 条连续栏杆（两档 LOD，共 24 个 FBX）和 Blender 栏杆源零件。没有运行 Unity，没有用 Git，也没有修改 placements.json、Materials.json、原剧院、碰撞、其他道具或其他 FBX。文件名、世界原点 ROOT、旋转和缩放、原路径及原渲染器清单保持不变。',
        '',
        '## 原饰面与规格',
        '',
        '| 区 | 还原的原材质后缀（槽前缀均为 M_C7R_） | 扶手宽／中心高 | 宝瓶柱最大直径与原件 | 端柱对照 |',
        '|---|---|---:|---|---|',
        '| 01 大楼梯 | 扶手 Wood、底／宝瓶柱 Ivory、饰边 Gold、石端柱 StairStone、箍 Brass | 0.172 m／1.026 m | 新旧 0.158 m；沿原约 0.32 m 采样节奏 | 原石柱最大直径 0.442 m；新版沿同剖面，箍最大直径 0.354 m、顶标高 1.021 m |',
        '| 02 平台 | 扶手／端头 LandingGilt、底／宝瓶柱 LandingPlaster、柱座 LandingLimestone、方墩 LandingMarble（仅 OuterNear/Far） | 0.190 m／1.010 m | 新旧 0.164 m；柱座 0.178 m | 0.29 × 0.34 × 0.89 m 石质方墩，恢复倒角和 Ø0.17 m 金球；原同区 Gilt 小端头另留 |',
        '| 08 侧院 | 扶手 ScenicIron、底／宝瓶柱 Ivory、饰边 Gold | 0.210 m／1.000 m | 新旧 0.158 m；两条 L 形连续斜接 | 原路径无石端柱；原墙接头和台阶开口保留 |',
        '',
        '原剧院世界坐标 UV 投影：木顺纹 1.27/0.34（顶面 1.40/0.25），平台饰面为 1.18 重复／米，其他材料 0.37 重复／米。已读回两份原 FBX，42 个旧渲染器名称全部匹配。UV2 按三角形布局，不复制重叠的 UV1；AO 写顶点色红通道。',
        '',
        '## 每段面数、材质槽和对照',
        '',
        '| Run | LOD0（旧版） | LOD1（旧版） | LOD0 上限比例 | 使用的原材质槽 | 局部审图 |',
        '|---|---:|---:|---:|---|---|'
    ]
    for k,j in budget.items():
        n=k.removeprefix(P); a=j['0']; b=j['1']
        shots=' · '.join('[%s 前](review/%s_%s_before_03d.jpg)／[后](review/%s_%s_after_03d.jpg)'%(l,n,l,n,l) for l in detail[n])
        m='、'.join(x.removeprefix('M_C7R_') for x in a['材质槽'])
        tables.append(f"| {n} | {a['三角面']:,}（{a['03c']:,}） | {b['三角面']:,}（{b['03c']:,}） | {a['三角面']/a['03c']:.1%} | {m} | {shots} |")
    tables+=['','## 同机位三联（原剧院 → 03c → 03d）','']
    for name,title in zip(overview,('大楼梯','平台','侧院台阶')):
        tables.append(f'- [{title}](review/{name}_compare_03d.jpg)')
    tables+=['','改前复用 03c 实际整段 Blender 渲染，不用旧短件拼装图；03d 和原剧院参照使用同一套 T_Opera 贴图与颜色。未做 Unity 实装。','',
        '## 自检','',
        f'- 24 个 FBX 及 Blender 源的正式资产 QA 共 {len(qa["results"])} 项，错误 0；通过 FBX 回读、原点／轴向、尺寸、材质槽、UV2 和 AO。面数明细与原件 UV 回读见同目录 JSON。',
        '- 每个成品回读后与 03c 比较 ROOT 矩阵完全相同；扶手是经过原路径各截面的闭合连通网格。资产离地提示来自世界坐标；部分原演出材质贴图由 Unity 按 M_C7R_ 槽合入，UV1 叠放不用于烘焙。',
        f'- {len(old)-len(expected)} 个未列 FBX 的 SHA-256 逐件一致；摆位文件也与基线哈希相同。',
        f'- 原有独立路径与通行开口不强行互接；交付 {len(names)} 组前后图、三张原剧院参照及三组总览三联。','']
    (W/'HANDOFF_c7_03d.md').write_text('\n'.join(tables))
    for n in sorted(expected):atomic(W/'export'/n,D/'export'/n)
    atomic(W/'After.blend',D/'C7_Modules.blend')
    payload=['Budgets_03d.json','Materials_03d_Reference.json','ReferenceUV_03d.json','AssetQA_03d.json','FBX_RoundTrip_03d.json','Interfaces_UV2_AO_03d.json','Connectivity_03d.json','HANDOFF_c7_03d.md']
    for n in payload:atomic(W/n,D/n)
    untouched={n:h for n,h in old.items() if n not in expected}
    assert all(sha(D/'export'/p)==h for p,h in untouched.items())
    (D/'SHA256_03d.json').write_text(json.dumps({'未修改的FBX':untouched,
          '栏杆FBX':{p:sha(D/'export'/p) for p in sorted(expected)},'placements.json':sha(D/'placements.json')},
          ensure_ascii=False,indent=2)+'\n')
    with zipfile.ZipFile(D/'review'/'C7_03d_Review.zip','w',zipfile.ZIP_DEFLATED) as z:
        for n in payload+['SHA256_03d.json']:z.write(D/n,n)
        for f in sorted((D/'review').glob('*_03d.jpg')):z.write(f,'review/'+f.name)
    (W/'delivered').touch()
    print('已交付',len(expected),'个 FBX；未改',len(untouched),'个。')
if __name__=='__main__':{'prepare':prepare,'publish':publish}[sys.argv[-1]]()
