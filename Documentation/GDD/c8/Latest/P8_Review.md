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

## 3. 竹院挡墙和借来的楼梯（白模已批准）

现状：挡墙正面是程序生成的 `Bamboo retaining courses`（`C8ReturnGallery.RetainingFace`），色调均匀的蓝灰方砖，没有厚度、风化和层次。玩家从花窗 B 借来的楼梯就搭在这面墙中段：x 15.0–19.8，宽 z ±0.8，顶高 3.6 m，梯顶靠在墙面 x≈19.84。

白模（`NULLSPACE_C8_BLOCKOUT=1`，`C8Blockout.cs`；审阅图里楼梯按已借入状态显示）：

- **W1 墙面**：五层高低不一的条石，每层后收 1.5 cm，形成微收分。
- **W2 墙脚**：0.45 m 深色厚石，外凸 6 cm（在楼梯梁下方，不碰楼梯）。
- **W3 梯位**：墙中段 1.9 m 宽做成内凹的深色石板，两侧立石柱，上压一道石额。楼梯借来前，玩家看得出“这里该有东西”；借来后楼梯正好嵌进去。
- **W4 压顶**：两翼压顶石外挑 12 cm；梯位上方降成平齐的门槛石，给梯顶让位。
- **W5 排水孔**：两翼各两个。
- **W6 墙脚种植带**：楼梯两侧铺卵石边（高 3 cm），种蕨类和竹笋。
- **W8 落脚石**：楼梯脚下铺一块磨旧的石板，高出铺地 1 cm。

正式件做法：Blender 生成 P8 组 `BambooWall`，替换 `Bamboo retaining courses` 这一纯外观件；材质用已换好的砌体/石作扫描贴图，加水痕和苔藓。全部不带碰撞，碰撞指纹应为零差异。

对照：[`img/P8_bamboo_blockout.jpg`](img/P8_bamboo_blockout.jpg)（机位 `Tools/ArtShots/C8_R1_bamboo.json`）。

用户决定保留 W3 梯位凹槛（2026-12-17）。

**正式件（已做）**：`study.py` 的 BambooWall 段生成 `BambooWall.fbx`（虎皮石两翼、墙脚厚石、两端石柱、外挑压顶、梯位石板/石柱/石额/门槛石、排水孔、种植带）和 `BambooFoot.fbx`（落脚石）。`C8ReturnGallery` 不再生成旧的 `Bamboo retaining courses`；新件由 `C8CampaignArt.ReturnPassage` 放置。压顶和墙脚上的苔藓片从台上看像一排绿色提示标记，已删除，墙边苔藓留到光照/材质阶段。对照：[`img/P8_bamboo_formal.jpg`](img/P8_bamboo_formal.jpg)。

已知不足：梯位石板和两翼色调接近，凹槛不够醒目；蕨叶是平面亮绿片。两项并入光照样段处理。

## 4. 光照样段（已定稿）

全章统一时间和调色，入口是 `Assets/_Project/Scripts/Editor/C8Look.cs`（`C8CampaignArt` 生成场景时调用；`NULLSPACE_C8_LOOK=0` 恢复旧光照，只供 A/B 截图）。

- **太阳**：`Euler(21,-58,0)`，暖色 `(1,.76,.52)`，强度 2.45，阴影 bias .23 / normal bias .27。低角度斜照，主路墙面、廊柱和水面有长影。
- **天空**：`MorningSky.shader` 新增 `_FollowSun`，默认 1，暖带和暖晕绕 Y 轴转到太阳方位，天上亮处与地面影子方向一致。代价：云中画廊塔后、书斋八角窗外原先手摆的逆光暖晕移走了；塔后的逆光留到第 2 轮「还亭登塔」用局部光补。
- **环境光和雾**：Trilight 天 `(.50,.60,.75)` / 赤道 `(.36,.42,.50)` / 地 `(.27,.24,.21)`；ExponentialSquared 雾，密度 .019，色 `(.64,.69,.72)`。
- **调色**：全局 Volume「C8 look volume」（priority 10，`GardenP8/C8_Look_Volume.asset`）：Neutral 色调映射，曝光 +.22，对比 +12，饱和 −6，色温 +5，分离色调（暗部冷、亮部暖），光晕阈值 1.05 / 强度 .55 / 暖色，暗角 .24。
- **灯笼**：书斋与廊下灯笼强度 ×1.45、范围 ×1.25。暖光都有可见光源；未整体提亮，主路不发光。

对比（左现状、右定稿，12 个机位见 `Tools/ArtShots/C8_R1_look.json`）：

![转角前 5 m、书斋门口、雨庭](img/P8_look_v4_a.jpg)
![峡谷、湖心广场、云中画廊](img/P8_look_v4_b.jpg)
![转角口、书斋看隔断、石桥](img/P8_look_v4_c.jpg)

## 5. 崖石材质（第 1 轮收尾）

`Cliff.shader`（全章崖壁、峡谷、天际线共用）以前借用 `GardenM2/stone_BC` 当噪声源。改动：

