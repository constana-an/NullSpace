# V23 《致牛顿》夜厅与回昼

2026 年 12 月 13 日。门牌和探针缓存均未设为默认。联合试玩包 [v22.0-parallel1](../../Builds/Visual22/v22.0-parallel1/) 从 `fb8b2cd2` 构建。[本轮证据](../../Builds/Visual23/Evidence/newton-fb8b2cd2/) · [复跑脚本](../../Tools/Visual23/run.zsh)

## 夜间门牌

[原版回望](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/views/base/return.png) · [门牌试验](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/views/plate/return.png) · [放大看门号](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/plate/crops.png) · [日夜镜面和穹顶](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/plate/dome.png)

从镜台回望，左侧月门的 H1-5、正前方南门的 H1-1 原先都压在深灰底板上。试验只增加底板接收的环境光，保留刻字的暗面和金属边。两块门牌的字号和位置没动。日夜切换时，门内预览也使用对应时段的底板参数。亮度数据见[定点读数](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/plate/regions.csv)。

| 夜间门牌 | 亮度中位数 | 明暗跨度 | 35% 模拟亮度中位数 |
|---|---:|---:|---:|
| 南门 | 60.41 → 105.36 | 38.08 → 75.85 | 34.04 → 63.06 |
| 月门 | 39.52 → 64.67 | 81.53 → 70.92 | 20.55 → 36.79 |

放大图上排为原版，下排为试验。南门的刻字比原来醒目，月门的底板也亮了，但月门取样区的明暗跨度反而缩小。低亮度实屏尚未验证，不能据此断定玩家更容易认路。

[19 个固定机位](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/plate/frames.csv)中，桥沿、黄铜刻度、深坑和夜空的亮度中位数分别保持在 80.12、145.16、1.00、40.34。回到白天后，南门和月门的读数仍为 88.49、211.56。[从入口看镜台](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/plate/bridge.png)，镜面里能看到夜间的穹顶星点，回昼后镜面和大厅都转亮。这里只核对了固定视角，切换过程中镜中天空是否逐帧一致仍待验证。

[原版录像 19.93 秒](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/film-check/base.mp4) · [门牌试验 19.57 秒](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/film-check/plate.mp4) · [逐段亮度检查](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/film-check/flash.csv)。两段都从镜头接管前 28 帧开始，保留抬头、回望和走向南门的过程，未改变播放速度。两版接管前 28 帧和随后 294 帧均无亮闪。抬头时最大相邻帧亮度差为 5.93、5.90。片尾相差 11 帧，回望按动作比对。

## 计时与取舍

M3，Metal，1920 × 1080，SMAA High，FOV 75，60 Hz 垂直同步。每次单独启动进程、存档和输出目录。计时不录像、不截图。两项独立试验均与同批原版比较。[分段统计](../../Builds/Visual23/Evidence/newton-fb8b2cd2/summary/phases.csv) · [逐次计时](../../Builds/Visual23/Evidence/newton-fb8b2cd2/summary/timing.csv) · [事件帧](../../Builds/Visual23/Evidence/newton-fb8b2cd2/summary/events.csv) · [事件前后逐帧](../../Builds/Visual23/Evidence/newton-fb8b2cd2/summary/windows.csv)

14 次有效计时，共 112 段、21,702 帧。下表取各段最长帧的中位数，单位为毫秒。缓存组每版 4 次，门牌组每版 3 次。长帧按 BuildTour 的原始阈值 1/30 秒统计。

| 试验 | 入夜 | 连接 | 回昼 | 八段最差 P95 |
|---|---:|---:|---:|---:|
| 缓存探针所属房间 | 33.355 → 33.390 | 17.625 → 17.800 | 33.380 → 33.335 | 17.93 → 17.69 |
| 提亮夜间门牌 | 33.40 → 33.38 | 17.66 → 17.78 | 33.38 → 49.96 | 17.66 → 17.67 |

回昼时，14 次中有 13 次在时钟切换后的下一次更新读到该段最长帧。下表取动作发生当帧的 CPU 耗时中位数。前三行包含在到达事件中，各列不能相加。

