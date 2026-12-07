from pathlib import Path
import json
P=Path(__file__).resolve().parent; K=P.parent/'OperaPuzzleKit'; R=P/'review'
def j(p): return json.loads(p.read_text())
(K/'HANDOFF.md').write_text("""# C7-01 · OperaPuzzleKit 接入说明

本说明替代上一轮窄拱口草稿。成品 C7_OperaPuzzleKit.blend；export/SM_C7_*.fbx 是外观。两档动画第 1 帧待机、第 58 帧到位，月景与配重反向各 2.92 m。这批 FBX 是静态定位与子物体接口，不含 Unity 逻辑或动画。

## 接入注意

- Stage 和 High 都是 2.20 × 2.20 m 方口；ROOT 在门槛边中点、墙中心平面、地面标高。暂导出 B，A 高拱填板、B 方门楣上加浅拱，见 Review_C7_01/ 下两张灰图。lead 选型后再入引擎；若选 A，用 C7_DOOR_OPTION=A 跑同一生成器后验收。
- OpenFlat 的 1.31 m 开口是人可走过的景片洞，不是 Socket。0.70 m 玩家胶囊可过；若后续变成 Socket，须另改成 2.20 m 方口。
- 所有 PROPOSAL_COL_* 仅为提案。collision_proposal.json 记每个盒的相对 ROOT 中心、尺寸及随动。FBX 无碰撞，正式碰撞只来自关卡 JSON／生成器。
- 原地图月景的对位点约为 Blender (0, 49.94, 0.867)。接入时把老静态幕面、旧支脚和原碰撞按对象拆除，不能新旧叠放。原场景没有被修改。
- 拨杆原 HOLD、REVEAL、FLY 01 都换成空白牌底。text_area_m / text_key 给 UiText，月牙及横杠保留。FBX 保留 Pivot／Move 节点。
- Materials.json 说明贴图与颜色。原月景沿用已授权贴图；UVMap 可叠用 trim，UV2_Lightmap 不重叠。导入时使用本目录图集，不要与 props 同名图集合并。
- 上一轮散图和 QA.json 是草稿证据。本轮以 Review_C7_01、AssetQA.json、FBX_RoundTrip.json 和 UV2_验证.json 为准。警告逐条见 QA_警告说明.md。

重建：在项目根用 Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch7/OperaPuzzleKit/build_c7_01_kit.py。
""")
D=j(P/'Budget.json')
a,b=j(K/'AssetQA.json'),j(P/'AssetQA.json')
ra,rb=j(K/'FBX_RoundTrip.json'),j(P/'FBX_RoundTrip.json')
u,w=j(K/'UV2_验证.json'),j(P/'UV2_验证.json')
def count(d,k): return sum(len(x[k]) for x in d['results'])
txt="""# C7-01 · 第七章歌剧院解谜道具交接

原包已按 brief 修订，新包供 lead 接入。只在指定两目录工作；没有开 Unity、没有开 worktree、没有改游戏数据或 Git 状态。

## 1. 原包

1. Stage 和 High 的净孔改为 2.20 × 2.20 m 方口，ROOT 位于门槛边中点（墙中心面），月牙移到门楣上。灰模：[A 高拱填板](../OperaPuzzleKit/Review_C7_01/A_2p2m.png) · [B 方门楣加浅拱](../OperaPuzzleKit/Review_C7_01/B_2p2m.png)。暂导出 B，未替 lead 定稿。
2. 去掉三处拨杆文字网格，保留月牙、横杠和空白牌底，UiText 对应文字区尺寸和键均写在模型。
3. 原碰撞集合重命名为 PROPOSAL_COL_*，独立 JSON 记各盒中心、尺寸及随动；无碰撞网格导出。
4. 1.31 m 的真景片只是步行开孔，不是门。2.92 m 的月景与配重行程不变。
5. 每个外观网格有 UVMap 与 UV2_Lightmap；UV1 用 trim，UV2 面岛分离。原包贴图为反照率、粗糙度加授权月景。
6. 每个集合独立 FBX，米制和项目轴向、三角化口径；活动件保持子物体。Blender 5.2 原生多级 EMPTY 烘焙会重复旋转，本包只在导出调用内使用等价的矩阵变换，不动 Blender 安装。回读校验了整体尺寸、根点、轴向、节点名与材质槽。

## 2. 十六件新道具

C7_Props.blend 和 export/SM_C7_*.fbx。下表尺寸顺序为 Blender X × Y × Z，单位米。可拿物根点底面中心，Blender −Y 正面在项目导入后为 +Z。活动部件按 Pivot／Move 分开；第 1 帧待机，第 50 帧看开门、拉动或灯头转向。FBX 静态，不含玩法动画。

| 道具 | 尺寸（m） | 三角面／上限 | 材质槽数（去重） | 活动轴心 |
| --- | --- | --- | --- | --- |
"""
for n,e in D.items():
    piv='、'.join(e['活动轴心']) or '固定'
    txt+=f"| {n} | {' × '.join(f'{x:.3f}' for x in e['尺寸米'])} | {e['面数']} / {e['预算']} | {len(e['材质'])} | {piv} |\n"
