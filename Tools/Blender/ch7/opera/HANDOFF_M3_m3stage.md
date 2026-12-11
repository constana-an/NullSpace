# 第七章 M3 舞台与乐池移交

**舞台 `Room_STAGE`。** 台口内侧沿用 M2 池座的石拱、青釉竖带和暗金收边。两侧拱脚都在世界 X＝±5.88 m，拱脚标高相差 0.017 m。池座经乐池门到舞台，三间房沿用关卡墙和洞口。暖主光落在舞台橡木板上，包厢和吊杆桥方向的冷光勾出横桥、吊杆网和蓝灰天幕。左右固定侧幕用深牛血红和暗色亚麻。台左木工台留了布卷、绑扎线轴和木楔，台右木箱上放着叠布和绳盘。三件升降幕景落位处铺齐平的橡木台板。

**乐池 `Room_PIT`。** 胡桃木覆面保留原平台、十级踏步和指挥台的标高。青釉线脚、金属栏杆和米色石墙接上池座台沿。暖光扫过谱架、座椅和西端矮凳，从池座门来的暖反光沿踏步落下，井道内用偏冷的反光。谱架上只留翻开的空白谱页，矮凳上叠着布和散页。升降井沿行程向外退让，升降台升到顶时与舞台门槛相差 0.001 m。

| 房间 | 三角面 / 上限 | 材质槽 | 光照图集 / 密度 | 曝光 |
| --- | ---: | ---: | --- | ---: |
| STAGE | 48,356 / 600,000 | 17 | 4096² / 42.2 texels/m | 1.00 |
| PIT | 17,724 / 250,000 | 15 | 2048² / 39.3 texels/m | 1.00 |

台板、胡桃木、石墙和帘布走米制 UV0，木纹约 1.0 m 重复，石面和布面约 1.2 m 重复。可见压边做了倒角。Blender 5.2.3 LTS 在本 worktree 重编舞台，复跑返回 `FRESH`。乐池沿用上轮产物，`ohash` 与清单一致。 [预算、哈希和贴图](m3stage_budget.json)

## 验收

- **活动件。** 按 lead 修正的规则，`GrandCurtain`、`Fly_MoonL` 和 `Fly_MoonR` 在 stop 0 由台板支撑，底面接触免留净空。整个行程的前后左右及上方各留 0.10 m。用 Blender 重导入两间 Shell，按运行时的底边定位、所有 stops 和现有外观件外沿复测，净空范围内的相交三角面为 0。舞台内 `GrandCurtain` 最小余量 ≥1.0 m，`Fly_MoonL` 和 `Fly_MoonR` 各 0.104 m。乐池 `PitLift` 最小余量 0.10249 m。本线网格也避开相邻房间的 `PromptRoll` 和 `WinchCover`。经检查的插槽外形和追光灯头无穿插。`Spot_13` 的徽记、落地、月牙方向，以及 `Spot_Wing` 的徽记方向均通过舞台壳。 [行程、插槽与追光](m3stage_clearance.json)
- **AssetQA。** 两房的歌剧院角色 ERROR 均为 0。通用门禁的浮空项为定位轴标。UV0 重叠用于重复铺贴，板底低于地板原点。舞台少量重复顶点来自分段封口，背贴面位于墙、板、柱头和五金接合处。已检查随机着色、内外线框和室内渲染。 [AssetQA](m3stage_asset_qa.json)
- **站立面。** 按 lead 修正的规则填平三条槽。舞台通过，台板 3,832 个采样点全部命中，最大偏差 0.029 m，符合 0.03 m 容差。三件幕景在最低位的落位范围共复测 2,154 点，均与橡木台板齐平。乐池通过，最大偏差 0.027 m。 [站立面](m3stage_walkable.json) · [落位复测](m3stage_clearance.json)
- **门窗。** 两房的门窗射线全部畅通。池座到乐池、乐池到舞台的两对门各另查 25 条射线。舞台东窗到 13 号包厢的 25 条跨壳射线均畅通。舞台西窗与吊杆桥窗的轴线、尺寸和窗台标高一致。 [门窗与台口对齐](m3stage_alignment.json)
- **LightUV。** 两房的 LightUV 重叠、零面积、越界和清单缺图均为 0，EXR 像素均为有限值。 [LightUV](m3stage_light_uv.json)

## 看样

舞台 4 个机位，乐池 2 个机位。站在高处的机位从对应踏步或平台顶面起算 1.6 m。Blender 重导入 FBX 和 Light.exr 后按竖直 60°、1600 × 900 出图。池座台口对照左侧是用户已认可的 M2 引擎图，右侧是从舞台回看台口的 Blender 图。运行时幕景、灯具、门框、门膜和感应器以 Unity 装配为准。

- [灰模构图](../../../../Screenshots/c7_m3_m3stage/blockout)
- [Blender 原图与第五章对照](../../../../Screenshots/c7_m3_m3stage/blender) · [台口两侧](../../../../Screenshots/c7_m3_m3stage/blender/stage_house_proscenium_compare.jpg)
- [机位清单](../../../ArtShots/c7_m3_m3stage.json)

## Unity 装配

- 清单由现有逻辑隐藏 `Fixture_MoonStand`、`Fixture_PitLanding`、`Fixture_PitStair_01` 至 `Fixture_PitStair_10`、`Fixture_Podium` 的灰盒网格。舞台与乐池的墙、台板和顶棚按现有 `Opera_v1` 规则接管。
- `Painted door proscenium`、`ConcealPanel_Socket_STAGE_Paint/Painted scenery flat`、`CueDoorHint_Socket_STAGE_Paint` 及感应器由当前流程继续装配。编译壳给画门、斜提示线和景片底部让了空间。额外需要关闭的运行时渲染器无。
- 引擎内三联图、画门 GO 前后及重采门膜由 lead 负责。

## 素材许可

本轮没有下载外部素材。舞台台板从已登记的 M1b 木纹改出，用于刻画窄板、错缝和磨损。2K 亚麻从项目参考布纹补出纤维与光滑度变化。石材、丝绒、青釉及暗金沿用库内贴图。牛血红底色图的最高 HSV 亮度为 86/255，最高饱和度为 0.40，均低于 Signal Red。 [M1b 木纹许可登记](../../../../Documentation/ThirdPartyLicenses/README.md#第七章-m1b-木纹)

## 公共脚本请求

无。
