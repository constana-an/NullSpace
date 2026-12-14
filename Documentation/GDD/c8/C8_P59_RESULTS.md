# 《借景》P5.7 至 P5.9　从竹院到塔坪

2026 年 12 月 14 日，Unity 6000.3.28f1，关卡为第八章 8-01 `Level_C8_BorrowedScenery`。这轮从[廊桥样板](C8_P56_BAY_RESULTS.md)的 `5d64305a` 继续，按[精修计划](C8_P56_DETAIL_PLAN.md)做了竹院到塔坪。开场廊桥保留中跨样板，其他桥跨和雨庭门楼没有铺开。

## 试玩

[独立试玩包](../../../Builds/C8P59/Borrowed-Garden-P5.9-Mac.zip) · [试玩说明](../../../Builds/C8P59/试玩说明.txt) · [Mac 战役包](../../../Builds/C8P59/NullSpace-C8-P5.9-Mac.zip) · [校验值](../../../Logs/C8P59/sha256.txt)

独立包沿用 `com.nullspace.c8p51`，和 P5.1 至 P5.6 共用试玩存档。换人时点「保存并换人」，下一位选「新试玩」。按 Esc 记下各自的 8 位编号。正常启动战役包会读写正式进度。两个包均未做 Apple 公证。包、录像和验收记录仅保存在本机。

[51 组同机位对照](../../../Builds/C8P59/Review/index.html) · [实机走查](../../../Builds/C8P59/Review/after.mp4) · [对照页和录像压缩包](../../../Builds/C8P59/C8-P59-Review.zip)

选「拖动对比」后，左边是 P5.6，右边是 P5.9。固定机位用玩家相机在编辑器里渲染，眼高 1.61 米，手动切换借景状态。录像用战役走查包里的 PF_Player 连续走完全程，保留提示和调框操作。画面均为 1280 × 720。录像每秒 15 帧，共 2,520 帧，长 168 秒。可直接跳到竹院、镜湖、书斋或塔坪。

## 从哪里看

| 阶段 | 近看 | 走动和回望 |
| --- | --- | --- |
| P5.7　竹院、峡谷、朱门 | [太湖石孔壁](../../../Builds/C8P59/Review/after/source.jpg)按朝向分出湿石和苔色。[洞内](../../../Builds/C8P59/Review/after/vault.jpg)能看清拱券接缝、墙脚和两条水沟。竹节、叶鞘和朱门梁端都有厚度。 | [叶桥](../../../Builds/C8P59/Review/after/chip.jpg)的叶脉顺着桥面分叉，叶缘按原来 32 段碰撞收口，缺口保持原位。松根分叉入岩，[双瀑](../../../Builds/C8P59/Review/after/falls.jpg)在撞上岩台和入潭处散开水雾。 |
| P5.8　镜湖、夜园、月门、高廊 | [纸灯](../../../Builds/C8P59/Review/after/lamp.jpg)有灯骨和铜箍，暖光随视角落在[岸边的湿石板](../../../Builds/C8P59/Review/after/glint.jpg)上。台阶加了铜边，保留歪灯、梯口和月门红色指针。 | [镜湖](../../../Builds/C8P59/Review/after/bank.jpg)的灯、梯和平台与倒景共用网格。水下副本不投影、不承重。[高廊](../../../Builds/C8P59/Review/after/gallery.jpg)补了 19 组梁架和吊灯挂件，远处简化灯罩和椽条。 |
| P5.9　书斋、折廊、塔坪 | [书斋](../../../Builds/C8P59/Review/after/desk.jpg)加了笔砚、盆沿、窗框铜饰和[莲花藻井](../../../Builds/C8P59/Review/after/beam.jpg)。[小池](../../../Builds/C8P59/Review/after/pool.jpg)修正了水面内圈接缝，池底托架接到中墩，石岸和荷花随盆景一起放大。 | 对照 H 窗[空窗](../../../Builds/C8P59/Review/after/window.jpg)、[单桥](../../../Builds/C8P59/Review/after/single.jpg)、[整园横置](../../../Builds/C8P59/Review/after/sideways.jpg)、[整园接通](../../../Builds/C8P59/Review/after/open.jpg)。单桥止于 19.2 米。整园正向展开后跨过 39.2 米的缺口。绕过斜松走到[塔基](../../../Builds/C8P59/Review/after/base.jpg)，再从[八角窗回望](../../../Builds/C8P59/Review/after/return.jpg)。 |

