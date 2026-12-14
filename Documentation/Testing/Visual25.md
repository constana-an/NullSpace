# V25 实测 · M3 画质与四处精修

2026 年 12 月 13 日。在 main 的 `8cb01e5e` 上做隔离实验。只测了这台 24 GB、10 核 GPU 的 Apple M3，macOS 26.7.2，内屏 2880 × 1864，Metal，60 Hz，SMAA 高。Unity 6000.3.28f1。两个包均为本地试验版，正式场景、谜题和 V12 稳定包不变。[硬件记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/device.txt) · [实机对照页](../../Builds/Visual25/Evidence/pass-8cb01e5e/index.html) · [逐关表](../Handoff/Visual12/Coverage_V19-V26.csv)

## 先看《折纸》

[试玩新镜头](../../Builds/Visual25/v25.0-r2/01-折纸拉远.command) · [试玩原镜头](../../Builds/Visual25/v25.0-r2/02-折纸原版.command) · [原片](../../Builds/Visual25/Evidence/pass-8cb01e5e/PaperArc/base/play.mp4#t=38) · [r2](../../Builds/Visual25/Evidence/pass-8cb01e5e/PaperArc/study/play.mp4#t=38) · [同帧对照](../../Builds/Visual25/Evidence/pass-8cb01e5e/PaperArc/compare.jpg)

原版拉远时，镜头先穿过出口屋顶，再撞上相邻房间的屋顶。r1 只让出口屋顶暂时打开，解决了第 1195、1196 帧。相邻房间的屋顶比出口高 4 米，第 1209 至 1213 帧仍然挡满镜头。[r1 对照](../../Builds/Visual25/Evidence/pass-8cb01e5e/Paper/compare.jpg)

r2 把拉远曲线的上升控制点从 7 米调至 22 米，提前打开出口屋顶，3.4 秒内还原。只在《折纸》正常章末启用。自由移动、减少动态时的原有淡出、最终全景的目标位置和视角都不改。三次旋转、两次连接、两次折叠、一次裁剪、六次穿门，原版和 r2 录制时均在 38.60 秒触发完成。每段 1,325 帧，固定 30 帧每秒，无声。

沿用 V22 的判定。上下各去掉 130 像素，统计其余区域里 RGB 各通道与 (217,199,159) 相差不超过 7 的像素。占比至少 90% 的帧从 [7 帧](../../Builds/Visual25/Evidence/pass-8cb01e5e/PaperArc/base/coverage.csv) 到 [r1 的 5 帧](../../Builds/Visual25/Evidence/pass-8cb01e5e/Paper/study/coverage.csv)，再到 [r2 的 0 帧](../../Builds/Visual25/Evidence/pass-8cb01e5e/PaperArc/study/coverage.csv)。r2 最高 42.76%。仍能看见屋顶从前景掠过。只验证了自动主解的收尾朝向，尚需从其他角度走进出口。

[无录像计时](../../Builds/Visual25/Evidence/pass-8cb01e5e/ArcTime/results.csv)取完成事件后输出的前四个一秒统计段，首段可能含完成前的帧。原版三次峰值为 216.7、233.4、183.1 毫秒，r2 为 174.4、233.4、[184.1](../../Builds/Visual25/Evidence/pass-8cb01e5e/ArcFix/results.csv) 毫秒。r2 第三次原始记录 228 帧累计仅约 3.80 秒，舍弃后补测。首次补跑的[参数错误](../../Builds/Visual25/Evidence/pass-8cb01e5e/arcFix.log)已修复。两组都有超过 200 毫秒的峰值，不能认为章末卡顿已经解决。

## 另外三项不默认启用

- [学校](Visual25-School.md)提前准备选轴提示，首次按 Q 到主相机结束的 CPU 时间中位数从 32.47 降到 13.61 毫秒。但进教室至首次 Q 后 8 帧，三次合计超过 25 毫秒的帧从 2 帧增到 11 帧。保留原流程。
- [致牛顿](Visual25-Newton.md)复用已核对的白天影桥。补测的 `Clock.Set` 中位数从 24.34 降到 4.17 毫秒，十对底部提示一致。首组有提示差异，补测有一次帧时累计和实际等待不符。尚不能确认整个回昼过程稳定提速。
- [雪宿](Visual25-Inn.md)客房转身的 P99 中位数从 17.64 增至 33.35 毫秒。接触影分项只省约 0.004 毫秒，保留原接触影。没拿到 GPU 帧时，未重开进章音频实验。

## 六条 90 秒路线

r1 同包轮换章节三遍。保留 V21、V22、V24 的走廊、裁口提示、门槛样板。没有启用上一轮撤下的冰面、夜厅实验，也不包含 V20 独立外景样板的额外资源。与 V19 走法一致，两次测量跨版本、跨时段，差异不能直接归功于某一处修改。下表帧时单位为毫秒，P95、P99 取三次中位数，长帧按三次合计。[V19 记录](Visual19.md) · [18 次计时](../../Builds/Visual25/Evidence/pass-8cb01e5e/m3/base/results.csv) · [原始记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/m3/base/)

| 路线 | V19 P95 | V25 P95 | V25 P99 | 三次峰值 | 超过 33.3 毫秒 | 超过 50 毫秒 |
|---|---:|---:|---:|---|---:|---:|
| 小屋与大厅 | 17.53 | 17.27 | 17.65 | 33.30 / 25.64 / 17.73 | 1 | 0 |
| 两张票 | 17.52 | 17.30 | 17.64 | 33.33 / 28.52 / 33.37 | 3 | 0 |
| 阶梯教室 | 17.16 | 17.31 | 17.63 | 33.34 / 50.01 / 34.24 | 4 | 1 |
| 夜厅 | 17.14 | 17.28 | 17.62 | 27.54 / 17.79 / 17.98 | 0 | 0 |
| 门庭至大厅 | 17.12 | 17.29 | 17.64 | 33.33 / 33.52 / 33.34 | 4 | 0 |
| 113 至夜街 | 17.12 | 17.22 | 17.59 | 83.36 / 83.35 / 83.36 | 8 | 3 |

计时不录屏也不截图。每次独立进程和存档，从起点下一帧开始，计入跨过终点的整个帧。核对退出码、焦点、连续帧号、脚本步骤、抗锯齿、同步、实际尺寸和独立时钟。长路线中途失焦的[夜厅样本](../../Builds/Visual25/Evidence/pass-8cb01e5e/m3/base/rejected/)保留并重跑。

## 113 号门与画质

r1 每档交错测三次。每次先实际完成两次换幕，再从 113 前计 9 秒，穿门后转向、走向票窗。VSync 开启。首绘帧时取主相机首次绘制夜街后下一帧上报的间隔，随后 5 秒另算。可移动信号和首屏都从交接开始算，计时相互重叠。下表均为毫秒，中位数。[实际尺寸](../../Builds/Visual25/Evidence/pass-8cb01e5e/pilot/probe/results.csv) · [分项](../../Builds/Visual25/Evidence/pass-8cb01e5e/checked/action/street.csv) · [汇总](../../Builds/Visual25/Evidence/pass-8cb01e5e/checked/action/summary.csv)

| 画质 | 输出与实际渲染 | 首绘帧时 | 随后 5 秒 P95 | 可移动信号 | 首屏 |
|---|---|---:|---:|---:|---:|
| 默认 | 1920 × 1080 | 83.40 | 16.73 | 509.9 | 545.9 |
| 性能 | 1920 × 1080 | 83.32 | 16.77 | 521.7 | 556.4 |
| 默认 | 2560 × 1440 | 83.40 | 16.74 | 519.2 | 554.1 |
| 默认，全屏 | 2880 × 1864 | 83.33 | 17.16 | 512.3 | 549.5 |

性能档[第二次原始记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/cross/action/performance-2/)报出 16.67 毫秒的峰值，但累计帧时 9,016.56 毫秒对应实际 11,348.89 毫秒。该次弃用，[补测](../../Builds/Visual25/Evidence/pass-8cb01e5e/repair/passage/passage/)为 83.32 毫秒。核对时允许误差为 100 毫秒和计时长度的 1% 中的较大值。上表采用 `checked` 的修正清单，`cross` 下的首次汇总保留供复核。

### 原生全屏下的 85% 缩放

[原生档试玩](../../Builds/Visual25/v25.0-r2/03-歌剧院原生.command) · [85% 试玩](../../Builds/Visual25/v25.0-r2/04-歌剧院85.command)

r1 在歌剧院内按 2448 × 1584 渲染，进入夜街后切换管线，恢复 2880 × 1864。[六次尝试](../../Builds/Visual25/Evidence/pass-8cb01e5e/cross/action/rejected/)均排除。r2 在切换时同步缩放，按场景分别记录相机目标。屏幕输出仍为 2880 × 1864，渲染像素少约 27.8%。[门前和门后日志](../../Builds/Visual25/Evidence/pass-8cb01e5e/recheck/action/scaled-2/run.log)

[第一组三对](../../Builds/Visual25/Evidence/pass-8cb01e5e/recheck/action/street.csv)首绘帧时中位数从 83.36 降至 66.86 毫秒，随后五秒 P95 从 33.28 降至 25.55 毫秒。但第一对峰值从 165.74 增至 183.50 毫秒，整机负载在变。这一组不能与 r1 四档直接拼作五档比较。

[中间一组](../../Builds/Visual25/Evidence/pass-8cb01e5e/repeat/action/)因另一份工程启动 Unity 和窗口失焦，只保留了两对，不纳入三次中位数。机器负载回落后[重跑完整三对](../../Builds/Visual25/Evidence/pass-8cb01e5e/quiet/action/street.csv)，首绘帧时中位数为 83.39 和 83.34 毫秒，未复现首组的改善。9 秒内 P99 从 33.03 降到 17.64 毫秒，超过 33.3 毫秒的帧合计从 9 帧降到 5 帧。两组都各有 3 帧超过 50 毫秒。可移动信号从 517.0 提前至 501.0 毫秒，首屏从 554.3 提前至 536.5 毫秒。85% 只作可选对照，保留原生默认值。

### 移动时的细线

[原生档《两张票》](../../Builds/Visual25/v25.0-r2/05-两张票原生.command) · [85%《两张票》](../../Builds/Visual25/v25.0-r2/06-两张票85.command)

第一次录制按真实秒数松开前进键，高分辨率下同样的秒数只走完部分路程。[失败录像](../../Builds/Visual25/Evidence/pass-8cb01e5e/screens/lines/rejected/)保留。第二次沿用原来的摇镜步长，后半段按实际位置停步，确认穿门进入 Room_R 后再回望。

五档均从 Room_H 穿到 Room_R，回望落点 (13.63, 0.91, −2.00)。[录像目录](../../Builds/Visual25/Evidence/pass-8cb01e5e/moving/lines/)保留所有原始帧、截图、命令和独立存档。各取 88 组三帧，在票面左右两个窄区，按每帧转动 0.06 度补偿视角。中间帧比相邻两帧都亮或都暗 20 以上计为一次孤立跳变。首次计算遇到取整后两区高度相差一行，已改为将两区像素合并统计，保留[错误日志](../../Builds/Visual25/Evidence/pass-8cb01e5e/moving/pan.log)和[重算结果](../../Builds/Visual25/Evidence/pass-8cb01e5e/moving/lines/pan.csv)。

| 画质 | 原始像素跳变率 | 同为 1080 像素高时的跳变率 | 同高灰度标准差 |
|---|---:|---:|---:|
| 1080p 默认 | 1.0401% | 1.0401% | 45.71 |
| 1080p 性能 | 1.0401% | 1.0401% | 45.71 |
| 2560 × 1440 | 0.0103% | 0.1448% | 45.50 |
| 原生 | 0.4008% | 0.1605% | 46.01 |
| 原生输出，85% 渲染 | 0.1140% | 0.1803% | 43.03 |

原始像素下 85% 的跳变率较低。统一画面高度后它略高于原生，线条反差也较弱。编码、重采样和线条粗细都会影响数字。[原生画面](../../Builds/Visual25/Evidence/pass-8cb01e5e/moving/lines/native/start.png)与[85% 画面](../../Builds/Visual25/Evidence/pass-8cb01e5e/moving/lines/scaled/start.png)可打开原图核对。

## 操作与读档

[中文改键](../../Builds/Visual25/Evidence/pass-8cb01e5e/pilot/controls/bind-zh/held.png)和[英文高对比度、减少动态](../../Builds/Visual25/Evidence/pass-8cb01e5e/pilot/controls/bind-en/held.png)都显示 Page Down。用输入系统在内存改键。第一次松开取消，第二次按到阈值后剪开。两侧裁口都生效。[中文事件](../../Builds/Visual25/Evidence/pass-8cb01e5e/pilot/controls/bind-zh/events22.csv) · [英文事件](../../Builds/Visual25/Evidence/pass-8cb01e5e/pilot/controls/bind-en/events22.csv)

[暂停后恢复](../../Builds/Visual25/Evidence/pass-8cb01e5e/pilot/controls/pause/run.log)记录了运行、暂停、继续三个状态，随后前进并落地。[窗口](../../Builds/Visual25/Evidence/pass-8cb01e5e/pilot/controls/resize/run.log)先缩至 1280 × 960，再恢复到 1920 × 1080，两次渲染目标同步改变。另用独立进程写入教学楼章节进度，退出后重新启动，从[继续](../../Builds/Visual25/Evidence/pass-8cb01e5e/load/resume25/continue.png)进入[教学楼](../../Builds/Visual25/Evidence/pass-8cb01e5e/load/resume25/loaded.png)。这只验证章首继续，不代表所有中途检查点和双结局。

## Unity 回归与范围

[r1 构建](../../Builds/Visual25/Evidence/pass-8cb01e5e/build1.log)与[r2 构建](../../Builds/Visual25/Evidence/pass-8cb01e5e/build2.log)均为 772.7 MB，零错误、零警告。r2 隔离工程按项目要求运行 `EXHAUSTIVE` 加 `Tools/verify.sh auto`，脚本选中 PlayMode。空闲空间 14 GiB，按项目规则单进程执行。[回归日志](../../Builds/Visual25/Evidence/pass-8cb01e5e/verify/auto.log) · [EditMode XML](../../Builds/Visual25/Evidence/pass-8cb01e5e/verify/TestResults/EditMode.xml) · [PlayMode XML](../../Builds/Visual25/Evidence/pass-8cb01e5e/verify/TestResults/PlayMode.xml)

- 美术检查通过 405 处摆放、612 个受跟踪文件。EditMode 4,701 通过。PlayMode 共 1,023 项，977 通过，46 跳过。两组均零失败。
- 审计有一条耗时告警，`LevelC5MonumentPlayTests.WellLanding_ThirtySixtyAndOneTwenty_StraightOffsetAndStop` 用了 54 秒。V22 同一项也触发过。保留原测试。另一份工程曾同时运行 Unity，回归耗时不能当作游戏性能。
- 归档后逐项比对 Logs、TestResults 和 Screenshots，清理了本轮的 StudyProject。未覆盖历史包、存档或证据。没有运行全套求解器或 V26 整包验收。

按本轮安排仅测 M3。Windows、较低配置设备、低亮度外屏和陌生玩家首玩均待测。没有邀请玩家或对外发布。保留 V20 的[神殿独立试玩](../../Builds/Visual20/v20.0-study7/01-神殿外景自由走动.command)。三个提前准备或复用的实验没有稳定的整段收益，本轮未跨章推广。

## 复测入口

[Mac 启动文件](../../Builds/Visual25/v25.0-r2/retest.command)和 [Windows 启动文件](../../Builds/Visual25/v25.0-r2/retest.cmd)与 `device.py`、`retest.py`、`bench.py`、`routes.json` 放在一起。需 Python 3.9 以上。复测入口支持传入实际原生尺寸。双击 Mac 复测入口默认先核对五档画面。六个编号试玩入口按本机屏幕设置，每次另建存档，直接打开 app 不会打开实验开关。

Windows 要从同一份已注入 r2 探针的副本用 `NullSpace.EditorTools.BuildScript.BuildWindows` 构建，需 Unity 对应的 Windows 构建模块。没有用 Mac 结果代填 Windows。指定 exe 和该设备的主屏原生像素，例如 `retest.cmd "D:\NullSpace\NullSpace.exe" 1920x1080 base`。设备达不到请求尺寸时保留拒收记录，不能把窗口缩小后的数据算成高分辨率。运行前关掉其他编辑器，保持游戏前台。输出在用户主目录 `NullSpace-V25` 下的独立目录。

可选阶段为 `probe`、`base`、`controls`、`action`、`lines` 或 `all`。分别核对尺寸、计时六条路线、检查操作、复测 113、采集虚线录像或依次运行全套。计时使用 Unity 上报的帧时，另用 Stopwatch 核对累计时间。复测必须同时检查 `rejected`、事件、画面和日志。脚本 PASS 不能代替目视检查。

### 在工程根目录重跑

使用含本次工具的代码及 `8cb01e5e` 的游戏资源，在尚无同名临时工程的本地副本运行。构建用 Unity 6000.3.28f1。分析录像另需 FFmpeg、NumPy、OpenCV 和 Pillow。下方以新版本号示例，两个输出包均须尚不存在。复现 r1 缩放失败时另开输出目录，去掉 `--profiles` 筛选。首次按时长走动的录像可用 `lines-v1` 复现。学校、回昼和雪宿的离线分析见三份分报告。

```zsh
set -eu
Z="$PWD/Tools/Visual25"
B="$PWD/Builds/Visual25"
O="$(mktemp -d "$B/Evidence/rerun-XXXXXXXX")"
W="$B/StudyProject"
PY="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
zsh "$Z/clone.zsh" "$O"
zsh "$Z/build.zsh" v25.0-r101
P="$B/v25.0-r101/NullSpace.app/Contents/MacOS/NULL SPACE"
zsh "$Z/pass.zsh" "$P" "$O" Paper School Newton Inn
python3 -B "$Z/device.py" "$P" "$O/m3" base
python3 -B "$Z/device.py" "$P" "$O/pilot" probe controls
python3 -B "$Z/device.py" "$P" "$O/cross" action --profiles default performance qhd native
python3 -B "$Z/bench.py" "$O/m3/base" "$O/cross/action"
for f in arc resume street_scale; do python3 -B "$Z/$f.py" "$W"; done
zsh "$Z/build.zsh" v25.0-r102 --prepared
P="$B/v25.0-r102/NullSpace.app/Contents/MacOS/NULL SPACE"
python3 -B "$Z/paper.py" "$P" "$O/PaperArc"
python3 -B "$Z/load_test.py" "$P" "$O/load"
python3 -B "$Z/device.py" "$P" "$O/recheck" action --profiles native scaled
python3 -B "$Z/paper_time.py" "$P" "$O/ArcTime"
python3 -B "$Z/device.py" "$P" "$O/moving" lines
python3 -B "$Z/bench.py" "$O/recheck/action"
"$PY" -B "$Z/lines.py" "$O/moving/lines" default performance qhd native scaled
"$PY" -B "$Z/paper_report.py" "$O/PaperArc"
zsh "$Z/verify.zsh" "$O"
```

`paper.py` 和 `paper_time.py` 根据输出目录名选择镜头，名字含 `Arc` 才用 r2 上升轨迹。所有脚本都在隔离副本或新目录里操作。独立回归脚本使用临时 Git 索引。归档核对后只清理自己本次生成的工程副本。
