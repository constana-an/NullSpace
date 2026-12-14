# V25《致牛顿》回昼时的影桥计算

2026 年 12 月 13 日，基底 `8cb01e5e`，[同包对照 v25.0-r1](../../Builds/Visual25/v25.0-r1/)，关卡 `Level_C5_Monument`。

**保留 `-v25Newton` 供复测，默认关闭。** 首轮从 S4 回到白天的 H1 时，原版有约 85% 至 87% 的时钟切换时间花在重算影桥可走区域。试验版复用上一次白天的计算结果，三次都把这一步降到 1 毫秒以内。两组在其他路段的帧时间也相差很大。试验版夜间转镜时还出现过 197.29 毫秒的停顿，不能按回昼峰值的降幅估算整段收益。

## 首轮六次回昼对照

[计时路线](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/time.json)先用脚本点亮门锁，定位到 D1，按 W 穿门入夜。进入 H1 后跳过穹顶动画，操作把手转动镜子。再定位到 S4，按 W 从南门回 H1，确认到达后再测 3 秒。两次穿门都用移动输入，路段之间用定位。与 [V23](Visual23.md) 相比，本轮略去东区连接和长时间仰望，不能跨版直接比较全程耗时。

[设备](../../Builds/Visual25/Evidence/pass-8cb01e5e/device.txt)为 Apple M3，Metal，1920 × 1080，FOV 75，SMAA High，开启垂直同步。[六次计时和两次截图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton.log)均另开进程、存档和输出目录。计时开 `-v23Trace`，试验组另开 `-v25Newton`。各次都通过焦点、过门、所在房间和未跌落检查，慢样本全部保留。

按运行顺序列出[回昼事件](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/summary/events.csv)及[分段记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/summary/phases.csv)。时间单位为毫秒。下一帧指执行 `Clock.Set` 后下一次 Update 读到的帧间隔。峰值取整个穿门段。长帧按游戏的 `over33` 统计，阈值为 1/30 秒。

| 组别 | 计算格子 | Clock.Set | 下一帧 | 回昼峰值 | 回昼长帧数 | 随后 3 秒长帧数 |
|---|---:|---:|---:|---:|---:|---:|
| 原版 1 | 12.15 | 14.29 | 39.35 | 39.35 | 1 | 0 |
| 试验 1 | 0.71 | 4.03 | 34.05 | 34.05 | 2 | 0 |
| 试验 2 | 0.98 | 6.63 | 49.95 | 49.95 | 10 | 6 |
| 原版 2 | 38.18 | 43.66 | 100.05 | 100.05 | 26 | 36 |
| 原版 3 | 47.18 | 55.27 | 133.17 | 133.17 | 27 | 32 |
| 试验 3 | 0.47 | 2.62 | 33.32 | 55.38 | 13 | 11 |

回昼峰值中位数为 100.05 → 49.95 毫秒。[试验 3](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/time/newton3/run.log) 的峰值在切换后第 9 帧，其余五次都在下一帧。第一对的峰值只相差 5.30 毫秒，试验版回昼多了一帧超过 1/30 秒。原版第 2、3 次在回昼后 3 秒里仍分别出现 36、32 个长帧，这段时间没有再次重算影桥。设备没有返回有效的 GPU 耗时。稳定负载下的实际收益仍需复测。

## 时间花在哪里

[分项计时](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/summary/medians.csv)取切换当帧的三次中位数，单位为毫秒。各项用单调时钟记录调用起止，包含下层调用和期间的等待。各行不能相加。

| 调用 | 原版 | 试验 |
|---|---:|---:|
| Clock.Set | 43.660 | 4.033 |
| 更新谜题状态 | 43.279 | 3.730 |
| 切换镜子和影桥 | 42.446 | 3.150 |
| 计算影桥可走格子 | 38.176 | 0.713 |
| 更新碰撞体 | 1.618 | 0.668 |
| 更新影桥遮罩 | 2.580 | 1.741 |
| 重算光束 | 0.705 | 0.483 |
| 通知画面和声音组件 | 0.380 | 0.303 |

[隔离补丁](../../Tools/Visual25/Newton/prepare.py)为每块影桥保存最近一次白天的格子和碰撞矩形。复用前先确认影桥白天可见，再比对模型、镜面角度、光向，以及投下阴影的箱子的数量、位置和尺寸。任何一项变化都会触发重算。转镜预览和夜间都走原算法。碰撞体仍在同一帧更新，遮罩照常上传。没启用 V23 的探针查找缓存或门牌提亮。

[逐段计数](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/review/stalls.csv)显示，转镜后回昼每次都处理 8 块影桥，试验组每次复用其中 3 块。入夜和转镜均未命中。入夜峰值中位数为 66.63 → 66.62 毫秒。试验 3 在松开 D 附近的[第 709 至 712 帧](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/time/newton3/v23.csv)连续出现 142.03、148.01、148.32、197.29 毫秒的帧间隔。回昼发生在第 820 帧，这次转镜停顿的原因仍待查。

## 核对桥面和脚下的碰撞

[画面路线](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/views.json)保持镜面初始角度，分别在入夜和回昼后拍入口、桥面、中央平台、回望和镜面。两组共 20 张原图，十对机位的坐标与着地状态相同。试验组另开 `-v25NewtonAudit`，每次复用时都调用原算法逐格、逐矩形核对。单看回昼这次，6 块影桥共 228,864 个格子、203 个矩形全部相同。[重算明细](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/review/audit-by-stage.csv)另列初始化时的 6 次检查。计时组每次转镜后复用 3 块，未额外重算。