| 回昼当帧，毫秒 | 缓存组原版 | 缓存试验 | 门牌组原版 | 门牌试验 |
|---|---:|---:|---:|---:|
| 昼夜时钟切换及回调 | 14.588 | 15.347 | 13.741 | 23.189 |
| 大厅外壳和材质切换 | 0.073 | 0.078 | 0.069 | 0.083 |
| 探针查找和入队 | 0.041 | 0.004 | 0.038 | 0.049 |
| 门内预览，含还原 | 0.346 | 0.435 | 0.372 | 0.344 |
| 反射探针更新 | 2.371 | 2.633 | 2.285 | 2.565 |
| 镜面渲染调用合计 | 0.473 | 0.438 | 0.426 | 0.446 |

**缓存未采用。** 回昼时，查找和入队的耗时中位数只省了约 0.037 毫秒。两版回昼都出现过约 50 毫秒的长帧。缓存试验还有一次连接段峰值为 41.77 毫秒，出现在连接后第 3 次更新。该段镜面提交次数为零，门内预览单帧最多 3.58 毫秒。[缓存组画面对照数据](../../Builds/Visual23/Evidence/newton-fb8b2cd2/study/frames.csv)

**门牌只留试验。** 原版回昼三次峰值为 33.83、33.38、33.33 毫秒，门牌试验为 50.00、49.96、34.35 毫秒。门牌组回望段的最差 P95 从 17.66 变成 17.64 毫秒，日常回望未见稳定性能收益。两次较慢的回昼都伴随时钟回调变慢。大厅材质切换记录的差值不足 0.02 毫秒，不能把整段损失归因于门牌。设备未返回有效 GPU 时间。下一次先拆分 `Clock.Set` 的回调，分别量变形体更新、物理同步、光束重算、电路和渲染通知，保留原有执行顺序。

首次尝试的 `time/study1` 启动时失焦，连同 `time/base1` 不纳入统计。补跑期间又有 5 次 `study2` 与其他工程活动重叠，保留在 [retry-1/rejected](../../Builds/Visual23/Evidence/newton-fb8b2cd2/retry-1/rejected/)。[门牌组首次 plate5](../../Builds/Visual23/Evidence/newton-fb8b2cd2/rejected/time-plate5-HAfjubz6/plate5/run.log) 的抬头耗时日志为 9.9 秒，未通过沿用的 9.8 秒检查。该次回昼峰值 50.02 毫秒，未计入主表。有效计时取 `retry-1/time` 的第 1–3 对和 `time` 的第 4 对缓存试验、第 5–7 对门牌试验。每次都核对焦点、场景、日夜切换、E3 放大、连接结果和有效帧数。

## 先复核旧版

按 [V16](Visual16.md) 原口径核对 r2 的 [48 段计时](../../Builds/Visual23/Evidence/newton-fb8b2cd2/offline2/v16-recheck.csv)。每版首跑单列，取其余五次的最长帧中位数。入夜 33.36 毫秒，连接 33.30 毫秒，S4 回 H1 白天 50.01 毫秒。回昼最慢的一帧为 66.71 毫秒，同一段镜面 CPU 单次提交最多 0.587 毫秒。两项计时口径不同，现有数据还不能定位卡顿原因。

[V19 夜厅三次 90 秒](../../Builds/Visual23/Evidence/newton-fb8b2cd2/offline2/v19-recheck.csv)共复核 16,195 帧，最差 P95 为 17.14 毫秒。三次最长帧分别为 33.51、17.76 和 25.09 毫秒。这条路线等镜头交还控制后才开始计时，不含回昼。第一次复核把计时起点前一帧也算进来，帧数检查失败。[失败记录](../../Builds/Visual23/Evidence/newton-fb8b2cd2/offline/recheck.log)保留，改为从起点的下一帧开始后，帧数、总时间、P95、P99、峰值都与 V19 一致。

[V16 定点读数](../../Builds/Visual23/Evidence/newton-fb8b2cd2/offline2/regions.csv)原有 22 项均与旧表一致。从夜厅镜台回望，左侧月门的门牌底色偏暗。新增两块门牌的取样区。南门横向取 931–988 像素，月门取 136–189 像素，纵向都取 297–327 像素。以 1920 × 1080 原图左上角为原点，先把 sRGB 转到线性空间，按 0.2126 R + 0.7152 G + 0.0722 B 加权，再转回 0–255。区域中位数反映明暗，P95 减 P5 反映明暗跨度。取样区含文字，不能代替玩家辨认门号的结果。