- **独立贴图** `GardenP8/cliff_rock.png`：G 通道取 rock_surface 扫描（disp 62% + 漫反射亮度 38%），直方图对齐到原 `stone_BC.g`，着色器里所有阈值落在同样比例的像素上；R 通道放扫描自身明暗。`cliff_rock_N.png` 为扫描法线。生成：`python3 Tools/Blender/ch8/garden/P8/build_textures.py cliff`。`stone_BC` 未改（还有十几个材质在用）。
- **近景细节**：24 m 内（9 m 起渐入）三向投影叠加扫描法线和明暗，2.2 m 一个重复；24 m 外仍走原远景分支，天际线不变。
- **青苔**：陡壁上的青苔覆盖降到 40%，只在台面和肩部满量，露出灰色石灰岩。

![近景三个机位](img/P8_cliff_near.jpg)
![峡谷近岩局部（左旧右新）](img/P8_cliff_detail.jpg)

岩体本身仍是低面数块体，形体问题留给第 2 轮「雨庭水面 / 峡谷」。

## 批准记录

| 对象 | 批准人 | 时间 | 条件和修改意见 |
|---|---|---|---|
| 第 1 节材质 | 用户 | 2026-12-17 | 保留 v2，按建议 |
| 第 2 节白模 N / S | 用户 | 2026-12-17 | 按白模方向做正式件，按建议 |
| 第 3 节竹院白模 | 用户 | 2026-12-17 | 按建议，保留 W3 梯位凹槛 |
| 第 2 节需碰撞的件 | 用户 | 2026-12-17 | 门罩两柱、书架、博古架、花几加碰撞；书斋南、西两面保持开敞，不加栏杆 |
| 第 4 节光照第四版 | 用户 | 2026-12-17 | 定稿：太阳与天空暖晕对齐，接受塔后和八角窗暂失逆光 |

## 验证状态（2026-12-17）

- **资产检查**：`Tools/Blender/qa/nullspace_asset_qa.py` 检查两个 FBX 和 blend，ALL PASS（无面重叠、无悬空件）。共 24,596 个三角面。
- **碰撞指纹**：`LevelSceneFingerprint.GenerateAndDumpBatch` 比对“不放 P8”和“放 P8”两遍，98 个关卡中只有 `Level_C8_BorrowedScenery` 有变化。按集合比对：删除 0 行，新增的碰撞全部在书架、博古架、花几和东侧门罩柱上；推拉门洞（z 18.30–20.76）内没有新碰撞。西侧门罩柱落在隔墙上，脚下没有地面，所以没生成碰撞，玩家也走不到那里。
- **`Tools/verify.sh auto`**：EditMode 4727/4727 通过；PlayMode 三个分片共 1116 个用例，失败 0（跳过 129 个）；其中 C8 / 借景相关 108 个，全部通过，无跳过。回归清单提示两项属于歌剧院和圣殿（`opera-113` 跳过，`sanctuary-cinematic-r7` 用例不在本分支），与本轮无关。审计提出两条既有超时用例（第 5 章、歌剧院），不是本轮引入。
- **竹院挡墙（2026-12-17）**：资产检查 5 个文件 ALL PASS（BambooWall 5,808 个三角面）。碰撞指纹与上一轮比，只有 `Level_C8_BorrowedScenery` 有变化，差异行全部是新墙替换旧墙外观，碰撞行 0 处变化。`verify.sh auto`：EditMode 4730/4730，PlayMode 1116 个用例中失败 1 个（我新加的检查在运行时读顶点，而网格运行时不可读）；已把顶点检查移到 EditMode `C8BambooWallTests`，复跑该类 1/1 通过、`C8P5PlayTests` 26/26 通过。
- **光照定稿（2026-12-17）**：`verify.sh auto` EditMode 4732/4732；PlayMode 1116 个用例失败 0（跳过 129），其中 C8 相关 101 个全部通过；新加的光照检查（天空暖晕跟随太阳、低角度太阳、唯一全局调色 Volume）在 `C8P5PlayTests.MorningLightFollows…` 中通过。退出码 4 来自与本轮无关的回归提示（`opera-113`、`sanctuary-cinematic-r7`）和既有的第 5 章慢用例审计。
- **崖石材质（2026-12-18）**：`verify.sh auto` EditMode 4732/4732；PlayMode 1116 个用例失败 0（跳过 129）。退出码 4 仍是同两条无关回归提示和既有慢用例审计。Editor 日志无着色器错误，截图未出现粉色回退。
- **成品包（2026-12-18）**：`C8TrialBuild.BuildCampaignCapture` 打 Mac 探针包（含本轮全部美术、光照、崖石），`C8_GARDEN_ROUTE=tour -autoplay` 自动通关 **PASS，316.0 s**（测试存档 `progress-autoplay`，不碰玩家存档），录帧 6,949 张：`Builds/C8Survey/tour-r1final/`，抽帧见下图，无粉色回退。崖壁着色器 Metal 编译只有一条 `ValleyLight` 未初始化警告，不是错误。帧时（M3，1920×1080，每帧写盘录像，CPU 帧时被录像拖慢，只作同条件对比）：GPU 平均 11.3 ms / p95 25.4 ms / p99 33.2 ms，改前普查同条件为 16.8 / 33.5 / 57.2 ms，未见回退。

![成品包自动通关抽帧](img/P8_r1_tour_build.jpg)
- **未做**：`verify.sh full`、Windows 目标机帧时、真人试玩。截图均为 Editor 离屏渲染。
- 普查录像（改前）：`Builds/C8Survey/tour-2022/`，自动通关 PASS 421.5 s，测试存档。
