# V21 教程与学校

[从学校章节入口试玩](../../Builds/Visual22/v22.0-parallel1/21-学校走廊.command)。走到四楼查看 401-2，启动器每次新建存档。

2026 年 12 月 13 日。基线为 `fb8b2cd2`。本轮在隔离副本里试做四楼走廊和 401 实验室样板，主工程的场景、碰撞、门号和谜题保持原样。

## 联合实测包的结果

[学校走廊和 401 门牌对照](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/review/school.jpg) · [原景录像](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/clips/base.mp4) · [样板录像](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/clips/study.mp4) · [大厅两侧柱脚](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/review/columns.jpg) · [阶梯教室](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/review/lt.jpg)

用联合包 `Builds/Visual22/v22.0-parallel1` 切换学校原景和样板。学校对照图均为左侧原景、右侧样板。[实机原图](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/retry-1/shots/)和录像分开采集。样板保留为可选项，默认关闭。用 `-level Level_C4_School -v21Study` 从学校章节入口开始，需自行走到四楼。

四楼走廊靠窗处变亮，标本柜底部更暗，401-2 的深色字更醒目。按每秒一帧抽看两段录像。转身回望时，左侧的 G4-4 仍看得清。走到双开门前正对门看，G4-3 仍会被画面右边截掉。远处的楼体和树形仍然简单。[门厅、近处门牌、标本柜和穿门回望](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/review/hall.jpg)都用了固定机位。未测从门厅一路走到教室的辨路表现。楼内的远处光路和旋转后的指示灯还需补拍。

[固定区域读数](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/stills/regions.csv)按 0.2126 R + 0.7152 G + 0.0722 B 计算 8 位图像亮度。坐标以左上角为原点，区间包含首尾像素。

| 画面 | 取样区域 | 原景 | 样板 |
|---|---|---:|---:|
| 走廊靠窗地面均值 | passage，x 780–919，y 810–914 | 138.26 | 161.61 |
| 对面墙裙均值 | passage，x 1240–1379，y 565–619 | 124.37 | 140.86 |
| 标本柜底部均值 | corridor，x 1460–1709，y 887–919 | 145.62 | 123.74 |
| 401-2 门牌 P90 与 P5 之差 | corridor，x 866–1052，y 230–341 | 97.32 | 125.03 |

门牌亮部 P90 保持在 207.20，暗部 P5 从 109.87 降到 82.17。连接方向仍显示 402-2。两版都实际从 401 进入 402，再穿回 401。门牌更易辨认的判断只依据这组实拍，首玩和低亮度屏幕仍待验证。

### 走廊与首次旋转

M3、Metal、1920 × 1080、FOV 75、SMAA High，开启垂直同步，实测约 60 帧/秒。每次从独立进程和存档开始。固定起点后用移动输入走约 25.33 米，转身回望。每版三次，约 12.75 秒一次。下表中 P95、P99 和峰值取三次里的最大值，长帧按三次合计。[逐次计时](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/metrics/walk.csv)

| 版本 | 帧数 | P95（毫秒） | P99（毫秒） | 峰值（毫秒） | 超过 25 毫秒 | 超过 33.3 毫秒 |
|---|---:|---:|---:|---:|---:|---:|
| 原景 | 2,295 | 17.61 | 17.70 | 33.27 | 3 | 0 |
| 样板 | 2,295 | 17.52 | 17.60 | 35.43 | 2 | 2 |

样板两帧超过 33.3 毫秒，分别为 35.43 和 33.39 毫秒。样本少，还需复测。走廊样板不改旋转逻辑。两版各三次，阶梯教室都从姿态 20 经 Z 轴 −90° 到姿态 11，再经 X 轴 +90° 回到姿态 0。每轮两次落地都站稳了，脚下位置均为 (25.75, −0.09, 0)。阶梯教室的 LT-1 和 LT-2 门牌在仰视时同时可读，换轴后屏幕下方的提示也跟着切换。教程《旋转》三次都能取消并重开，确认后到姿态 1，再穿门进入 X。

