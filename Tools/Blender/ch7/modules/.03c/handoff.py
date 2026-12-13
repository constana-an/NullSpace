import json
from pathlib import Path
W=Path('.03c')
read=lambda n:json.loads((W/n).read_text())
r=read('FBX_RoundTrip_03c.json')
rails=read('RailRuns_03c.json')
text=['''# C7-03c · 歌剧院三处 Blender 返修

这轮只改池座、挂衣和 01／02／08 区栏杆。包厢栏板、原剧院地图和碰撞不动。不运行 Unity，也不提交；由 lead 用接入流程复查。

## 1. 池座椅背红绒

单椅和双椅的背面改成连成一块的红绒软包，周边留约 2.5 cm 胡桃木边和原胡桃木扶手、铸铁侧板。原上沿铜牌保留在软包上。(不加几何文字。)
`T_C7M_StallVelvet` 沿用原名；纤维明暗、压边和铜牌处压痕写入 BaseColor，粗糙度仍独立，不靠 Sheen。前后审图均把 AO 顶点色乘进颜色，关闭椅背 Sheen；不是 Unity 实机。

见池座进场 [改前](review/c7m_stalls_before_03c.jpg)｜[改后](review/c7m_stalls_after_03c.jpg)，舞台回望 [改前](review/c7m_stalls_stage_before_03c.jpg)｜[改后](review/c7m_stalls_stage_after_03c.jpg)，铜牌和木边 [改前](review/c7m_stalls_rear_close_before_03c.jpg)｜[改后](review/c7m_stalls_rear_close_after_03c.jpg)。
'''.replace('\\(','').replace('\\)',''),
'| 资产 | LOD0 / LOD1 三角面 |\n| --- | ---: |']
for k in ('StallSeat','StallSeat_Double'):
    a,b=[r[f'SM_C7_{k}_LOD{lod}']['源']['triangles'] for lod in (0,1)]
    text.append(f'| {k} | {a:,} / {b:,} |')
text+=['''
四个 FBX 名、材质槽、ROOT 以及 `Seat_1_Pivot`／双椅 `Seat_2_Pivot` 的父节点和轴心均不变；两种 LOD 均未超过 1,200 面。

## 2. 挂衣下摆

三个原因叠在一起。原衣摆里折没有共用深色布：披风落在图集蓝色区 (1,1)，大衣落在 (3,2) 的 Cork 位置，礼服落在 (3,0) 的 Boxwood 位置，浅色／偏冷的回折靠边可见。原衣摆使用 5 次和 3 次波形，LOD1 只有 12 个环点，边线把高频褶读成锯齿。实际导出源中，样本的里折 AO 高到 1.0（参见[逐件诊断](CoatDiagnosis_03c.json)）；顶点色几乎没有给内折压暗。确证的是 Blender/FBX 内的几何、UV 与 AO，Unity 最终显示仍由 lead 复查。

改后用低幅连续起伏，内折加深到 29 mm，并把里衬 UV 移到深色图块内部，保留原槽名。内折 AO 上限 .24，外沿交界上限 .54。审图仍按原表每实例 sRGB × Fabric 基础色贴图和原歪斜角；9 件 × 2 LOD 原名、ROOT、`Fabric` 槽和变体数据全部保留。

- 衣帽间 [改前](review/c7m_cloak_before_03c.jpg)｜[改后](review/c7m_cloak_after_03c.jpg)
- 下摆近景 [改前](review/c7m_cloak_hem_before_03c.jpg)｜[改后](review/c7m_cloak_hem_after_03c.jpg)

| 款式 | A / 原名副本 LOD0, LOD1 | B LOD0, LOD1 |
| --- | ---: | ---: |''']
for k in ('Overcoat','Cloak','Dress'):
    vals=lambda v:', '.join(f"{r[f'SM_C7_HangingCoat_{k}_{v}_LOD{i}']['源']['triangles']:,}" for i in (0,1))
    text.append(f'| {k} | {vals("A")} | {vals("B")} |')
text+=['''
## 3. 栏杆沿原路径整段交付

每条扶手从第一截面到最后一截面是一张连续网格：使用同一顶点环跨过转弯和坡道，侧院两个 L 形转角用共享斜接截面。LOD1 简化边截面和车削柱，不减掉实际控制路径，不再靠 Unity 缩放多个直段。12 条 × 2 档，使用 Blender 世界坐标，米制，ROOT = 原点／无旋转／缩放 1。

`placements.json` **唯一新增顶层字段** `栏杆整段`，每条有 `LOD`（文件、三角面）、`区`、`旧渲染器`、`路径米` 和 ROOT 变换。现有字段和直段条目完全不动。lead 使用整段时忽略相同区域的旧 `Balustrade_*` 模块，把各条 `旧渲染器` 求并集后仅隐藏渲染器、不删节点或碰撞。某些原渲染器合并了数段栏杆，因此对应多条新整段。01 和 08 的条目核对主剧院 FBX，02 逐项核对 Landings FBX。地下正面及包厢（04）没有加入替换。

- 前厅 [改前](review/c7m_foyer_before_03c.jpg)｜[改后](review/c7m_foyer_after_03c.jpg)
- 平台 [改前](review/c7m_landing_rail_before_03c.jpg)｜[改后](review/c7m_landing_rail_after_03c.jpg)
- 侧院台阶 [改前](review/c7m_court_steps_before_03c.jpg)｜[改后](review/c7m_court_steps_after_03c.jpg)
- 栏杆改前以旧位置表重现直段缩放，不把 Blender 图冒称 Unity 截图。

| 整段（省略 `SM_C7_BalustradeRun_` 和 `_LOD0/1.fbx`） | LOD0 / LOD1 | 近景前后 |
| --- | ---: | --- |''']
for n,data in rails.items():
    k=n.removeprefix('SM_C7_BalustradeRun_')
    pairs=[]
    for label,phase in [('起点','start'),('终点','end')]+([('转弯','turn')] if len(data['路径米'])>2 else []):
        pairs.append(f'{label} [前](review/{k}_{phase}_before_03c.jpg) / [后](review/{k}_{phase}_after_03c.jpg)')
    txt=' · '.join(pairs)
    a,b=[j['三角面'] for j in data['LOD']]
    text.append(f'| {k} | {a:,} / {b:,} | {txt} |')
text+=['\n整段 FBX 与原渲染器名逐项映射（同名原渲染器只隐藏一次）：\n']
for n,data in rails.items():
    txt='、'.join('`'+x+'`' for x in data['旧渲染器'])
    text.append(f'- **{n}**：{txt}')
text+=['''
## 自检与交接

- [正式资产 QA](AssetQA_03c.json) 检查 46 个 FBX 和 Blender 源；[FBX 回读](FBX_RoundTrip_03c.json) 核对轴向、尺寸、三角面数和槽；[逐件接口、UV2 与 AO](Interfaces_UV2_AO_03c.json) 核对原节点矩阵以及回读 UV2 的越界、重叠、退化和 AO 顶点色。UV1 的 trim / 面料复用预期重叠，不将其作为烘焙 UV。
- 挂衣的负最低点来自挂钩 ROOT；02 区栏杆的世界最低点约 3.2 m 为平台标高；部分池座 LOD1 离地 4 cm 为原简化结构座脚。装配件隐藏的背对背面保留，详见 QA。没有导出碰撞网格或改动原防跌落碰撞。
- [SHA-256](SHA256_03c.json) 核对本轮范围外的原模块 FBX，逐个相同。出图只来自 Blender 的只读剧院链接；源模型为 `C7_Modules.blend`。
''']
(W/'HANDOFF_c7_03c.md').write_text('\n'.join(text))
