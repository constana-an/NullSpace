# 美术 brief：C7-01 第 7 章解谜道具第一批（2026-12-06）

> 流程见 `Blender_Asset_Pipeline.md`。玩法规则见 `Architecture/Ch7_Carry_Contract.md`。本单只做**模型**，不接玩法。
> 状态：已写，**未派出**。第 7 章关卡 JSON 还没有，所以第 1 步的机位暂时放在美术场景 `Level_C7_OperaReference` 里（§2），关卡做出来后再搬进正式房间复拍。

## 1. 目标

- 地图：`Tools/Blender/ch7/OperaReference`（场景 `Level_C7_OperaReference`，深夜的红金歌剧院）。整座剧院现在是一个由脚本生成的 FBX（1157 个网格），**没有一件独立部件**。这一批是第一批独立道具。
- 一句话：玩家一眼就认出"这件东西能拿"或"这台机器能操作"，而且它像是这座剧院里本来就有的，不是后加的游戏道具。
- 风格：沿用 OperaReference 的材质和色调（胡桃木、黄铜、红绒、深绿衬板、象牙色石膏），贴图可以复用 `Assets/_Project/Art/Chapter7/OperaReference/Textures/`。其中 7 张取自参考视频，已登记授权，见 `ThirdPartyLicenses/README.md`「C7 歌剧院参考视频取材」。
- 质量线：第 5 章 Boullée（`Documentation/ArtBible/img/ch5_bar/`）。

## 2. 机位（玩家眼高 1.6 m；暂放在 OperaReference 场景）

| 名字 | 位置 | 看什么 |
|---|---|---|
| `c7p_cloak` | 西廊衣帽间柜台前 1.5 m | 号牌、寄存格墙、服务铃，柜台成组 |
| `c7p_wing` | 右侧台入口 `RIGHT WING` 里 | 舞台监督台 + 拉绳栏 |
| `c7p_fly` | 侧台吊杆区仰视 | 吊杆和配重块的剪影 |
| `c7p_circle` | 上层楼座前沿 | 追光灯（以及色片插槽） |
| `c7p_store` | 景片周转室门口 | 景片车、周转木箱 |
| `c7p_hand_*` | 每件可拿道具一张手持图 + 一张查看图（镜头前 0.35 m） | 近看的质量 |

机位写成 `Tools/ArtShots/c7_01_props.json`。`art_shots.sh` 如果只认关卡场景，就先用 `unity command capture` + `script run` 摆机位截图，在 HANDOFF 里写明。

## 3. 范围

### 3.1 可拿道具（每件都要能单手拿、近看不穿帮）

| 件 | 尺寸约 | 要点 | 面数 ≤ |
|---|---|---|---|
| `SM_C7_Item_Tag` 寄存号牌 | 6 × 9 × 0.4 cm，带绳圈 | 黄铜或骨白牌面，编号区留空白（运行时写字） | 600 |
| `SM_C7_Item_Programme` 节目单 | A5，对折 | 纸面微弯，封面留空白区 | 400 |
| `SM_C7_Item_Score` 乐谱页 | 单张，略卷 | 五线谱用贴图，页码区留空白 | 300 |
| `SM_C7_Item_Mask` 道具面具 | 18 cm | 威尼斯式半脸、金边；做成一眼就是"道具组的东西" | 1500 |
| `SM_C7_Item_Sword` 道具剑 | 90 cm | 木剑涂银，护手做旧 | 1200 |
| `SM_C7_Item_Ticket` 戏票 | 7 × 15 cm | 带票根撕线，座位区留空白 | 200 |
| `SM_C7_Item_Gel` 色片 | 25 cm 方框 | 金属框 + 半透明彩片，颜色运行时换（材质槽 `Gel`） | 400 |
| `SM_C7_Item_Baton` 指挥棒 | 40 cm | 软木握把 + 白杆 | 300 |

每件的轴心放在底面中心，+Z 朝前，并给出手持姿态的建议值（写进 HANDOFF，lead 会把它填进 `CarryLooks.json`）。

### 3.2 接收道具的陈设（插槽外观；插槽交互由玩法生成，这里只做外观）

| 件 | 要点 |
|---|---|
| `SM_C7_LockerWall` 寄存格墙 | 5 格起步，可横向拼接；每格有小门（单独子网格 `_Door_<n>`，开、关两个姿态）和号牌钩 |
| `SM_C7_TicketGate` 检票口 | 黄铜小栏 + 投票口，票投进去后在玻璃后可见 |
| `SM_C7_ConductorDesk` 指挥台 | 替换乐池里现在的方台，有放指挥棒的托槽和谱架 |
| `SM_C7_PropTable` 道具桌 | 桌面画出物件轮廓，用贴图做 |

### 3.3 原地操作的大件（只做模型和活动部件，规则另立契约）

| 件 | 活动部件（单独子网格，轴心放在转轴 / 滑轨上） |
|---|---|
| `SM_C7_StageManagerDesk` 舞台监督台 | 3–5 根拉杆 `_Lever_<n>`、一排提示灯 `_Cue_<n>`（材质槽可以单独亮）、对讲话筒 |
| `SM_C7_PinRail` 拉绳栏 | 一排木栓，每根带绳 `_Line_<n>`（可上下 0.5 m） |
| ~~`SM_C7_FlyBar` 吊杆 + 配重~~ | 已由 dot 的 `Tools/Blender/ch7/OperaPuzzleKit`（`C7_02_MoonDrop` + `C7_03_FlyControl`）覆盖，本批不再做 |
| `SM_C7_FollowSpot` 追光灯 | 灯头 `_Head`（绕两轴转）、色片插口、三脚架 |
| `SM_C7_SceneryWagon` 景片车 | 外形按现有箱子的推动规格（方形底、无倾斜）；景片面可以换贴图 |

### 3.4 不做

墙体、楼板、包厢等建筑（留在大场景里），以及文字（一律留空白）。不改关卡 JSON、玩法代码和碰撞。

## 4. 约束

- 网格里不放字；可以亮的件（提示灯、插槽生效）用单独的材质槽，由运行时点亮（Unlit）。
- 红色只给可重连门。歌剧院本身满是红绒，所以道具上的"可交互"提示**不能靠红色**；可拿道具的辨识靠形状、黄铜高光和摆放位置。
- 预算：3.1 合计 ≤ 6000 面；3.2 每件 ≤ 4000；3.3 每件 ≤ 6000。整批 ≤ 8 个材质，尽量用一张 trim sheet。
- 源文件和生成脚本放 `Tools/Blender/ch7/props/`，可以用 `Blender -b --factory-startup --python-exit-code 1 -P build_*.py` 重新生成。

## 5. 交付与验收

- 第 1 步：灰盒代理件摆进 §2 机位，交三联图 → **停下等 lead 批准**。
- 第 2 步之后：`Blender_Asset_Pipeline.md` §4 第 4 步的四项自检（asset QA、`art_check.py`、碰撞指纹零差异、三联图），加上每件可拿道具的手持 / 查看图，写 HANDOFF.md。
- 通过标准：机位图和第 5 章参照放在一起不掉档；可拿道具在 0.35 m 的查看距离下边缘不锯齿、没有拉伸的 UV、没有悬空件。
