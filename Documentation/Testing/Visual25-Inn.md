# V25《雪宿》夜间客房转身

2026 年 12 月 13 日，基底 `8cb01e5e`，[同包对照 v25.0-r1](../../Builds/Visual25/v25.0-r1/)，关卡 `Level_C6_SnowInn`。

**保留原接触影，不开 `-v25Inn`。** 两组都开 [V24 门槛光](Visual24.md)（`-v24Study`）。试验版在木箱下方逐帧检测地面，只有落点、法线、父物体变换、影子尺寸和浓度都与上一帧相同时，才跳过对影子位置、大小和材质的重复写入。客房转身时，六个接触影组件合计每帧耗时的中位数从 0.0236 降到 0.0201 毫秒，但转身超过 25 毫秒的帧从 2 帧增至 8 帧。三次对照不足以判定变慢的原因，也没有证据表明这项改动能缓解卡顿。

## 走进客房，再转身回来

[计时路线](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/timing/route.json)与 V24 相同。黄昏从门庭经雪院进大厅，在大厅转身往返。脚本切到夜间，把角色放在二楼东门前，按移动键进客房，停 0.6 秒。镜头用 180 帧从 90° 转到 270°，再走回二楼，最后转回 90°。下表只看客房内的第一次转身。每次进出客房都核对房间，最后确认全程没有跌落。没有走完客房支线，也没有改动谜题、切章或冰面。

在 [Apple M3](../../Builds/Visual25/Evidence/pass-8cb01e5e/device.txt) 上用 Metal，1920 × 1080，视野 75°，SMAA High，开启垂直同步。每次启动都使用独立存档和输出目录。计时不截图、不录像。[采集记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn.log)中，原版第一次尝试在 4.048 秒失焦，试验版第二组首次尝试启动就失焦，穿门超时。两次都[保留原始输出](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/rejected/)后重跑。所有有效慢样本均计入。

[逐次数据](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/report/summary.csv)按运行顺序排列。帧时单位为毫秒。25 毫秒用于找出接近两次刷新的帧，另列游戏采用的严格大于 1/30 秒的帧数。

| 组别 | P95 | P99 | 峰值 | 峰值偏航 | 超过 25 毫秒 | 超过 1/30 秒 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 原版 1 | 17.57 | 17.64 | 33.32 | 96.6° | 1 | 0 |
| 试验 1 | 16.80 | 17.58 | 34.24 | 269.1° | 1 | 1 |
| 试验 2 | 17.31 | 33.35 | 33.39 | 191.0° | 2 | 2 |
| 原版 2 | 16.75 | 17.64 | 32.40 | 144.8° | 1 | 0 |
| 原版 3 | 16.92 | 17.53 | 17.73 | 257.1° | 0 | 0 |
| 试验 3 | 16.99 | 33.36 | 33.46 | 201.8° | 5 | 4 |

[三次中位数](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/report/medians.csv)以每次独立计算的结果为准。各组转身 540 帧，P95 从 16.92 变为 16.99 毫秒，P99 从 17.64 变为 33.35 毫秒。若看整段客房往返，原版 1,768 帧中有 35 帧超过 25 毫秒，试验版 1,802 帧中有 8 帧。原版有 33 帧集中在[第一次有效采样](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/timing/base1/run.log)的转身以外，其中 29 帧同时记录到门内景捕获。该次在大厅也出现 50.38 毫秒的峰值。全段差异受这一次影响很大。

## 长帧发生时做了什么

[逐帧数据](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/report/guest.csv)用工作帧 `workFrame` 对应下一次 Update 读出的间隔 `nextMs`。[长帧前后记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/report/windows.csv)还保留了每次转身峰值附近的样本。相机分项计的是渲染管线开始到结束回调之间的时间，可能与其他分项重叠，不能相加当作整帧耗时。

- V24 两次在 27.23 秒附近出现长帧。这次[原版第 2 次](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/timing/base2/run.log)在 27.18 秒、144.8° 记录到 32.40 毫秒，[试验第 3 次](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/timing/study3/run.log)在 27.20 秒、133.6° 记录到 33.36 毫秒。后一次在 200° 至 205° 还连续出现四帧超过 33 毫秒，不能把问题限定在一个角度。
- 两组每次往返都有 168 次 `renderBegin`，六次客房转身期间都没有门内景捕获。试验组在转身时跳过了 3,240 次重复写入。十个超过 25 毫秒的转身帧中，接触影最多用 0.0692 毫秒，门内景脚本最多用 0.2521 毫秒，相机回调区间最长 2.4674 毫秒。没有一帧在当帧观察到第 0 代垃圾回收计数增加。这项计数不能排除增量回收的开销。
- 六次计时均未取得 GPU 帧时。表中 `gpu`、`cpu`、`main`、`render`、`present` 的零值表示没有对应的 FrameTiming 样本。长帧原因仍未确定。后续若复查，优先补齐渲染线程、GPU 和等待显示的时间，并把穿门和转身分开统计。

## 固定机位复核

[两次截图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/shots/)各取七个机位。两版记录的角色坐标一致，均已着地。[逐图差异](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/report/images.csv)以 8 位 RGB 计算，`over4` 指任一通道差值大于 4 的像素数。

| 机位 | 原接触影 | 跳过重复写入 | 核对结果 |
| --- | --- | --- | --- |
| 黄昏大厅侧面 | [原图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/shots/base/duskSide.png) | [试验图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/shots/study/duskSide.png) | 左侧木箱及下方榻榻米未见变化。横坐标 0 至 703 的像素逐点相同。 |
| 客房 142° | [原图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/shots/base/turn142.png) | [试验图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/shots/study/turn142.png) | 纸门、灯座和“闭”字门牌位置一致，单通道最大差值为 2。 |
| 客房 149° | [原图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/shots/base/turn149.png) | [试验图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/shots/study/turn149.png) | 差异落在闭门门框范围内，6 个像素超过 4。 |
| 回望二楼 270° | [原图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/shots/base/turn270.png) | [试验图](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/shots/study/turn270.png) | 两侧纸门里能看到不同的雪点。全图有 25,119 个像素超过 4，画面底部含门槛的 366 行逐点相同。 |

客房 90° 和 180° 两个机位的前后截图均逐像素相同。静帧只能确认这些机位。没有推箱、让箱子落下或录制本轮转身过程，不能据此判断移动中的接触影是否稳定。

## 复现

从工程根目录运行。[采集脚本](../../Tools/Visual25/Inn/run.zsh)要求输出目录尚不存在，先做六次计时，再做两次截图。两组都开 `-v24Study -v22Trace -v25TraceInn`，仅试验组另加 `-v25Inn`。[可执行文件校验值](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/player.sha256)和[分项计时代码](../../Tools/Visual25/Inn/Inn25.cs.txt)随证据保留。

```zsh
T="$PWD/Tools/Visual25/Inn"
P="$PWD/Builds/Visual25/v25.0-r1/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$(mktemp -d "$PWD/Builds/Visual25/Evidence/Inn-XXXXXXXX")/run"
PY="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
zsh "$T/run.zsh" "$P" "$O"
OPENBLAS_NUM_THREADS=1 "$PY" -B "$T/analyze.py" "$O" "$O/report"
```

只复核[本轮数据](../../Builds/Visual25/Evidence/pass-8cb01e5e/Inn/)时，跳过采集，给[分析脚本](../../Tools/Visual25/Inn/analyze.py)传入现有证据目录和一个尚不存在的报告目录。脚本使用 NumPy 和 Pillow。
