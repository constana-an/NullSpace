# 《借景》P5.11　园林晨光

2026 年 12 月 14 日，从 [P5.10 镜湖灯廊](C8_P510_RESULTS.md)的 `6efb3c49` 继续。Unity 6000.3.28f1，第八章 8-01，`Level_C8_BorrowedScenery`。

[62 组同机位对照](../../../Builds/C8P511/Review/index.html) · [新版全程录像](../../../Builds/C8P511/Review/after.mp4) · [旧版全程录像](../../../Builds/C8P511/Review/before.mp4) · [离线对照包](../../../Builds/C8P511/C8-P511-Review.zip)

选「拖动对比」，左边是 P5.10，右边是 P5.11。上方的地名可直接跳到对应路段。固定机位在编辑器里使用玩家相机和 1.61 米眼高，手动切换借景状态。选「全程走查」能在同一时刻切换新旧版。两次都用 PF_Player 从雨庭走到塔坪，中途在镜湖西岸绕行灯廊。画面为 1280 × 720，录像每秒 15 帧。

## 从哪里看

| 地点 | 观察重点 |
| --- | --- |
| [雨庭门楼](../../../Builds/C8P511/Review/after/gatehouse.jpg) · [廊桥中跨](../../../Builds/C8P511/Review/after/center.jpg) | 门楼檐下和桥内压暗，灯纸保留暖色。看柱脚和梁底能否辨清接缝。 |
| [竹院](../../../Builds/C8P511/Review/after/bamboo.jpg) · [石洞](../../../Builds/C8P511/Review/after/vault.jpg) | 竹影落在粉墙上。站在背光的拱顶下看洞口，地面和券石仍有层次。 |
| [灯廊](../../../Builds/C8P511/Review/after/lane.jpg) · [对岸回望](../../../Builds/C8P511/Review/after/island.jpg) | 沿着六盏灯看夜楼。对岸窗棂和贴近水面的倒梯都应能辨认。 |
| [高廊](../../../Builds/C8P511/Review/after/gallery.jpg) · [临崖看松](../../../Builds/C8P511/Review/after/pine.jpg) | 近处檐影、山腰松冠和远山的受光方向一致。转身看山脊和山脚之间的雾。 |
| [书斋](../../../Builds/C8P511/Review/after/room.jpg) · [塔坪回望](../../../Builds/C8P511/Review/after/look.jpg) | 从暗处透过月门看远塔，再从塔前沿折廊看回书斋。 |

## 光照与材质

原来天空的日轮、山石和松针各用一套固定光向。远处粉墙、木构和岩壁也按不同的距离和颜色起雾。近处的雨庭墙面已经有阴影，但部分屋檐和竹木不参与投影。

- [正式场景生成器](../../../Assets/_Project/Scripts/Editor/C8CampaignArt.cs)设置晨光、天空和地面反射色。主光旋转改为 `(32, -48, 0)`，强度 1.84。雾改用指数平方衰减，密度 0.016。[天空](../../../Assets/_Project/Art/GardenP5/MorningSky.shader)的日轮取主光方向。
- [共用光照](../../../Assets/_Project/Art/GardenP5/C8Daylight.hlsl)让手绘材质沿用场景的环境光和阴影淡出距离。贴近谷底加雾，高处山脊稍晚隐入雾里。[岩壁](../../../Assets/_Project/Art/GardenP5/Cliff.shader)按石缝和岩层的起伏计算明暗。[山体网格](../../../Assets/_Project/Scripts/Editor/C8Landscape.cs)沿原轮廓向内收出沟槽，松冠边缘也做了疏密变化。
- [材质接入](../../../Assets/_Project/Scripts/Editor/C8ArtLibrary.cs)只在本章正式美术场景替换旧的手绘材质。保留 M8、M9 原件。常驻瓦面和部分近景植物投影，远处装饰随精度切换时不会单独留下屋顶阴影。[水面](../../../Assets/_Project/Art/GardenP5/Ripples.shader)增加日光反射和阴影，夜园仍用原有的镜像模型。检查了[倒景投影](../../../Logs/C8P511/reflection.txt)。
- [接触阴影](../../../Assets/_Project/Scripts/Playtests/C8ContactShade.cs)只在玩家主相机绘制。[着色器](../../../Assets/_Project/Art/GardenP5/ContactShade.shader)比较相对方向的深度变化，在墙脚和凹角补暗，38 米以外淡出。保留了[开启](../../../Logs/C8P511/probe/contact/repeat.jpg)和[关闭](../../../Logs/C8P511/probe/contact/without.jpg)效果的中间版本截图。取景相机和塔前回望相机跳过这一层。
- 没有修改项目的全局渲染器、玩家预制件、关卡布局或借景规则。没有修改 FBX、运行 Blender 或新增光照贴图。灯廊的暖光仍是局部估算。接触阴影只能利用屏幕内的深度，水面也不能反射任意活动物体。