## 接入和复查

[关卡生成器](../../../Assets/_Project/Scripts/Editor/C8CampaignArt.cs)沿用 M9 原件、原有地形、云海与水面。把样板的梁柱做法放到[共用构件](../../../Assets/_Project/Scripts/Editor/C8GardenCraft.cs)里，分别生成[峡谷](../../../Assets/_Project/Scripts/Editor/C8MountainDetails.cs)、[镜湖](../../../Assets/_Project/Scripts/Editor/C8LakeDetails.cs)和[折廊](../../../Assets/_Project/Scripts/Editor/C8SummitDetails.cs)的局部网格。[新材质](../../../Assets/_Project/Art/GardenP5/GardenCraft.shader)用已有纹理区分木纹、旧铜、湿石、叶面和灯纸。没有改 FBX、重新烘焙或手改场景文件。未运行 Blender。

[机位脚本](../../../Logs/C8P59/probe/C8Preview.cs)用 `LevelSceneGenerator.GenerateOne` 生成正式场景。沿途抽查外景顶点，未发现侵入选定通道的点。窗口实体另用[自动测试](../../../Assets/_Project/Tests/PlayMode/C8P5PlayTests.cs)检查。新用例核对洞内净空、原件和借景共用的网格、倒景、预览、归还、H 窗跨度以及小池封口。[池底检查](../../../Logs/C8P59/check/joints.txt)记录了池底与中墩的接合，另存[廊下视角](../../../Logs/C8P59/check/under.jpg)。这些检查不覆盖所有视角。

[四次走查和碰撞核对](../../../Logs/C8P59/checks.txt)使用独立临时存档。用 `C8TrialBuild.BuildCampaignCapture` 生成战役走查包，指定 `C8_RECORD_DIR`，用 `C8_GARDEN_ROUTE` 选择下表的路线。正常路线对照 P5.5 录像，其余路线对照 P5.6。所有行走终点按日志中的三位小数核对。

| 路线 | 操作步数 | 与基线相同的落点 | 结算次数 |
| --- | ---: | ---: | ---: |
| [正常通关](../../../Logs/C8P59/film/run.log) `movie` | 11 | 37 / 37 | 1 |
| [提前去书斋再折返](../../../Logs/C8P59/early/run.log) `early` | 12 | 44 / 44 | 1 |
| [借错后恢复](../../../Logs/C8P59/wrong/run.log) `wrong` | 12 | 39 / 39 | 1 |
| [换景、过窗、从塔坪回走](../../../Logs/C8P59/replace/run.log) `replace` | 13 | 44 / 44 | 1 |

[战役构建](../../../Logs/C8P59/release.log)包含 53 个场景，0 错误、0 警告。用 `BuildScript.BuildMacOS` 构建，带 `-autoplay -level Level_C8_BorrowedScenery -operaChapterRoute` [启动战役包](../../../Logs/C8P59/autoplay.log)。独立核对这次的[检查点](../../../Logs/C8P59/release-save/progress-autoplay.checkpoint.json)和[通关记录](../../../Logs/C8P59/release-save/progress-autoplay.json)，11 步、161.38 秒，结算一次。37 个行走终点与录像一致。关卡布局标识仍为 `C8.1-d0b6f509c9b8edf03524faeb318772c1`。导出的 792 条碰撞记录与 P5.6 完全一致。

