# 借景 P8 美术精修：第 1 轮审阅

工作树 `~/Dev/NullSpace-c8-art`，分支 `art/c8-polish`，基于 main `3f96588c`。目标为电影级（用户 2026-12-17）。本轮未改玩法、关卡数据和碰撞。

## 1. 全章材质（已接入，待用户确认）

借景的地面、台阶、砌体和白墙最终都落在四种基础材质上（`C8CampaignArt.FinishMember` 的 paver / stone / masonry / Limewash）。旧贴图是 1024 程序生成纹理，几乎没有材质层次。

| 材质 | 新做法 | 平铺 |
|---|---|---|
| paver 铺地 | 青石板生成器：6 行×0.6 m 长条石板，长度 0.8–1.6 m，表面取 Poly Haven `rock_surface` 扫描，每块独立取样，色差 ±4%，4 mm 缝、1 cm 倒角、缝边污渍、低洼积水（光滑度 0.88） | 一张覆盖 3.572 m，材质 0.5 |
| stone 石作 | 同一生成器：5 行，长度 1.1–2.2 m，积水减到六成 | 0.5 |
| masonry 砌体 | `japanese_stone_wall` 扫描，颜色均值对齐原色调 | 0.94（1.9 m） |
| Limewash / wall 白灰墙 | `worn_mossy_plasterwall` 扫描，保留水渍和风化，彩度降到四分之一 | 0.99（1.8 m） |

- 可重建脚本 `Tools/Blender/ch8/garden/P8/build_textures.py`。原件、CC0 原文和 SHA-256 在 `Tools/Blender/third_party/polyhaven_c8/`，已登记[许可表](../../../ThirdPartyLicenses/README.md)。
- 对照：`Builds/C8Survey/C8-mat-v2-board.jpg`（14 个固定机位，见 `Tools/ArtShots/C8_R1_polish.json`）。
- 未覆盖：竹院挡墙正面不用这四种材质，仍是旧样子；崖壁（Cliff 着色器取 `stone_BC`）这轮没动，已避开共享贴图。

## 2. 高廊转书斋 + 书斋（白模已批准，正式件已做）

白模经用户批准后，由 Blender 脚本 `Tools/Blender/ch8/garden/P8/study.py` 生成正式件（工具包与 P6 `passage.py` 相同：倒角方料，按组和色调分网格）。输出 `Assets/_Project/Art/GardenP8/StudyDress.fbx`、`StudyFurnish.fbx`、`P8.json`，由 `C8CampaignArt.ReturnPassage` 放置，另加 3 盏暖色点光。

- **N 转角门罩**：两根朱漆柱配石础、额枋、雀替、空白匾额（文字留给 UiText）、椽子、望板、筒瓦、瓦当和屋脊，坡面朝高廊外侧落水，两盏吊灯笼。
- **S 书斋**：西、南两面挂落，三卷竹帘，书架（深青、朱、绢色书脊混排），博古架（瓶、石、锦盒、卷轴），深色地毯配朱边、铜线，悬挂灯笼，花几兰花；隔墙外侧石墙裙和两扇实心漏窗。
- **碰撞**：`StudyFurnish` 交给 `C8PropCollision` 生成（门罩柱、书架、博古架、花几）；`StudyDress` 不带碰撞。书斋南、西两面按批准保持开敞。
- 对照：[`img/P8_study_formal.jpg`](img/P8_study_formal.jpg)（左为改前，右为正式件；机位见 `Tools/ArtShots/C8_R1_blockout.json`）。材质对照见 [`img/P8_materials_v2.jpg`](img/P8_materials_v2.jpg)。

## 3. 竹院挡墙和楼梯

未开始，下一步做白模。

## 批准记录

| 对象 | 批准人 | 时间 | 条件和修改意见 |
|---|---|---|---|
| 第 1 节材质 | 用户 | 2026-12-17 | 保留 v2，按建议 |
| 第 2 节白模 N / S | 用户 | 2026-12-17 | 按白模方向做正式件，按建议 |
| 第 2 节需碰撞的件 | 用户 | 2026-12-17 | 门罩两柱、书架、博古架、花几加碰撞；书斋南、西两面保持开敞，不加栏杆 |

## 验证状态（2026-12-17）

- **资产检查**：`Tools/Blender/qa/nullspace_asset_qa.py` 检查两个 FBX 和 blend，ALL PASS（无面重叠、无悬空件）。共 24,596 个三角面。
- **碰撞指纹**：`LevelSceneFingerprint.GenerateAndDumpBatch` 比对“不放 P8”和“放 P8”两遍，98 个关卡中只有 `Level_C8_BorrowedScenery` 有变化。按集合比对：删除 0 行，新增的碰撞全部在书架、博古架、花几和东侧门罩柱上；推拉门洞（z 18.30–20.76）内没有新碰撞。西侧门罩柱落在隔墙上，脚下没有地面，所以没生成碰撞，玩家也走不到那里。
- **`Tools/verify.sh auto`**：EditMode 4727/4727 通过；PlayMode 三个分片共 1116 个用例，失败 0（跳过 129 个）；其中 C8 / 借景相关 108 个，全部通过，无跳过。回归清单提示两项属于歌剧院和圣殿（`opera-113` 跳过，`sanctuary-cinematic-r7` 用例不在本分支），与本轮无关。审计提出两条既有超时用例（第 5 章、歌剧院），不是本轮引入。
- **未做**：成品包 `-autoplay` 复跑、帧时测量、`verify.sh full`（今日全量尚未跑）、真人试玩。截图均为 Editor 离屏渲染。
- 普查录像（改前）：`Builds/C8Survey/tour-2022/`，自动通关 PASS 421.5 s，测试存档。
