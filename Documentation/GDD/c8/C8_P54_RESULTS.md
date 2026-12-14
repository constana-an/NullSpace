# 《借景》P5.4 雨庭、镜湖和云间回廊

2026 年 12 月 14 日，Unity 6000.3.28f1。本轮从 [P5.3](C8_P53_RESULTS.md) 的 `0cfe9050` 继续。关卡仍为第 8 章 8-01，场景名是 `Level_C8_BorrowedScenery`。沿用[首次接入](C8_P5_ART_RESULTS.md)的战役入口和通关规则。

## 本机试玩

- [Mac 独立试玩](../../../Builds/C8P54/Borrowed-Garden-P5.4-Mac.zip) · [玩家说明](../../../Builds/C8P54/玩家说明.txt) · [Mac 战役](../../../Builds/C8P54/NullSpace-C8-P5.4-Mac.zip)
- [40 组画面对照](../../../Builds/C8P54/Review/index.html) · [连续走查录像](../../../Builds/C8P54/Review/after.mp4) · [对照页和两版录像](../../../Builds/C8P54/C8-P54-Review.zip)
- [观察者材料](../../../Builds/C8P54/C8-P54-Observer.zip) · [离线观察表](../../../Builds/C8P54/Observer/C8_P54_OBSERVER.html) · [验收记录](../../../Logs/C8P54/)

初次试玩只给玩家独立包和玩家说明。每位玩家点「新试玩」，按 Esc 记下 8 位编号。独立包沿用 `com.nullspace.c8p51`，与 P5.1 至 P5.3 共用试玩存档和日志。P5.4 观察表单独保存记录。正常启动战役包会读写正式进度。构建、录像和验收文件只保存在本机。

## 沿路看改动

- [雨庭桥边](../../../Builds/C8P54/Review/after/36.jpg)能看到墙上的圆格、石压顶、芦苇和荷叶。[浅水材质](../../../Assets/_Project/Art/GardenP5/Shallows.shader)让水色随岸边距离和实时阴影变化，近处有散开的雨圈。峡谷下方的水面也用了这套材质。
- [镜湖西岸](../../../Builds/C8P54/Review/after/37.jpg)原先能看到倒拱背后的方板。现在[衬板](../../../Assets/_Project/Scripts/Editor/C8CampaignArt.cs)收进拱圈，两侧灯盏露出水下轮廓。[湖面](../../../Assets/_Project/Art/GardenP5/Ripples.shader)减少了刺眼的反光，在岸边和桥墩旁压暗水色。倒梯和歪灯继续用水下镜像呈现。
- [高廊](../../../Builds/C8P54/Review/after/28.jpg)增加菱形栏格、檐下横木和斜撑。沿岸可见拱顶券石、桥墩石座和夜楼窗扇。[固定装饰](../../../Assets/_Project/Scripts/Editor/C8GardenDetails.cs)按位置合并，高廊分五段。它们不带碰撞，取景相机排除这些装饰。
- [从书斋跨窗](../../../Builds/C8P54/Review/after/18.jpg)时，原来的矩形水面放大后像一块落脚板。现在，[小池](../../../Logs/C8P54/probe/final/pool.jpg)靠在折廊中段的桥墩旁。桌上盆景和两种方向的放大实体共用同一套造型，石岸、荷叶和水草随借景一起出现和归还。小池不承重。
- [折廊向东](../../../Builds/C8P54/Review/after/24.jpg)时，山脚过去有一条硬边。现在[岩壁](../../../Assets/_Project/Art/GardenP5/Cliff.shader)和[云海](../../../Assets/_Project/Art/GardenP5/CloudBank.shader)沿同一条[视线采样云层](../../../Assets/_Project/Art/GardenP5/C8Mist.hlsl)，低处的崖壁渐隐。沿用实时光照，没有新增相机或烘焙光照图。新网格均由 Unity 编辑器生成，本轮没有改动 FBX 或运行 Blender。

## 走查与画面对照

用 `C8TrialBuild.BuildCampaignCapture` 生成带录制功能的战役关卡，设定 `C8_GARDEN_ROUTE` 和 `C8_RECORD_DIR`，以 `-autoplay -level Level_C8_BorrowedScenery -operaChapterRoute` 启动。正式战役包另测。自动走查都用隔离存档。

| 路线 | 步数 | 结算 | 与 P5.3 相同的移动终点 |
| --- | ---: | ---: | ---: |
| [正常路线](../../../Logs/C8P54/after-movie/run.log) | 11 | 1 | 37 / 37 |
| [提前到书斋再折返](../../../Logs/C8P54/after-early/run.log) | 12 | 1 | 44 / 44 |
| [借错再恢复](../../../Logs/C8P54/after-wrong/run.log) | 12 | 1 | 39 / 39 |
| [换景并从塔前折返](../../../Logs/C8P54/after1-replace/run.log) | 13 | 1 | 44 / 44 |

从两版录像各取 22 帧，另用 Unity 编辑器补了 18 个机位。旧版沿用 P5.3 记录。两段录像均为 1280 × 720、每秒 15 帧，共 2,520 帧、168 秒。[浏览器检查](../../../Logs/C8P54/web-steps)覆盖机位、分隔线、切换录像时保留进度，以及 [390 像素宽的布局](../../../Logs/C8P54/probe/mobile.png)。