## 试玩与复现

[独立试玩包](../../../Builds/C8P511/Borrowed-Garden-P5.11-Mac.zip) · [试玩说明](../../../Builds/C8P511/试玩说明.txt) · [战役包](../../../Builds/C8P511/NullSpace-C8-P5.11-Mac.zip) · [校验值](../../../Logs/C8P511/sha256.txt)

独立包沿用 `com.nullspace.c8p51`，与 P5.1 至 P5.10 共用试玩存档。每位玩家请分别点「新试玩」，按 Esc 记下 8 位编号。正常启动战役包会读写正式进度。两个 Mac 包均未经 Apple 公证。包、录像和原始记录只保存在本机。

战役压缩包从 572 MiB 增至 649 MiB。[构建清单对比](../../../Logs/C8P511/size-delta.txt)显示，主要增量来自第四章的学校资源。[上一版](../../../Logs/C8P510/release.log)报告房间编译结果与输入不匹配，本轮打包时读到了已编译的房间。第四章没有代码或资源提交。URP Lit 着色器在构建清单中增加约 6.4 MB。

在干净副本执行 `BASE=6efb3c49 EXHAUSTIVE='.*' SHARDS=1 Tools/verify.sh auto`，按[补测脚本](../../../Logs/C8P511/probe/runentry.sh)的过滤条件另跑 PlayMode。独立包用 Unity 菜单「NULL SPACE/Levels/C8 P5.11/Build Mac」，战役包用 `BuildScript.BuildMacOS`。两个交付包都不含本次专用走查路线。

固定视角复查用[机位脚本](../../../Logs/C8P511/probe/C8Preview.cs)。在隔离副本放入编辑器脚本目录，设置 `ROLL=accepted` 后调用 `NullSpace.EditorTools.C8Preview.Check`，输出到项目同级的 `out/accepted`。录制时只在走查副本替换 [C8TrialCapture.cs](../../../Logs/C8P511/probe/C8TrialCapture.cs)，用 `C8TrialBuild.BuildCampaignCapture` 构建。按[启动脚本](../../../Logs/C8P511/probe/walk.sh)设置 `C8_GARDEN_ROUTE=lamp` 和独立输出目录。[途中检查点](../../../Logs/C8P511/out/new/mid/progress-autoplay.checkpoint.json)和配套进度保存在一起。

## 验证结果

- [碰撞和落脚点](../../../Logs/C8P511/checks.txt)共核对 792 条碰撞记录。固定机位、独立试玩、走查、自动测试和正式战役场景的记录均与 P5.10 一致。抽查通行区域时，未发现新增外景顶点侵入脚下 4.5 厘米至头顶 2 米的空间。
- 灯廊往返 11 步，提前到书斋再折返 12 步，借错后恢复 12 步，换景 13 步。每次都只结算一次。与 P5.10 上一轮的实机记录逐一核对，44、44、39、44 个落脚点全部一致。初次录制的旧版多出一帧，落脚点最多偏移 5 厘米。重新录制后，两版各 2,945 帧，44 个落脚点全部匹配。
- [战役包构建](../../../Logs/C8P511/release.log)后，运行 `-autoplay -level Level_C8_BorrowedScenery -operaChapterRoute`。[日志](../../../Logs/C8P511/autoplay.log)和[隔离存档](../../../Logs/C8P511/release-save/progress-autoplay.checkpoint.json)显示 11 步通关、结算 1 次。37 个落脚点与 P5.10 正式路线一致。布局标识仍为 `C8.1-d0b6f509c9b8edf03524faeb318772c1`。
- [编辑器测试](../../../Logs/C8P511/edit.xml)通过 4,711 项。[自动测试](../../../Logs/C8P511/auto.xml)通过 121 项运行模式测试，[补测](../../../Logs/C8P511/entry.xml)通过 112 项。两批[去重后共 213 项](../../../Logs/C8P511/coverage.txt)，其中 68 项覆盖第八章。[新增测试](../../../Assets/_Project/Tests/PlayMode/C8P5PlayTests.cs)核对晨光、主相机、屋顶投影、倒景和植被材质。旧档恢复、多人分档、圣殿交接、重玩和[连续走完 35 关](../../../Logs/C8P511/entry.log)均通过。
- [浏览器检查](../../../Logs/C8P511/qa.log)覆盖 62 组原图、11 个地点、拖动分隔线、录像切换和 390 像素宽的手机布局。
- 未运行全项目 `Tools/verify.sh full`，没有新增真人试玩、Intel Mac 或手柄实测。自动走通无法确认新玩家能否发现还亭位置或从塔前认出原路。

