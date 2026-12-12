# G1（GPT）· V12 第 04 步：夜街与水庭美术样段

先读 `_common.md`。再读 `Documentation/Handoff/Visual12/README.md` 第 04 节、`Documentation/Architecture/C7_Opera_Compiled_Contract.md`、`Documentation/ArtBible/Blender_Asset_Pipeline.md`、`Documentation/Testing/Visual11.md`。看 V11 实机图：`Builds/Visual11/Review/Street.png`、`Court.png`（你能读图）。如果 `Documentation/Handoff/Visual12/orders/A1_art_notes.md` 存在（Gemini 写的美术意见），也读一下。

**工作区**：`~/Dev/NullSpace-gpt04`（主 agent 已建好）。交付 `V12_REPORT.md` 在该目录根。

**目标**：从 113 号门（Level_C7_Opera 第二次换景）进入夜街（场景 `Level_ParadoxSanctuary`，源场景生成入口 `Scripts/Editor/ParadoxWalkTestBuilder.cs` → `ParadoxCampaignScene.Build`，灯光 `Scripts/Playtests/OperaStreetLight.cs`、`OperaStreetLighting.asset`、石材 `Resources/SHD_OperaMasonry.shader`）再到水庭，做成可代表全作的一段。参考：近景主体、街角、远楼分层；同一座桥和圆顶从远景变成路标。沿用本作色板与建筑语言。

**任务**：
1. 先弄清夜街几何从哪里来（FBX `ParadoxV103_Lookdev.fbx`？Blender 源在 `Tools/Blender/ch7/`？），陈设怎么挂上（ArtParts / 场景生成器 / 运行时），碰撞从哪里来。写进报告。
2. 写 `Tools/BuildTour/v12_street_views.json`：五个机位——113 门前看门、刚跨过门槛、两盏路灯之间、桥前见全景、桥上回望（桥面不可达就选可达的等效回望点并注明）。格式照 `Tools/BuildTour/c7_street_round2.json`、`c7_round1_views.json` 和 `Scripts/Puzzles/BuildTourShots.cs` 的解析。机位必须在正式游玩中可达（看碰撞 / 地面）。
3. 街角轮廓：选一侧做有用途的建筑细节（剧院侧门 / 票窗 / 封闭店面三选一），另一侧保留大面积暗面。用**编辑器生成代码**（同 `Scripts/Editor/ArtVista.cs` / `FirstLight.cs` 的合并网格做法，新建 `Scripts/Editor/V12StreetCorner.cs`，在夜街生成流程里调用，用常量切 A / B 两版）做**两种轮廓灰盒**；主 agent 会按你的机位截 A / B 同机位图，比较门牌、来路、下一道拱门、圆顶的辨识度，选一版做细（近：湿石板磨损、积水、灯脚接触；中：拱门侧壁和石柱受光；远：圆顶 / 瀑布剪影的冷暖层次）。装饰门不能像可交互入口。
4. 把灰盒接进正式场景的生成流程（夜街源场景由 `ParadoxWalkTestBuilder` 生成、`ParadoxCampaignScene` 复制成正式场景；找到合适的挂点），**不加碰撞、不改可走区域**，不为截图改碰撞。新材质尽量复用已有石材 / 一个材质槽，不新增实时灯和反射相机。
5. 可试一个「只调间接光和材质粗糙度」的版本（数据或常量开关），写清怎么切。
6. 预算：报告新增三角形数、材质数、渲染器数。性能目标：夜街、水庭各自 P95 ≤ 18 ms（主 agent 实测）。

**允许改动**：新建 `Scripts/Editor/V12StreetCorner.cs`、`Assets/_Project/Art/Chapter7/**`（新材质，如需要）、`Scripts/Editor/ParadoxWalkTestBuilder.cs`、`Scripts/Editor/ParadoxCampaignScene.cs`、`Tools/BuildTour/v12_street_views.json`。`OperaStreetLight.cs` 可以小改（只限光照参数），其他只读。