用 FFmpeg 对比两版的[相邻帧平均亮度差](../../../Logs/C8P54/probe/diff-summary.txt)。增幅最大的一处在[第 89 帧](../../../Logs/C8P54/probe/00089.jpg)附近，[下一帧](../../../Logs/C8P54/probe/00090.jpg)可见镜头正向右转，花窗从右侧进入画面。只抽查了部分画面，亮度统计无法排除局部闪烁。

## 回归与构建

- 在隔离副本运行 `BASE=0cfe9050 EXHAUSTIVE='.*' SHARDS=1 Tools/verify.sh auto`。[生成器](../../../Logs/C8P54/generate.log)生成 98 个场景。[EditMode](../../../Logs/C8P54/edit.xml) 4,704 项、[PlayMode](../../../Logs/C8P54/auto.xml) 118 项全部通过。[补测](../../../Logs/C8P54/extra.xml)音效、环境氛围、雪客栈和语言相关的 20 项也全部通过。按用例全名核对，两批合起来覆盖 P5.3 自动回归的 138 项。
- [最终预览](../../../Logs/C8P54/final.tsv)、[自动回归](../../../Logs/C8P54/auto.tsv)、[独立试玩](../../../Logs/C8P54/trial.tsv)和[战役场景](../../../Logs/C8P54/release.tsv)的 792 条 BoxCollider 记录与[基线](../../../Logs/C8P54/before.tsv)逐字节一致。书斋至塔坪的净缺口仍为 39.2 米。[通道抽查](../../../Logs/C8P54/probe/C8Preview.cs)覆盖 26 段，未发现外围网格顶点侵入。该抽查可能漏掉横跨通道的长三角面。
- [战役构建](../../../Logs/C8P54/release.log)含 53 个场景，0 错误、0 警告。用上述启动参数跑[成品战役包](../../../Logs/C8P54/autoplay.log)，[隔离存档](../../../Logs/C8P54/release-save/progress-autoplay.checkpoint.json)记录 11 步、161.37 秒、结算 1 次。[试玩包](../../../Logs/C8P54/startup.log)带 `-autoplay` 启动时调试功能保持关闭。两个应用均含 arm64 和 x86_64，已核验本机签名和[四份压缩包的 SHA-256 校验和](../../../Logs/C8P54/sha256.txt)。
- [第八章与章节入口专项](../../../Logs/C8P54/entry.xml) 89 项全部通过，含第八章 65 项和章节、圣殿交接、续玩 24 项。[运行日志](../../../Logs/C8P54/entry.log)记录了从主菜单开始的 35 关连跑。三批 PlayMode [去重后](../../../Logs/C8P54/coverage.txt)共 210 项，与上一轮覆盖范围一致。没有运行全项目 PlayMode 和求解器全套测试。

## 帧耗时

同一台 Apple M3，1280 × 720，关闭垂直同步。等 Unity 测试和构建结束后，用两版走查包各跑三次换景折返路线，顺序为新版、旧版、旧版、新版、新版、旧版。测量时不录屏。用[操作计时脚本](../../../Tools/Blender/ch8/garden/P5/metrics.py)统计操作帧及随后 29 帧，跨窗合计包含去程和返程各 30 帧。高廊取还亭后的第 802 至 1,551 帧，塔前回望取踏上返程折廊前的第 140 至 51 帧。

下表列出三次 P95 的中位数和三次中最慢的一帧，单位为毫秒。[分次记录](../../../Logs/C8P54/summary.tsv)另有各段超过 16.67 毫秒的帧数。帧耗时包括 CPU 和等待时间，不能单独反映 GPU 耗时。

| 路段或操作 | P5.3 P95 | P5.4 P95 | P5.3 最慢帧 | P5.4 最慢帧 |
| --- | ---: | ---: | ---: | ---: |
| 首借 | 2.58 | 3.10 | 3.47 | 3.74 |
| 换景 | 2.62 | 2.99 | 3.30 | 6.44 |
| 归还 | 3.29 | 3.45 | 4.90 | 5.17 |
| 月门预览 | 2.34 | 2.00 | 13.17 | 12.17 |
| 跨窗合计 | 4.34 | 4.61 | 4.74 | 5.20 |
| 去程 | 1.67 | 2.33 | 3.56 | 3.72 |
| 返程 | 4.60 | 4.77 | 4.74 | 5.20 |
| 高廊行进 | 3.01 | 3.16 | 23.45 | 19.29 |
| 塔前回望 | 5.80 | 5.93 | 9.79 | 9.19 |

跨窗 P95 增加了 0.27 毫秒，高廊增加了 0.15 毫秒。首借、换景、归还、月门预览和跨窗的采样区间内，两版都没有超过 16.67 毫秒的帧。计入[整条路线](../../../Logs/C8P54/whole.tsv)后，三轮合计从 32 帧增至 35 帧。新版最慢的一帧为 27.66 毫秒，出现在[第二轮第 10,862 帧](../../../Logs/C8P54/after2-replace/frames.tsv)，介于[跨窗去程和返程](../../../Logs/C8P54/after2-replace/events.tsv)之间。三次测量有波动，无法据此确定某处装饰的单独开销。可在验收目录运行 `python3 probe/metrics.py` 复算表格。

## 仍需复查

云海用平面和着色器表现，高处俯看时仍能看出远峰轮廓相近。夜园只映出预设的景物，不能实时映出任意物体。放大后的小池仍悬在云上，需要观察新玩家是否会尝试跳下折廊。尚无本轮真人试玩数据，也无法从自动通关判断新玩家能否发现还亭位置、从塔前认出原路。没有在 Intel Mac 或手柄上实测，应用未做苹果公证。
