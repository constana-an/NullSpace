# 《借景》P5.2 周边环境

2026 年 12 月 14 日。按[环境计划](C8_P52_ENVIRONMENT_PLAN.md)完成第一轮全章环境接入。Unity 6000.3.28f1。两份 Mac 包和测试都在本地隔离副本中完成，基线为 `30e0f22d`，不含共享分支后来提交的字形预热等并行改动。交付时去掉了 Unity 写入新材质和导入信息的行尾空格。

## 在本机查看

- [独立试玩包](../../../Builds/C8P52/Borrowed-Garden-P5.2-Mac.zip) · [玩家说明](../../../Builds/C8P52/玩家说明.txt) · [战役包](../../../Builds/C8P52/NullSpace-C8-P5.2-Mac.zip)
- [拖动对比 P5.1 和 P5.2](../../../Builds/C8P52/Review/index.html) · [对照页与录像压缩包](../../../Builds/C8P52/C8-P52-Review.zip) · [P5.2 连续走查](../../../Builds/C8P52/Review/after.mp4)
- [离线观察表](../../../Builds/C8P52/Observer/C8_P52_OBSERVER.html) · [观察者材料](../../../Builds/C8P52/C8-P52-Observer.zip) · [本机验收目录](../../../Logs/C8P52/)

试玩包沿用 `com.nullspace.c8p51` 和场景名 `C8_P51`，可以继续 P5.1 的试玩进度。旧玩家先核对暂停菜单里的 8 位编号。新玩家各选一次「新试玩」。战役包正常启动会读写正式进度。压缩包、录像与日志只在本机保存。

## 沿途改动

| 位置 | 玩家能看到的变化 | 改前与改后 |
| --- | --- | --- |
| 雨庭、竹院 | 白墙围合水沟，廊下有瓦顶和邻院花木。透过花窗仍能看见原桥，侧看能分辨石孔和竹叶 | [原桥](../../../Builds/C8P52/Review/before/2.jpg) · [新岸线](../../../Builds/C8P52/Review/after/2.jpg) |
| 叶桥、朱门 | 石台下补了岩壁，远处的树有了山脊承托。双瀑从石缝落下，回廊下方有石拱 | [原峡谷](../../../Builds/C8P52/Review/before/7.jpg) · [新峡谷](../../../Builds/C8P52/Review/after/7.jpg) |
| 镜湖、夜楼 | 湖盆与背岸挡住从园外看到的倒置楼体。近岸仍能看清水下的歪灯、阶梯和半拱。夜路的廊柱避开可走区域 | [原湖岸](../../../Builds/C8P52/Review/before/8.jpg) · [新湖岸](../../../Builds/C8P52/Review/after/8.jpg) |
| 书斋、孤塔 | 云层从窗下延伸到塔后，远峰压低，两岸有崖壁、松枝与雾气。塔坪外沿嵌入山石 | [原窗景](../../../Builds/C8P52/Review/before/0.jpg) · [新窗景](../../../Builds/C8P52/Review/after/0.jpg) |
| 塔前回望 | 书斋和高廊落在山脊上，背岸挡住湖底和夜楼背面。从八角窗还能认出雨庭 | [原回望](../../../Builds/C8P52/Review/before/20.jpg) · [新回望](../../../Builds/C8P52/Review/after/20.jpg) |

塔前同机位分别拍了[显示倒景](../../../Logs/C8P52/probe/before/tower.jpg)和[暂时隐藏倒景](../../../Logs/C8P52/probe/before/hidden.jpg)的画面，确认倒置屋檐来自水下副本。原来的云面从 z = 75 米才开始，书斋窗外 z = 22.4 到塔坪 z = 61.6 米之间没有覆盖。[修复后](../../../Logs/C8P52/probe/final/tower.jpg)保留原有倒景和八角窗相机，没有新增反射相机。