V16 r2 两块门牌的中位数分别为 60.41、39.52。线性亮度乘 0.35 后分别为 34.04、20.55。该项仅为模拟，未改设备亮度。低亮度实屏的找路结果仍待验证。已按 V16 r2 的[逐帧亮度记录](../../Builds/Visual23/Evidence/newton-fb8b2cd2/offline2/r2-flash.csv)核对接管前 28 帧和抬头时的 294 帧，均无亮闪。没有播放早期闪烁录像。

## 独立试验

- `-v23Plate` 只调 H1 夜间月门和南门的门牌底板。沿用原材质，将环境光系数乘以 2.45，上限为 4。白天和白天门内预览时恢复原有参数。不改文字、桥沿、星空、曝光和谜题光路。
- `-v23Study` 在固定的反射探针初始化时记下所属房间，减少切换时沿物体层级重复查找的次数。探针仍按原顺序和原分辨率更新。与门牌试验分开运行。
- `-v23Trace` 记录每帧的 CPU 时间和调用次数。每段结束后保留原计时，全部动作结束后再把数据写入 `v23.csv`。每个样本独立启动，有自己的进度目录。录像、静帧和计时分开。

`Arrival` 从穿门到达事件开始，包含昼夜时钟切换 `Clock`。`Hall` 包括大厅外壳、材质、照明和门内预览所需的临时切换。`Lookup` 包括探针查找和入队。`Preview` 包括门内景布置、提交 `PreviewSubmit` 和还原。`Probe` 是反射探针更新，`Mirror` 是镜面渲染调用，`Link` 是房间图连接。这些区间互有嵌套，不能把各列相加。第 N 帧记录当次更新读到的帧间隔，`nextDelta` 是下一帧读到的间隔，垂直同步和渲染队列也会影响时间。

## 结局和继续存档

[联合回归的第一组 PlayMode 结果](../../Builds/Visual22/Evidence/parallel-fb8b2cd2/verify/TestResults/PlayMode-shard1.xml)中，`LevelC5FlowPlayTests` 和 `LevelC5OutroPlayTests` 的白天穹顶、夜间终幕、两种顺序完成结局、返回大厅、从主菜单继续和保留星数等用例均通过。这组测试使用默认开关。仍需在低亮度实屏检查南桥辨路，连续转头时核对镜中天空。

## 复现

在独立工程构建前运行 `python3 -B Tools/Visual23/prepare.py "$W"`，`W` 指向隔离副本。也可以直接使用本次联合包。下面的命令从工程根目录执行。图像分析需要 OpenCV 和 NumPy，转码需 FFmpeg。每次复测用新目录。

```zsh
set -eu
T="$PWD/Tools/Visual23"
P="$PWD/Builds/Visual22/v22.0-parallel1/NullSpace.app/Contents/MacOS/NULL SPACE"
D="$(mktemp -d "$PWD/Builds/Visual23/Evidence/newton-XXXXXXXX")"
A="$D/retry-1"
zsh "$T/run.zsh" "$P" "$A"
zsh "$T/run.zsh" "$P" "$D" extra
zsh "$T/run.zsh" "$P" "$D" plate
python3 -B "$T/analyze.py" "$A" "$A/cache" cache
python3 -B "$T/analyze.py" "$D" "$D/extra" extra
python3 -B "$T/analyze.py" "$D" "$D/sign" plate
python3 -B "$T/readings.py" "$A" "$A/plate" plate
python3 -B "$T/readings.py" "$A" "$A/film-check" film
python3 -B "$T/export.py" "$A" "$A/film-check"
```

本次的[汇总脚本](../../Builds/Visual23/Evidence/newton-fb8b2cd2/summary.py)按上述目录结构取样，复制到新输出根目录后，在工程根目录执行 `python3 -B "$D/summary.py"`。另留[本机画面检查命令](../../Builds/Visual23/Evidence/newton-fb8b2cd2/check-visual.zsh)，其中的路径和回归标志属于本次运行。

计时路线沿用 V16 的 195 条指令。脚本恢复三把锁，按 W 从 D1 进 H1，定位到夜厅触发抬头，转向镜面，用 E、D 操作镜柄，再定位回望南桥。脚本另定位 E3，放大、连接 E4，最后定位 S4，按 W 进 H1 回昼。连接不含选门界面。相机定位和恢复闩锁均属布景，不计作玩家完整解谜。录像沿用 V16 的 154 条指令，30 fps，JPEG 质量 95。转码前复核上部亮度，超限时停止导出。
