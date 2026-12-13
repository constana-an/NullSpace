# V24《雪宿》客房来路和冰道霜条

2026 年 12 月 13 日。基线 `fb8b2cd2`，共用独立试玩包 `v22.0-parallel1`。**推荐单独试玩门槛光，冰面保留原版。** 在[独立包](../../Builds/Visual22/v22.0-parallel1/)中用 `-level Level_C6_SnowInn -aa smaa-high -v24Study` 进入。`-v24Ice` 只用于复现未通过的霜条试验。两项默认关闭。没有改动正式场景、碰撞、谜题、存档规则或切章流程。

## 从庭院回到大厅，再走夜间客房支路

[三幕门槛对照](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/sill.jpg) · [斜看和回望](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/side.jpg) · [同机位读数](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/interior.csv)

大厅和客房并不直接相通。黄昏先从门庭穿过庭院，进大厅后回望通往庭院的西门。脚本再通过章节原有的换幕接口切到夜间，从二楼东门走进客房，朝纸门看，再从客房走回二楼。天亮后这条支路关闭，复查同一扇东门。脚本在各幕之间切换，在固定机位前定位角色。这些画面不代表从头走通了整章。

候选在大厅西门下加了一小片偏冷的光，二楼东门和客房西门则只在夜间加暖光。只调已烘焙的房间表面，不加实时灯光，避开灯架、纸门和冰面。比较时固定分辨率 1920 × 1080、视野 75°、SMAA High。从左上角按零起算，取截图横向 885–1034 的 150 × 64 像素区域。大厅、二楼和客房的起始行分别为 704、752 和 806。亮度为画面 8 位通道的 0.2126 R + 0.7152 G + 0.0722 B。

[两版](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/interior/)各拍 12 张。对照图左栏是原版，右栏是门槛光候选。第一张图从上到下依次是下表六个机位。两版的角色坐标相同，均已着地。第二张图里的客房进门和返回二楼两张是走动后的落点，前后相差 7 厘米，只用来观察遮挡。

| 地点 | 原版亮度 | 候选亮度 |
|---|---:|---:|
| 黄昏，大厅望向雪院 | 72.955 | 101.217 |
| 夜间，大厅望向雪院 | 33.589 | 79.077 |
| 天亮，大厅望向雪院 | 113.916 | 131.455 |
| 夜间，二楼望向客房廊 | 61.583 | 92.260 |
| 夜间，客房回望二楼回廊 | 48.692 | 75.576 |
| 天亮，二楼客房廊入口关闭 | 107.055 | 107.055 |

夜间回望[雪院门](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/interior/study/nightSide.png)，门前能看清两块榻榻米的接缝，右侧矮凳在通道外。黄昏时左侧还有木箱，未挡住门口。二楼东门的暖光只照到门前一小段。进[客房](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/interior/study/paper.png)可见纸门和灯座，回头能看到[二楼回廊门牌](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/interior/study/side.png)。天亮后面向同一扇东门，[门牌变成“闭”](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/interior/study/closed.png)，取样区 9,600 个像素的 RGB 与原版逐点相同。能否让首次游玩的玩家更快认出来路，留给 V25 实测。

[试玩门槛光](../../Builds/Visual22/v22.0-parallel1/24-雪宿门槛.command)从章节入口进入。另录了[原版 21.20 秒](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/walk/base/play.mp4)和[样板 22.67 秒](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/walk/study/play.mp4)。脚本切到夜间后定位一次，此后连续走进客房，回头穿门返回二楼。两片均为 1920 × 1080、每秒 30 帧，分别为 636 帧和 680 帧。包含切换和定位过程，不能按片长判断性能。

本轮走过了客房第一间的入口和回程，没有解完整条支线。庭院旧脚印、支路新脚印、浴池窗影和蒸汽沿用 [V17](Visual17.md)，这次没有逐项重新拍摄验收。

## 冰道两侧的木框

[V12 r10b 数据](../../Builds/Visual12/Evidence/03-ice/r10b-67340c4f/rounds.csv)和 [V17 复测](../../Builds/Visual17/Evidence/inn-080fcb2e/ice/r2data/summary.csv)中，原版慢转右段跳变率同为 0.376013%，近端位移 P95 同为 0.299 像素。本轮直接比较同一包的两种设置，不开 V12 补偿，也不压暗霜条。

候选只替换大厅木框上的霜条材质。按宽 35 毫米、厚 12 毫米、四角倒角各 4 毫米计算屏幕上的覆盖范围，让边缘落在像素之间时按覆盖比例显示。保留原霜色、光滑度和冰面着色器。

[本轮数据](../../Builds/Visual24/Evidence/inn-fb8b2cd2/ice.csv) · [采用条件](../../Builds/Visual24/Evidence/inn-fb8b2cd2/gate.csv) · [慢转](../../Builds/Visual24/Evidence/inn-fb8b2cd2/pan.mp4) · [横移](../../Builds/Visual24/Evidence/inn-fb8b2cd2/strafe.mp4) · [静止](../../Builds/Visual24/Evidence/inn-fb8b2cd2/still.mp4)

每次采集独立启动，30 帧每秒，JPEG 质量 98。静止、慢转和横移各连续取 90 帧，比对相邻 88 组三帧的亮度跳变。使用 V12 的 `ice_calibrate.py` 做运动补偿。近端、远端各追踪 290 列、8 行，位置偏移为候选减原版的逐帧中位数，正值表示向画面下方移动。CSV 中的 `frozen_pan` 是单张静帧重采样，用来核对测量方法。短片上方为原版，下方为候选，各 3 秒，已核对帧数。判断依据为原帧和三帧统计，未做真人原速观感验收。