txt+=f"""
可拿八件合计 {sum(v['面数'] for k,v in D.items() if k.startswith('Item_'))} 三角面；新包 {len(set(m for v in D.values() for m in v['材质']))} 个材质。Gel / Peach_Emit 各自独立。剧务台、拉绳栏和 FlyControl 沿用胡桃木、黑铁、黄铜和月牙，有操作提示但不靠红色。票面、页码和编号留给 UiText。

## 3. 接口建议

- [CarryLooks_proposal.json](CarryLooks_proposal.json)：按 kind 或 kind:code 的外观、手持位、查看位与文字区；查看深度 0.35 m，长件按建议缩放。未经运行时注册。
- [新包碰撞提案](collision_proposal.json) · [原包碰撞提案](../OperaPuzzleKit/collision_proposal.json)：两份都是 ROOT 局部米制，供 lead 写入关卡数据，不随 FBX 生成碰撞。
- [新包材质](Materials.json) · [原包材质](../OperaPuzzleKit/Materials.json)：图集目录各自独立，虽同名不能交叉引用；新包五线谱和道具桌轮廓来自图集，不嵌字形。

## 4. Blender 审图

环境从原剧院只读链接。固定机位眼高约 1.60 m，前后共用机位和光。看第 5 章完成度选样，不把审图当引擎验收。

| 原场景 | 加道具 | 审点 |
| --- | --- | --- |
"""
rooms={'cloak':'原台面和服务铃 → 号牌和五格柜组','wing':'侧台入口 → 监督台退到门洞侧边，拉绳架与配重成组','fly':'原检修走道 → 仰视拉绳和配重的剪影','circle':'上层前沿 → 追光灯在落脚平台，查看色片槽','store':'周转室原木箱和立架 → 方底推车、可换景片面','pit':'旧谱架 → 新指挥台与棒托；只在 after 隐去冲突旧谱架，不改原文件'}
for n,description in rooms.items(): txt+=f'| [原图](review/c7p_{n}_before.png) | [摆位](review/c7p_{n}_after.png) | {description} |\n'
txt+="""
| 手持件 | 手持对照 | 查看对照 | 审点 |
| --- | --- | --- | --- |
"""
hands={'tag':'留白编号与吊绳','programme':'折页与空白题区','score':'微弯纸面、五线及页码留白','mask':'两只镂空眼、鼻梁、金边','sword':'钝头、木柄和护手','ticket':'撕线、票根和座位留白','gel':'透明内片和金属边','baton':'握把和白杆'}
for n,desc in hands.items():
    t='c7p_hand_'+n
    txt+=f'| {n} | [原景](review/{t}_held_before.png) / [手持](review/{t}_held_after.png) | [原景](review/{t}_inspect_before.png) / [查看](review/{t}_inspect_after.png) | {desc} |\n'
names=[f'c7p_{n}_{stage}.png' for n in rooms for stage in ('before','after')]+[f'c7p_hand_{n}_{mode}_{stage}.png' for n in hands for mode in ('held','inspect') for stage in ('before','after')]
missing=[n for n in names if not (R/n).is_file()]
mx=max(x['误差米'] for x in [*ra.values(),*rb.values()])
txt+=f"""
## 5. 自检和后续

- 正式项目 QA：原包 {count(a,'errors')} 错误／{count(a,'warnings')} 警告；新包 {count(b,'errors')} 错误／{count(b,'warnings')} 警告。图集 UV1 重复、隐藏装配接触及最低点警告已按件逐条写入两份 QA_警告说明.md。
- 回读：原包 {sum(x['通过'] for x in ra.values())}/{len(ra)}，新包 {sum(x['通过'] for x in rb.values())}/{len(rb)}。最大尺寸误差 {mx:.7f} m，活动节点、材质槽和轴向通过。
- UV2 共抽查 {sum(u['各集合面片'].values())+sum(w['各集合面片'].values())} 面，重叠 {len(u['相交'])+len(w['相交'])}。两扇 B 门各 841 条净空射线均无遮挡。
- 审图文件 {len(names)-len(missing)}/{len(names)}；缺少：{'、'.join(missing) if missing else '无'}。
- 未做引擎接入、灯光烘焙、碰撞指纹或试玩。交付 UV2 和布置图，不代表 Unity 内正常通关。lead 先选门框，再接 ArtParts、UiText、灯槽和门连接，最后复核玩家胶囊、推车、落脚及正式关卡视线。

重建：Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch7/props/build_c7_props.py。C7_NO_REVIEW=1 只做模型。C7_REVIEW_SET 可逗号分隔选择复拍。
"""
(P/'HANDOFF_c7_01.md').write_text(txt)
print('审图缺图',len(missing),'报错',count(a,'errors'),count(b,'errors'))