下表为[控制器与逐帧日志](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/metrics/actions.csv)的三次中位数，单位为毫秒。分别列出方向检查、构建预览、主相机 CPU 提交时长、控制器开始至主相机结束的时间和从发出按键当帧起连续 8 帧的最大帧时间。几项计时有重叠，不能相加。取消和确认不重建预览，换向沿用换轴时的检查结果。表中留空的项目没有执行。

| 操作 | 方向检查 | 预览构建 | 主相机 | 至主相机结束 | 峰值 |
|---|---:|---:|---:|---:|---:|
| 阶梯教室原景，首次 Q | 2.87 | 5.60 | 1.58 | 31.11 | 50.00 |
| 阶梯教室原景，取消 | — | — | 0.87 | 2.47 | 16.69 |
| 阶梯教室原景，再次 Q | 0.04 | 0.08 | 0.99 | 2.99 | 17.22 |
| 阶梯教室原景，换轴 | 0.04 | 0.12 | 0.90 | 3.53 | 16.69 |
| 阶梯教室原景，换向 | — | 0.05 | 1.26 | 8.14 | 16.91 |
| 阶梯教室原景，确认 Z | — | — | 1.01 | 8.19 | 16.75 |
| 阶梯教室样板，首次 Q | 2.29 | 4.64 | 1.68 | 27.95 | 33.31 |
| 阶梯教室样板，取消 | — | — | 1.01 | 2.66 | 16.69 |
| 阶梯教室样板，再次 Q | 0.03 | 0.06 | 0.99 | 2.84 | 16.74 |
| 阶梯教室样板，换轴 | 0.03 | 0.12 | 0.98 | 3.85 | 17.12 |
| 阶梯教室样板，换向 | — | 0.06 | 1.03 | 7.24 | 16.80 |
| 阶梯教室样板，确认 Z | — | — | 0.94 | 7.38 | 17.40 |
| 教程《旋转》，首次 Q | 5.24 | 5.18 | 1.22 | 33.80 | 49.80 |
| 教程《旋转》，取消 | — | — | 1.72 | 3.51 | 17.28 |
| 教程《旋转》，再次 Q | 0.07 | 0.18 | 1.49 | 4.67 | 17.10 |
| 教程《旋转》，确认 X | — | — | 1.66 | 10.00 | 17.61 |

学校原景第一次实测换向时出现一帧 33.34 毫秒，另外两次未复现。学校样板首次 Q 三次峰值为 33.14、50.01、33.31 毫秒。教程也有近 50 毫秒的峰值。两章再次按 Q 后方向检查和预览构建都明显缩短。主相机回调只覆盖一段 CPU 时间，不能把剩下的时间都归给预览或 GPU。样板没有修改这一流程，本轮也没有单独测量计时工具带来的开销。首次 Q 的差异不能算作样板带来的提速。下一步值得检查两章共用的首次预览对象创建和相机提交前的等待时间。

### 教程重点复测

- [大厅东侧](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/stills/east.csv)沿用 V14 的机位和算法，49 对相邻帧均未跳变超过 60 级，平均绝对变化 0.286。走近的 28 帧里，单列亮度超过 120 的像素最多 4 个。[西侧](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/stills/west.csv)以画面中线为轴镜像取样，49 对相邻帧均未超过 60 级。该区域 50 帧的行峰值中位数都为 186，不能据此判断整个西墙和柱脚完全稳定。近看两侧柱脚时，画面下缘各有一条细白线，需另查来源。
- [《重力》自动主解](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/clips/gravity.mp4)完成三次旋转和两次穿门。[日志](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/retry-1/solve/gravity/run.log)确认箱子落在目标托盘上、压板按下、R-2 通电并可穿过。录像开头能看见移动提示和 E-1 门牌。旋转途中，画面多次只剩墙面，箱子和出口没有始终同框。
- [《过道》自动主解](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/clips/wayback.mp4)完成三次穿门。[日志](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/retry-1/solve/wayback/run.log)确认箱子回到 C 的出生侧。另用[近看与回望](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/review/gate.jpg)检查门牌。进门前能读到 C-2，回望能看见对面的平台，转向另一侧只看见墙板。两个主解都没有触发重试，未覆盖手动重置后的提示和落点。