**保留原冰面。** 慢转右段跳变率上升 53.5%，未达到下降至少 30% 的目标。近端虽然保留了明暗对比，轮廓的逐帧抖动却更大。慢转时，右段下部的跳点从 8,247 个增至 26,328 个，[原版第 85 帧](../../Builds/Visual24/Evidence/inn-fb8b2cd2/calibration/pan-base_pan_85.png)和[候选第 85 帧](../../Builds/Visual24/Evidence/inn-fb8b2cd2/calibration/pan-ice_pan_85.png)能看出变化集中在近侧木框边缘。横移同样退步，不再测试 1440p 和性能档。

| 模式 | 全区跳变率 | 左段 | 右段 | 近端 P95（像素） | 远端 P95（像素） | 近端最低对比度 |
|---|---|---|---|---|---|---|
| 慢转 | 0.114050% → 0.194319% | 0.151391% → 0.270997% | 0.376013% → 0.577263% | 0.299 → 0.416 | 0.175 → 0.175 | 109.89 → 113.02 |
| 横移 | 0.011844% → 0.015039% | 0.047832% → 0.053208% | 0.001686% → 0.005047% | 0.029 → 0.231 | 0.037 → 0.037 | 113.92 → 113.54 |
| 静止 | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 | 114 → 114 |

[按帧对齐的位置记录](../../Builds/Visual24/Evidence/inn-fb8b2cd2/calibration/positions.csv)显示，慢转、横移、静止时，近端分别向下偏移 0.198、0.200 和 0.214 像素，远端分别偏移 +0.0002、−0.0002 和 −0.0021 像素。静止没有新增跳动。

## 走动计时

[重跑明细](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/timing.csv) · [完整路线](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/timing/route.json)。Apple M3、Metal、60 Hz 垂直同步。每次重新启动，单独存档，关闭录像和截图。按原版、候选、候选、原版、原版、候选的顺序跑六次，共 6,389 帧。黄昏在大厅内转身往返，夜间从二楼进客房，转身再原路返回。两段分开计时，换幕耗时不在统计内。六次都成功进出客房，穿门日志中的出口速度均为 4 米每秒。

下表箭头从原版指向门槛光候选，单位为毫秒。长帧数按三次合计，阈值为 1/30 秒。

| 路段 | P95 中位数 | 最高 P95 | 最高 P99 | 峰值中位数 | 单帧最高值 | 长帧数 |
|---|---:|---:|---:|---:|---:|---:|
| 大厅 | 16.76 → 16.75 | 17.54 → 16.75 | 17.68 → 17.57 | 33.76 → 17.67 | 82.43 → 17.71 | 2 → 0 |
| 客房往返 | 17.06 → 16.82 | 17.59 → 16.83 | 33.31 → 17.61 | 24.60 → 33.35 | 49.99 → 33.37 | 4 → 2 |

原版最高值都出现在[第三次](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/timing/base3/run.log)，没有稳定提速的证据。候选的客房峰值中位数更高。[第一次](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/timing/study1/run.log)和[第二次](../../Builds/Visual24/Evidence/inn-fb8b2cd2/retry-1/timing/study2/run.log)均在客房转身时出现约 33 毫秒的长帧，帧计时日志都记在 27.23 秒，分别在偏航约 149°、142° 附近。原版第三次在 27.20 秒也有约 33 毫秒的一帧。原因尚未确定，后续优先复查这个转身。

[首次室内采集](../../Builds/Visual24/Evidence/inn-fb8b2cd2/interior/base/run.log)停在第 3 帧，进程在第 476 秒终止，退出码 143。初次计时的 `study1` 启动时恰逢其他会话合入提交，[study2](../../Builds/Visual24/Evidence/inn-fb8b2cd2/timing/study2/run.log)在 9.881 秒失去焦点，整批未计入统计。初次的路线、日志和存档均保留。

## 复现

[原片、逐帧读数和日志](../../Builds/Visual24/Evidence/inn-fb8b2cd2/) · [校准单元测试](../../Builds/Visual24/Evidence/inn-fb8b2cd2/offline/v12-tests.log) · [本轮离线检查](../../Builds/Visual24/Evidence/inn-fb8b2cd2/offline/checks.log)

构建时只对隔离副本运行 `python3 -B Tools/Visual24/prepare.py <副本路径>`。从工程根目录运行下列命令。Python 环境需安装 NumPy、Pillow 和 OpenCV，短片需要 FFmpeg 和 ffprobe。每轮新建目录，原始输出不会被覆盖。`retry-1/` 是本次两组室内复测目录。若要在失焦或计时受并发干扰后自动复测，可在运行前设置 `export V24_ATTEMPTS=3`。失败样本另存于 `rejected/`。

```zsh
set -eu
P="$PWD/Builds/Visual22/v22.0-parallel1/NullSpace.app/Contents/MacOS/NULL SPACE"
T="$PWD/Tools/Visual24"
O="$(mktemp -d "$PWD/Builds/Visual24/Evidence/check-XXXXXXXX")"
for mode in interior ice timing; do
    zsh "$T/run.zsh" "$P" "$O" "$mode"
done
for mode in interior ice clips timing; do
    python3 -B "$T/measure.py" "$O" "$mode"
done
zsh "$T/movie.zsh" "$P" "$O"
python3 -B "$T/test_study.py" -v
```