[山体与云海](../../../Assets/_Project/Scripts/Editor/C8Landscape.cs)和[院墙、水岸、廊拱](../../../Assets/_Project/Scripts/Editor/C8GardenBanks.cs)由编辑器按正式落脚点生成。复用 M9 目录中的远山、瀑布和 P5 拆出的瓦、竹、柳、梅、草。原有大块近山和带悬空植被的 Crags 整组退出本场景。近崖用[岩壁着色器](../../../Assets/_Project/Art/GardenP5/Cliff.shader)表现石层、苔色、光照和云雾。没有修改 M9 原件或拆导 FBX，本轮没有运行 Blender。新地形用实时光照，未重新烘焙。外围网格都在取景相机排除的层上，不加碰撞。谜题、提示、音效和存档布局没有调整。

## 走查与复测

- [正常路线](../../../Logs/C8P52/after-movie/run.log) 11 步，[提前上楼再返回](../../../Logs/C8P52/after-early/run.log)和[借错后恢复](../../../Logs/C8P52/after-wrong/run.log)各 12 步，[换景并从塔前走回](../../../Logs/C8P52/after-replace/run.log) 13 步。四次都只结算一次。检查了隔离存档和操作日志。正常路线两版的 37 组移动终点逐项相同。
- H 窗的[空缺](../../../Logs/C8P52/frames/02091.jpg)、[横向整园](../../../Logs/C8P52/frames/side.jpg)、[单桥尽头](../../../Logs/C8P52/frames/single.jpg)和[转正接通](../../../Logs/C8P52/frames/joined.jpg)都来自走查录像。净缺口保持 39.2 米。
- 对照页含 22 组走查帧和 9 组编辑器补充机位。录像由 PF_Player 接收键盘输入，每秒推进 60 帧、每 4 帧采一张，两版各 2,520 帧、168 秒。抽查了关键操作及侧向、俯视、回看画面，没有逐帧审完整段录像。[浏览器检查](../../../Logs/C8P52/web-steps)覆盖切换机位、调分隔线、跳转录像、保留播放进度和 390 像素窄屏。
- [探针代码](../../../Logs/C8P52/probe/C8Preview.cs)另查了 26 段通道。根据检查挪开了坡道旁的瓦檐、高廊旁的枝叶和塔坪边的松树。复查时在这些抽样范围内没有检测到新增景物的顶点。此检查无法排除跨过检测框的长三角面或未覆盖角落的穿插。
- [P5.1](../../../Logs/C8P52/before.tsv)、[P5.2](../../../Logs/C8P52/final.tsv)、[独立包](../../../Logs/C8P52/trial.tsv)和[战役生成结果](../../../Logs/C8P52/release.tsv)的 792 个 BoxCollider 逐行相同。新增[回归检查](../../../Assets/_Project/Tests/PlayMode/C8P5PlayTests.cs)覆盖取景层、外围无碰撞和相机、云海覆盖范围。
- 以 `BASE=30e0f22d EXHAUSTIVE=C8 SHARDS=1 Tools/verify.sh auto` 运行[自动回归](../../../Logs/C8P52/auto.log)。[EditMode](../../../Logs/C8P52/edit.xml) 4,708 项全部通过。[选定的 PlayMode](../../../Logs/C8P52/auto.xml) 通过 115 项，跳过 2 项，失败 0 项。另跑[章节专项](../../../Logs/C8P52/focus.xml)，C8 的 64 项全部通过，其他章节和入口测试通过 18 项，跳过 6 项。启用慢测后，[圣殿、章节入口和续玩等 24 项](../../../Logs/C8P52/entry.xml)全部通过，覆盖前两批跳过的用例。各批次有重合。[从主菜单连跑](../../../Logs/C8P52/entry.log)通过 35 关，最后依次经过圣殿、《借景》和 Prototype_01。自动审计提示两处测试引用的 Level_ParadoxSanctuary 没有同名 JSON，相关用例均通过。未跑全项目所有 PlayMode。
- [战役构建](../../../Logs/C8P52/release.log)包含 53 个场景，0 错误、0 警告。[战役成品走查](../../../Logs/C8P52/autoplay.log)用[隔离存档](../../../Logs/C8P52/release-save/progress-autoplay.checkpoint.json)完成 11 步，结算一次，计分时间 161.37 秒。[独立试玩包](../../../Logs/C8P52/trial.log)在带 `-autoplay` 的[启动检查](../../../Logs/C8P52/startup.log)中保持调试入口关闭。两份应用都包含 arm64 和 x86_64，已通过本机签名与[压缩包校验](../../../Logs/C8P52/sha256.txt)。