[四段录像的帧数与时长](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/clips/movies.csv)均按每秒 30 帧计算，逐段核对原始帧数。两段学校录像开头包含进入关卡后的等待，不能直接按影片秒数对齐。

## 教程 16 关

按[章节表](../../Assets/_Project/Resources/Chapters.json)复查 V19 的 64 张实机原图。每关四张，按行排列。[第 1–8 关](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/baseline/tutorial1.jpg) · [第 9–16 关](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/baseline/tutorial2.jpg) · [图片与原始记录对应表](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/baseline/v19-tutorial.csv)

| 区域 | 关卡 | 画面观察与复查重点 |
|---|---|---|
| 教学 | 入口 | 穿门回头能看到 B-1 和扫描提示，提示消失后的辨路仍待验证。 |
| 教学 | 小屋 | HALL-1 在抬高的门台上方，近看两侧柱脚和墙缝。 |
| 教学 | 旋转 | 预览弧线伸到画面上沿，确认后 R-2 落在前墙。对照学校初次选轴。 |
| 教学 | 连接 | H-1 接通后能透过门看到对面。回望能看到 L-1 与红框。 |
| 教学 | 重力 | 旋转后要同时看箱子、托盘和出口是否通电。原路线走到 z=14 受阻，V19 改到 z=12。 |
| 教学 | 包裹 | 红框内可以看见压板。未复测包裹从出库到落地的全程。 |
| 教学 | 过道 | 门牌是 C-2，进入 K 后正面只有墙板。应回头核对通道和箱子的来路。 |
| 教学 | 递归 | 俯视可见深色开口和红边。重连后的舱口未复测。 |
| 教学 | 楼梯间 | 在高处回望，4F 牌接近画面上边缘。 |
| A | 断桥 | 改接后旧门下半部封闭。待从旧连接一侧走近看。 |
| A | 只许箱子 | 从 M 回头可读 PLAYER ONLY。人和箱子同时接近时的遮挡仍待验证。 |
| B | 倾倒 | 压板在近处，E-2 仍有斜纹。待核对通电前后的变化。 |
| B | 两次翻转 | 第一次落到 P 后平视只看到墙板，抬头才看到上方的门。 |
| C | 传送带 | 回望能看到 RETURN 和高门。待复查运箱中途改接。 |
| C | 回廊 | 箱子挡住前方一部分，回看 E-1 仍可辨认。 |
| 结尾 | 外部 | 旋转后门口离开平视范围。待检查连接后的出口和读档。 |

《过道》的[实机门牌](../../Builds/Visual19/Evidence/baseline-f1121728/fix/07/near.png)与[穿门日志](../../Builds/Visual19/Evidence/baseline-f1121728/fix/07/run.log)用两套编号。日志的 `C_01` 指独立门的正面。在[关卡定义](../../Assets/_Project/Data/Levels/Level_C1M_07_WayBack.json)中，南墙的 `C_03` 排在前面。[门号规则](../../Assets/_Project/Scripts/Rooms/DoorLabels.cs)按定义顺序编号，玩家走过的正面显示 C-2。

## 旧版测量复核

- [V19 选轴](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/baseline/v19-q.csv)从脚本发出 Q 的帧开始，取连续 8 帧的最大值。学校三次首按为 50.03、50.00、33.52 毫秒。取消、重新打开和第二次旋转前的 9 次按键均不超过 17.44 毫秒。
- [V14 墙缝](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/baseline/v14-pan.csv)留存 50 个亮度值，49 对相邻帧的平均绝对变化为 0.286 级，超过 60 级的次数为 0。[走近阶段](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/baseline/v14-walk.csv)共 28 帧，单列亮度超过 120 的像素最多 4 个。原录像的 `r1-motion/movie` 目录已缺失。本次只核对了历史 CSV，保留[直接读取原帧失败的记录](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/before.log)。

