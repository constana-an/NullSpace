# V22 《折痕》实测

2026 年 12 月 13 日。在 `fb8b2cd2` 的隔离副本里做了两版。第二版把《量两次》的地板剪裁提示移到准星上方，减轻了《两张票》反复穿门和《光剪》剪开后的卡顿。两项都保留在独立包。正式关卡、谜题和存档格式未改。

[试玩《量两次》](../../Builds/Visual22/v22.0-parallel2/22-量两次.command) · [试玩《两张票》](../../Builds/Visual22/v22.0-parallel2/22-两张票.command) · [试玩《光剪》](../../Builds/Visual22/v22.0-parallel2/22-光剪.command) · [四轮对照](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/index.html) · [逐关检查表](../Handoff/Visual12/Coverage_V19-V26.csv)

## 先看操作

《量两次》低头瞄准时，原提示压住剪刀和虚线。候选只在瞄准向下的地板裁口时抬高提示、加深底色。进度圈、下方警告、改键取值和 0.8 秒判定沿用原逻辑。[中英文对照](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/check/views.png)左原右新，分别按住再松开。英文同时开高对比和减少动态。第 24 关的[事件记录](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/levels/24/events22.csv)在第 287 帧换位，第 416 帧恢复。第一轮把屏幕宽高传了两次，实际仍是 1920 × 1080。改用单组参数后[另测 1280 × 960](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/check/narrow.png)，两种语言下提示都完整，按住时未挡剪线，松开后剪刀和进度圈消失。第二版另有[瞄准截图](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/views/study-hatch2/aim.png)。

![按住剪裁时的实机局部，左原版，右候选](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/check/hatch.png)

《光剪》第一次短按取消，第二次按到确认。6 次均只确认一次，两侧裁边都在动画结束当帧启用。这里从 H 走到相邻的 G，直接穿过裁口，没有传送或门内景捕获。确认后等到裁边启用约 0.6 秒。下表是每版 3 次的中位数，峰值取事件帧至后 30 帧。[逐次数据](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/cuts.csv) · [正面、侧面和对面](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/check/edge.png) · [完整主解](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/solved/27/play.mp4)

| 《光剪》 | 对照 ms | 候选 ms |
| --- | ---: | ---: |
| 第二次按住至确认，按首尾帧间隔计 | 784.30 | 783.48 |
| 确认至裁边启用 | 616.65 | 600.03 |
| 确认后峰值 | 66.50 | 33.34 |
| 裁边启用后峰值 | 17.61 | 17.56 |
| 穿过开口后峰值 | 49.88 | 33.34 |

确认计数包括首个按住帧，两帧时间戳相减不含首帧，所以约差一帧。事件只证明启用时序，不能证明显示器上每个像素都已同步。按键重映射后的实机检查仍待补。

## 过门后为什么会卡

在《两张票》往返 H 和 R。第一版先让两面都用 1024 的门内景，换房不用重拍，但两次穿门依然出现 50.01 和 33.80 ms，第一次折叠的峰值反而从 49.03 升到 66.53 ms。撤下这一做法。又把脚本松开 W 的时间从过门后 0.30 秒延至 0.54 秒。第一次与后台离线处理有短时重叠，另[重测一次](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/time/lateAgain/)。重测两次过门的峰值都落在第 21 帧，松键在第 31 帧。不能把这处停顿归因于松键。 [短路线](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/diagnostic.csv) · [逐门时间](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/diagnostic-doors.csv)

第二版保留 1024 和 512 两种尺寸。过门站稳后，防卡死检查要判定玩家能否隔窗发现其他门。此前每条视线都要重新找门、查朝向并识别遮挡物。现在只在一次同步检查里复用门框信息和碰撞体分类，检查结束即丢弃。仍按原顺序投射实际物理射线，实时瞄准、发现条件、判定时机和求解逻辑均不变。只对 C3 的 `-v22Sight` 生效。

两组都用第二版，在 Apple M3、Metal、1920 × 1080、垂直同步、SMAA High 下交错测 3 次。每次独立启动和存档，从同一标记起按 V19 规则取满 90 秒，保留跨过终点的整帧。没有拍摄、录像或双算法校验。每趟 6 次穿门，按房间变化帧和之后 30 帧取峰值。路线最后几步会落在计时窗外。样本失焦、工程占用或提交变化即重取，失败原件在[排除目录](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/rejected/)。

| 《两张票》 | 对照 | 候选 |
| --- | ---: | ---: |
| 3 趟 P95 的中位数 | 17.52 ms | 17.53 ms |
| 3 趟中最长一帧 | 50.47 ms | 34.14 ms |
| 3 趟合计超过 33.3 ms 的帧 | 24 | 15 |
| 折叠指令起 100 帧的峰值中位数 | 48.87 ms | 33.22 ms |
| 18 次过门的峰值中位数 | 49.86 ms | 33.18 ms |
| 过门峰值超过 33.3 ms | 14/18 | 5/18 |
| 过门峰值超过 40 ms | 13/18 | 0/18 |
| 过门后构建状态的耗时中位数 | 33.60 ms | 12.93 ms |
| 其中检查窗外视线 | 33.45 ms | 12.74 ms |

[六次记录](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/main.csv) · [36 次过门](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/main-doors.csv) · [逐次状态检查](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/world.csv)。两组过门后的求解本身中位数均约 0.06 ms，结果均为可继续。对照未插入射线计数，表中的 0 不能解释为没有查询。收益集中在短时停顿，常态帧时接近。候选仍有约 33 ms 的长帧。缺少 GPU 分项，不能据此断言 GPU 有改善。