## 操作帧耗时

Apple M3，1280 × 720，关闭垂直同步。两版均以同一条换景折返路线单独计时，不同时截图。用 [metrics.py](../../../Tools/Blender/ch8/garden/P5/metrics.py) 取操作帧和随后 29 帧，同类操作合并。下表为[本次测量](../../../Logs/C8P52/perf.tsv)，单位毫秒。

| 操作 | P5.1 P95 | P5.2 P95 | P5.1 最大值 | P5.2 最大值 |
| --- | ---: | ---: | ---: | ---: |
| 首借 | 2.08 | 1.94 | 2.17 | 2.29 |
| 换景 | 1.77 | 2.49 | 1.95 | 2.56 |
| 归还 | 2.70 | 2.59 | 3.57 | 5.44 |
| 月门预览 | 1.49 | 1.09 | 6.10 | 4.80 |
| 跨窗 | 4.52 | 10.11 | 4.89 | 26.19 |

**跨窗有明显回退。** 第一版新环境的跨窗 P95 为 10.59 毫秒。精简远处瓦片、松冠网格和远景投影后，本次仍有单帧超过 16.67 毫秒。随后在自动测试仍在运行时，又按相同的事件帧[复测 P5.2 两次](../../../Logs/C8P52/repeats.tsv)。跨窗 P95 分别为 6.58 和 7.68 毫秒，最大值分别为 7.76 和 9.36 毫秒。首次尖峰没有复现，三次 P95 都高于 P5.1 的单次基线。运行日志没有可用的 GPU 时间。

[视锥统计](../../../Logs/C8P52/probe/final/visible.txt)按机位列出总渲染器数、总三角面数、其中新增外围的渲染器数和三角面数。高廊斜看约 196 万面，其中外围约 90 万面。镜湖侧看约 81 万面，其中外围约 46 万面。按包围盒相交计入整块网格，未扣除遮挡，也不含额外阴影和副相机重绘。下一步优先拆小高廊和回望方向的大块网格，检查跨窗瞬间的实际绘制开销。

## 复现与后续

在工程副本中按项目共享锁规则运行 Unity 6000.3.28f1。用 `NullSpace.EditorTools.C8TrialBuild.BuildArtTrial` 生成独立包，用 `NullSpace.EditorTools.BuildScript.BuildMacOS` 生成战役包。战役隔离走查参数沿用 [P5](C8_P5_ART_RESULTS.md) 的 `-autoplay -level Level_C8_BorrowedScenery -operaChapterRoute`。录制和性能包用 `NullSpace.EditorTools.C8TrialBuild.BuildCampaignCapture`，分别设 `C8_GARDEN_ROUTE=movie` 和 `C8_GARDEN_ROUTE=replace`，后者设 `C8_P4_PROFILE=1`。每次指定单独的 `C8_RECORD_DIR`。

本轮没有真人试玩数据。下一轮找 5 位未见过解法的新玩家。观察记录页已分开保存 P5.2 的数据。游戏日志仍与 P5.1 共用目录，只复制本轮编号对应的 TSV。保留[既定观察目标](C8_P51_TRIAL.md)，重点核对还亭和盆景认路。近看有些岩壁和松冠轮廓仍重复，借来的折廊还保留简化表面。未在 Intel Mac 上实测，未实测手柄，也未做苹果公证。