| 原图 | 原版 | 试验 |
|---|---|---|
| 夜间回望南桥 | [回望](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/views/base/return.png) | [回望](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/views/newton/return.png) |
| 回昼桥面 | [桥面](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/views/base/day-bridge.png) | [桥面](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/views/newton/day-bridge.png) |
| 回昼镜面 | [镜面](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/views/base/day-mirror.png) | [镜面](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/views/newton/day-mirror.png) |

回望时，桥边铜线与门框位置一致。白天桥面中央的接缝、投影轮廓未见明显变化。[整图差异](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/summary/images.csv)主要来自底部教学提示。夜间原版提示对齐线条，试验版提示转镜。白天桥面原版没有提示，试验版仍显示转镜提示。原因尚未确认。把底部提示区域（横坐标 643 至 1274，纵坐标 912 至 957）单列后，按 RGB 任一通道差值大于 5 统计，[区域外差异](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/review/regions.csv)夜间每张最多 15 个像素，白天最多 986 个，集中在镜面机位。本次没有检查低亮度实屏，也没有录制切换时镜中天空的连续变化。

## 复现

在仓库根目录使用[同一可执行文件](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/player.json)。[采样脚本](../../Tools/Visual25/Newton/run.zsh)会依次启动六次计时和两次截图。中断后可用同一输出目录续跑，失焦等失败样本留在 `rejected/`。[离线脚本](../../Tools/Visual25/Newton/report.py)需要 NumPy 和 OpenCV。只复核原始数据时，跳过采样，把 `O` 指向[本轮目录](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton/)，为两项分析另选空目录。

```zsh
P="$PWD/Builds/Visual25/v25.0-r1/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$(mktemp -d "$PWD/Builds/Visual25/Evidence/Newton-XXXXXXXX")"
T="$PWD/Tools/Visual25/Newton"
PY="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
zsh "$T/run.zsh" "$P" "$O"
"$PY" -B "$T/report.py" report "$O" "$O/summary"
"$PY" -B "$T/report.py" review "$O" "$O/review"
```

## 同包补测

[补测](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2.log)仍用 [v25.0-r1](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/player.json)，可执行文件的 SHA-256、计时和画面路线都与首轮相同。另开六次计时和两组截图，全部通过原有检查。两轮分开统计。[回昼明细](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/summary/events.csv)和[分项中位数](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/summary/medians.csv)的单位为毫秒。

| 组别 | 计算格子 | Clock.Set | Unity 上报的回昼峰值 | 回昼后 3 秒峰值 |
|---|---:|---:|---:|---:|
| 原版 1 | 12.74 | 14.70 | 33.34 | 33.28 |
| 试验 1 | 0.49 | 2.78 | 16.67 | 16.67 |
| 试验 2 | 0.69 | 4.17 | 49.97 | 17.69 |
| 原版 2 | 19.99 | 24.34 | 50.00 | 50.02 |
| 原版 3 | 22.51 | 25.50 | 50.00 | 17.63 |
| 试验 3 | 0.59 | 5.51 | 33.30 | 17.62 |

**回昼计算的收益可以复现。** 三次试验各复用 3 块影桥，格子计算的中位数从 19.99 降至 0.59 毫秒，`Clock.Set` 从 24.34 降至 4.17 毫秒。[入夜峰值](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/summary/phases.csv)中位数两组均为 33.37 毫秒。首轮转镜时的 197.29 毫秒停顿未重现，补测转镜最高 49.94 毫秒。

**回昼帧时间仍有一份记录存疑。** Unity 上报的峰值中位数从 50.00 降到 33.30 毫秒。但[试验 1](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/time/newton1/run.log) 回昼和随后 3 秒共 271 帧，`Time.unscaledDeltaTime` 每帧都记为 16.66662 毫秒。对照[脚本的实际等待条件](../../Assets/_Project/Scripts/Puzzles/BuildTour.cs)，回昼段按 `Time.realtimeSinceStartup` 至少等待 1.8 秒，100 帧只累计了 1.667 秒。之后等待 3 秒，171 帧只累计了 2.850 秒。按[实时时钟分秒计数](../../Assets/_Project/Scripts/Rendering/FrameTimeProbe.cs)，第 16 秒只有 52 帧。

[两轮时钟核对](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/compare/clocks.csv)保留了这次异常。两轮都只用 `Stopwatch` 量各次调用，没有记录逐帧的单调时间戳，无法还原缺少的时间落在哪几帧。其余两对的回昼峰值分别只差 0.03 毫秒和 16.70 毫秒。下一轮应同时记录 `-v22Trace` 的逐帧时间戳并核对转镜、移箱和读档后的碰撞结果。默认仍关闭 `-v25Newton`。

**教学提示的差异没有重现。** [补测的十对截图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/compare/prompts.csv)在底部提示区逐像素相同。夜间回望都显示对齐线条的提示，白天桥面都没有提示。[整图对照](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/summary/images.csv)中，差异最多的仍是白天仰看镜架的机位，任一通道差值大于 5 的像素有 1,058 个。[原版](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/views/base/day-mirror.png)和[试验版](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/views/newton/day-mirror.png)的镜架轮廓一致。另行回昼时，[6 块影桥](../../Builds/Visual25/Evidence/pass-8cb01e5e/Newton2/review/audit-by-stage.csv)的 228,864 个格子和 203 个碰撞矩形再次全部吻合。

在仓库根目录运行以下命令可复核补测和两轮差异，输出写入新目录。

```zsh
R="$PWD/Builds/Visual25/Evidence/pass-8cb01e5e"
D="$(mktemp -d "$R/Newton-review-XXXXXXXX")"
PY="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
A="$PWD/Tools/Visual25/Newton/report.py"
"$PY" -B "$A" report "$R/Newton2" "$D/summary"
"$PY" -B "$A" review "$R/Newton2" "$D/review"
"$PY" -B "$A" compare "$R/Newton" "$R/Newton2" "$D/compare"
```