在隔离副本运行 `BASE=5d64305a EXHAUSTIVE='.*' SHARDS=1 Tools/verify.sh auto`。第一次 Unity 启动时在 Burst 编译阶段崩溃，移开副本的编译缓存后重新运行。修复小池后重新[生成 98 个场景](../../../Logs/C8P59/generate.log)，[EditMode](../../../Logs/C8P59/edit.xml) 4,704 项、[PlayMode](../../../Logs/C8P59/auto.xml) 113 项均通过。

[章节专项](../../../Logs/C8P59/entry.xml) 110 项通过，含第八章 66 项和[从主菜单开始的 35 关连跑](../../../Logs/C8P59/entry.log)。两批 PlayMode 测试[按全名去重](../../../Logs/C8P59/coverage.txt)后共 211 项。覆盖旧档进镜湖、保存退出再续玩、脚下有支撑时拒绝归还、塔前回走、重玩保留成绩、圣殿交接和章节入口。未跑全项目 PlayMode 和全套求解器。

## 帧耗时

同一台 Apple M3，1280 × 720，关闭垂直同步。两版都用 `C8_GARDEN_ROUTE=replace`、`C8_P4_PROFILE=1`，不录屏。等 Unity 编辑器和项目测试退出后，按新版、旧版、旧版、新版、新版、旧版的顺序各跑三趟。每趟核对 27 个操作的顺序和相对帧号。

从操作当帧起取 30 帧，跨窗含去程和返程。高廊取还亭后第 802 至 1,551 帧，塔前回望取踏上返程折廊前第 140 至 51 帧。单位为毫秒，P95 取三轮的中位数，最慢帧取三轮最大值。[分轮计时](../../../Logs/C8P59/summary.tsv)含超过 16.67 毫秒的帧数，在验收目录下运行 `python3 probe/metrics.py` 可复算。

| 位置 | P5.6 P95 | P5.9 P95 | P5.6 最慢帧 | P5.9 最慢帧 |
| --- | ---: | ---: | ---: | ---: |
| A 首次借桥 | 4.48 | 4.34 | 5.80 | 7.00 |
| 换景 | 4.08 | 4.63 | 7.48 | 7.15 |
| 归还 | 4.91 | 4.01 | 9.42 | 7.51 |
| 月门预览 | 4.94 | 4.37 | 15.59 | 14.89 |
| H 往返跨窗 | 7.52 | 8.19 | 9.84 | 13.21 |
| 高廊行进 | 5.23 | 6.17 | 9.41 | 13.30 |
| 塔前回望 | 10.87 | 12.01 | 13.24 | 20.29 |

塔前回望的 P95 增加了 1.14 毫秒。新版三趟共 270 帧，1 帧超过 16.67 毫秒，最慢 20.29 毫秒。高廊行进的 P95 增加了 0.94 毫秒。[另一组计时](../../../Logs/C8P59/during/summary.tsv)与项目测试并行，塔前回望的 P95 从 12.50 升到 15.17 毫秒。两次复测都能看到回望变慢。帧耗时含系统调度和等待时间，不能据此判断 GPU 开销或承诺稳定 60 帧。

从塔坪回看时，[固定视角统计](../../../Logs/C8P59/geometry.tsv)中的渲染器从 2,416 个降到 2,123 个，三角面从 2,272,754 个增到 2,591,822 个。这个统计按包围盒与相机视锥相交来算，包含不同精度的模型和被挡住的物体。下一轮可先检查[远处的屋顶、灯罩和折廊](../../../Logs/C8P59/probe/accepted/back.tsv)实际绘制了哪些细节，再决定哪些可以简化。

## 保留的旧构件和待验证项

- 高廊主段已补梁架，临崖转角和驳岸仍有沿用旧构件的地方。远山、云海和植被沿用原有分层，近处补了松根、竹丛和水雾。双瀑水雾仍用平面表现，夜园只映出预设景物。
- 云上的小池由中墩托架支撑，池面不承重。还需观察新玩家是否会把它当成落点，能否自己找到还亭的位置，以及能否从塔前认出雨庭和竹院。
- 本轮没有新增真人试玩，未在 Intel Mac 上实测，也未测试手柄。