## 本轮样板与测量方法

四楼普通走廊的北侧有四扇窗，间隔 8.5 米。样板按窗的位置给靠窗地坪和对面墙裙加冷色漫反射，压暗墙脚和 401 标本柜下缘。门牌保留白底、红带、原编号及动态连接，只加深四楼走廊和 401 东门的字色。通过 `-v21Study` 开启，默认关闭。

普通走廊从四楼西端走到东侧，停下回望。大厅、走廊、实验室和阶梯教室之间用脚本分别定位。检查 401 和 402 时，角色先推箱，再实际穿门往返。固定机位用来比较同一块区域。阶梯教室计时从初始倾斜姿态开始，依次按 Q、Q 取消、再按 Q、V 换轴、A 换向、R 确认，再按 Q、R 转回。教程《旋转》从入口步行进 R，按 Q、Q、Q、R。

方向检查测正反两次可行性判断。预览构建测选轴和绘制线条所需的数据与对象。主相机计时用 URP 的开始与结束回调，记录该次主相机的 CPU 时间，含其他场景物体，无法单独推算预览的 GPU 时间。输入峰值沿用 V19 的 8 帧窗口。控制器接到命令后的 8 个帧间隔另存，不与输入窗口混用。固定步长录像只看画面。

## 复现

在工程根目录使用配有 NumPy 和 OpenCV 的 Python 3，另备 ffmpeg、ffprobe。先用 [prepare.py](../../Tools/Visual21/prepare.py) 注入已关闭的 `Builds/Visual22/StudyProject`，一起应用 [V22 的公共计时与存档补丁](../../Tools/Visual22/prepare.py)，然后按项目流程构建。不要对主工程注入。已有联合实测包时可直接用以下命令，每次新建输出目录。

```zsh
set -eu
T="$PWD/Tools/Visual21"
P="$PWD/Builds/Visual22/v22.0-parallel1/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$(mktemp -d "$PWD/Builds/Visual21/Evidence/check-XXXXXXXX")"
python3 -B "$T/test_v21.py" -v
python3 -B "$T/archive.py" "$O/baseline"
zsh "$T/run.zsh" "$P" "$O"
zsh "$T/retry.zsh" "$P" "$O" --check
zsh "$T/retry.zsh" "$P" "$O"
python3 -B "$T/analyze.py" "$O/retry-1" "$O/metrics" timings
python3 -B "$T/analyze.py" "$O/retry-1" "$O/stills" images
python3 -B "$T/regions.py" "$O/retry-1" "$O/stills/regions.csv"
python3 -B "$T/contact.py" "$O/retry-1" "$O/review"
python3 -B "$T/analyze.py" "$O/retry-1" "$O/clips" movies
```

首批的 `time/base1`、`time/study1`、`time/rot1`、`time/study2`、`film/base`、`shots/study` 和 `solve/wayback` 都曾失焦，全部排除。七份记录均在第一次补测通过，连同首批有效的十份，共计十七份。[原始排除清单](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/invalid/dirs.txt) · [逐份取舍](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/retry-1/selection.tsv)

即使日志记有 PASS，只要出现失焦，也不计入对照。`retry.zsh --check` 只核对数据。去掉 `--check` 后，脚本为每个无效样本另开进程，最多补三次。`retry-1/selection.tsv` 记录来源，`attempt1` 到 `attempt3` 各自保留存档与输出。汇总目录通过相对链接引用有效样本。

[本轮目录](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/)中的 `preflight/tests.log` 记录六项离线检查，包括隔离保护、插入前后的控制器差异、路线参数、东墙原路线、走廊几何和分位数算法。新增补测参数检查后，[七项离线检查](../../Builds/Visual21/Evidence/tutorial-fb8b2cd2/checked.log)全部通过。