## 帧耗时

同一台 Apple M3，1280 × 720 窗口，关闭垂直同步，模拟步长固定为 1/60 秒。按两次 Update 之间的实际时间计时。等待编辑器测试和打包结束后再交替测两版，采样期间不录图。每版跑五次含灯廊的全程路线，另跑三次换景路线。路段按操作标记切分，塔坪取最后 150 帧。最后五项操作从触发帧起各取 30 帧。下表单位为毫秒，P95 取各趟 P95 的中位数，最大值取所有趟中最慢的一帧。

| 场景 | P5.10 P95 | P5.11 P95 | P5.10 最大值 | P5.11 最大值 |
| --- | ---: | ---: | ---: | ---: |
| 廊桥至 B 窗 | 8.51 | 9.28 | 19.44 | 39.21 |
| 上楼至竹院 C 窗 | 7.18 | 7.03 | 37.19 | 34.21 |
| 石洞至 D 窗 | 6.08 | 6.33 | 25.41 | 27.92 |
| 叶桥至朱门 | 6.93 | 7.42 | 46.00 | 37.09 |
| 灯廊往返 | 7.97 | 8.66 | 46.66 | 48.24 |
| 近看灯与石板 | 7.54 | 8.66 | 27.39 | 42.87 |
| 过湖与登岛 | 7.13 | 9.62 | 17.04 | 29.89 |
| 还亭后至书斋 | 7.94 | 8.69 | 29.84 | 34.15 |
| 整园折廊 | 7.69 | 10.31 | 21.93 | 50.50 |
| 塔坪回望 | 15.21 | 17.22 | 27.08 | 64.34 |
| 首次借桥 | 2.69 | 3.00 | 6.58 | 7.82 |
| 换景 | 4.72 | 5.91 | 9.54 | 10.23 |
| 归还 | 4.78 | 5.57 | 7.71 | 9.50 |
| 月门预览 | 4.44 | 6.11 | 18.64 | 22.21 |
| H 窗往返 | 8.94 | 9.12 | 24.03 | 30.55 |

塔坪回望的 P95 从 15.21 增至 17.22 毫秒，最慢一帧从 27.08 增至 64.34 毫秒。两版各取 750 帧，超过 16.67 毫秒的帧数从 18 增至 63。整园折廊和过湖段分别增加 2.62、2.49 毫秒。灯廊全段的 P95 增加 0.69 毫秒，新版 105 个长帧中有 80 个集中在第三趟。最后两趟的塔坪和灯廊都比前三趟快。所有数据均保留。

建议下一轮先在塔坪回望机位分别关闭新增投影和接触阴影，测量两项开销。八角窗能看到入口时，还需单独检查入口相机绘制的范围。现有记录无法把长帧归因于某一种效果。

[逐次数据](../../../Logs/C8P511/perf.tsv) · [汇总](../../../Logs/C8P511/summary.tsv) · [统计脚本](../../../Logs/C8P511/probe/metrics.py)。在本机的 `Logs/C8P511` 目录运行 `python3 probe/metrics.py` 可从各次帧记录重新计算。结果包含系统调度和等待时间。不能由此推断 GPU 耗时或承诺稳定帧率。