## 12 关主解与复拍

[主解记录](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/solutions.csv)逐关列出旋转、连接、折、剪和穿越。12 关全部自动通过，均未重置。固定 30 帧录像时另开 `-v22Audit`，在同一帧用两种算法检查结果。7 关共 88,779 条视线，0 条不同。第 20、21、22、26、28 关主解没有触发可对照的视线查询。自动主解不能覆盖任意走法、所有死局或首玩辨路。

复用 V19 的脚本，拍了[入口、近景、操作后和回望](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/check/poses.png)，共 [48 对](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/poses.csv)。移动后落点会有差异，像素差值只用于挑出需要细看的画面。按 V15 的两个窄区做运动补偿，[对照](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/video/base-pan.csv)与[候选](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/video/study-pan.csv)各 88 组三帧。两侧合计的孤立跳变率均为 1.0401%，相邻帧差大于 30 的占比均为 0.8004%。[对照原片](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/video/base-film/play.mp4)与[候选原片](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/video/study-film/play.mp4)分别为 15.90 和 15.93 秒。虚线在这个机位保持原表现。

《影子》按脚本直接折叠后，第一次回望截图没拍到重置提示。从判定到截图只过了 2.80 秒，未到原来的 3 秒。延长 1.2 秒后，[对照](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/views/base-shadow/delayed.png)和[候选](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/views/study-shadow/delayed.png)都在持续 3.00 秒时记录提示。另对照了 7,848 条视线，结果一致，未计入主解统计。正常主解没有出现该提示。

《折纸》走正常解法仍能复现 V19 发现的米色遮屏。完成后镜头拉远，在 39.83 秒和 40.30 秒各出现一次。去掉上下各 130 行，统计 RGB 各通道与 (217, 199, 159) 相差不超过 7 的像素，覆盖率超过 90% 的是第 1195–1196 和 1209–1213 帧，帧号从 0 起。保留给后续调整拉远路径，未改整章镜头或结算。[原片](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/solved/28/play.mp4) · [结尾抽帧](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/solved/28/end.jpg) · [逐帧面积](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/roof.csv)

## 复现与回归

使用实测时的工程快照和本轮 Tools，在没有旧 StudyProject 的可写副本操作。需要 macOS、Unity 6000.3.28f1、FFmpeg、带 Pillow、NumPy、OpenCV 的 Python，以及原 V15 和 V19 路线。已有两版签名包时直接从设置变量开始。每次新建输出目录。第一版用于 V21、V23、V24 和 V22 诊断，第二版用于 V22 正式对照。直接双击 app 不会开启样板。

```zsh
T=Tools/Visual22
B="$PWD/Builds/Visual22"
zsh "$T/build.zsh" v22.0-parallel1
python3 -B "$T/sight.py" "$B/StudyProject"
zsh "$T/build.zsh" v22.0-parallel2 --prepared
```

```zsh
T=Tools/Visual22
B="$PWD/Builds/Visual22"
P1="$B/v22.0-parallel1/NullSpace.app/Contents/MacOS/NULL SPACE"
P2="$B/v22.0-parallel2/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$(mktemp -d "$B/Evidence/check-XXXXXX")"
for mode in pilot diagnostic; do zsh "$T/run.zsh" "$P1" "$O" "$mode" || exit 1; done
for mode in levels film cuts main narrow; do zsh "$T/run.zsh" "$P2" "$O" "$mode" || exit 1; done
zsh "$T/run.zsh" "$P1" "$O" single time lateAgain 19 short -v22LateRelease
zsh "$T/run.zsh" "$P2" "$O" single views study-hatch2 24 hatch
zsh "$T/run.zsh" "$P2" "$O" single views base-shadow 23 shadow
zsh "$T/run.zsh" "$P2" "$O" single views study-shadow 23 shadow -v22Audit
python3 -B "$T/solve.py" "$P2" "$O"
for mode in diagnostic cuts main; do python3 -B "$T/measure.py" "$O" "$mode"; done
for mode in levels solutions outro world; do python3 -B "$T/proof.py" "$O" "$mode"; done
python3 -B "$T/grids.py" "$O" edge views narrow poses
python3 -B "$T/preview.py" "$O" {17..28} base study
python3 -B Builds/Visual15/Evidence/paper-75775e1c/pan.py "$O/video" base study
```

回归在保留的第二版工程副本里执行 `zsh Tools/Visual22/verify.zsh "$O"`。本次从 `fb8b2cd2` 创建副本并保存私有索引，期间 main 上的 C8 工作推进到 `6a7307b1`。回归针对本轮构建输入，不覆盖后续 C8 改动。场景生成和美术资源检查通过，`Tools/verify.sh auto` 选择 play，附带相关章节慢测。EditMode 4,699 项通过，PlayMode 952 项通过、45 项跳过，均为零失败。审计另报一道默认档测试耗时 102 秒，名称为 `LevelC5MonumentPlayTests.WellLanding_ThirtySixtyAndOneTwenty_StraightOffsetAndStop`。未更改测试分档。Unity 回归使用默认开关，候选行为另由实机对照和主解验证。

[构建一](../../Builds/Visual22/v22.0-parallel1/build.log) · [构建二](../../Builds/Visual22/v22.0-parallel2/build.log) · [回归日志](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/verify/auto.log) · [测试 XML](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/verify/TestResults/) · [两版启动核验](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/launch.log)。两版均通过签名校验。启动文件在 app 旁，每次在同级 `profiles` 下新建存档目录。构建和测试日志、失败样本和原帧均保留。
