# NULL SPACE V14 · 大厅的窗光与教室的门牌

[从小屋开始](../../Builds/Visual14/v14.0-r1/01-小屋与大厅.command) · [从学校开始](../../Builds/Visual14/v14.0-r1/02-阶梯教室.command) · [看 15 组实机对照和两段录像](../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/index.html)

2026 年 12 月 13 日从 `fcc78c11` 开始，比较 V13 r3 和 V14 r1。两个章节的入口都使用 `NullSpace-Visual14` 下的独立存档。学校从章节起点开始，视频直接从阶梯教室开始。

## 大厅

[穿门、走近柱脚再回头，30 秒](../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/r1-film.mp4)

穿过小屋的门，右转看东墙。高窗的三道光里，中间一道止于柱脚，两侧越过柱子，在地面太阳纹之前渐暗。绕到窗边，石柱朝窗一面接住暖光，相邻一面只留一道斜光。回头检查 HALL-1 门台，新旧两版的[固定近景](../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/r1-hall-return.png)像素一致。

两版都沿 `hall-motion.json` 走近右墙，再从 25° 慢转至 27.08°。按原脚本对齐起止帧，在同一条缝上检查了 49 次相邻帧比较。两版亮度变化超过 60 级的次数均为 0，平均绝对变化都为 0.29 级。接近阶段各 28 帧，单列最多 4 个像素亮度超过 120。此处只测一条缝。柱脚近景左侧仍有一条细亮线，两版都能看到。

[慢转逐帧数据](../../Builds/Visual14/Evidence/hall-school-fcc78c11/pan.csv) · [走近时的亮点分布](../../Builds/Visual14/Evidence/hall-school-fcc78c11/walk.csv) · [柱脚原图](../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/r1-hall-foot.png)

## 阶梯教室

[转动两轴、走到后排再回看黑板，约 33 秒](../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/r1-lesson.mp4)

- 复查原评审提到的蓝带遮字时，V13 正面已能读清两块门牌。从后排侧面抬头，栏杆仍会遮住 LT-1 的左侧。将上层门牌沿墙向右移 32 cm、上移 11 cm，在[原机位](../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/r1-school-plate.png)能看到 LT-1 和下方的 G2-5。LT-2、安全线和门洞保持原位。
- 静止时轴盘与灯条的距离较小。将轴盘沿各自墙面的局部方向移开 22 cm。旋转预览仍用蓝色 X 和橙色 Z。三排桌面各有两道窗光，越过桌沿后在挡板上减弱。靠墙处补木色反光，踏步外缘的阴影向后排变宽。
- 固定截图用正位检查门牌、黑板与最后一排的可站立面。另从初始姿态实际按 Q、V、A、R 完成 Z 轴 −90°，再按 Q、R 完成 X 轴 +90°。两次分别到达姿态 11 和 0，角色均已站稳。随后用移动输入走到课桌侧面和栏杆下。两版走位终点相同。实机录像只剪齐起点和长度，保留提示出现时间的差异。
- 通过两个分章启动器另外验证[英文及高对比度界面](../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/r1-en-school-x.png)和[减少运动模式](../../Builds/Visual14/Evidence/hall-school-fcc78c11/r1-en-turn/run.log)，两次旋转落点一致。`-tourLanguage en` 只在自动拍摄时临时切换界面语言，不写玩家的语言设置。

## 分段计时

Apple M3，Metal，Unity 6000.3.28f1，macOS Release，1920 × 1080，SMAA High，垂直同步开启，约 60 Hz。每版每条路线六次独立进程，逐组交替先跑的版本。24 次的启动参数、路线、焦点、退出状态和日志均已核对。录像另拍。第 1 次是本组首轮，此前已录制过画面，不能视为冷启动。

表内单位为毫秒。复跑取第 2 至 6 次的中位数，最差取六次中的最大值。教室房间段包含预览，旋转动画单独统计。

| 指标 | V13 首轮 | V14 首轮 | V13 复跑 | V14 复跑 | V13 最差 | V14 最差 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 大厅 P95 | 17.70 | 17.62 | 17.61 | 17.65 | 17.70 | 17.72 |
| 大厅 P99 | 17.84 | 17.71 | 17.67 | 17.75 | 17.84 | 17.89 |
| 大厅最长帧 | 25.59 | 17.80 | 33.27 | 33.31 | 33.50 | 34.34 |
| 教室 P95 | 16.76 | 16.76 | 16.72 | 16.72 | 16.79 | 16.76 |
| 教室 P99 | 17.67 | 17.22 | 17.40 | 17.53 | 17.67 | 17.55 |
| 教室最长帧 | 50.97 | 50.01 | 50.00 | 49.90 | 50.97 | 50.01 |
| 旋转 P95 | 16.78 | 16.74 | 16.71 | 16.72 | 16.78 | 17.48 |

大厅超过 1/30 秒的帧从 1/9,142 增至 2/9,137，教室从 12/11,880 降至 11/11,872。没有有效 GPU 计时，不能据此判断 GPU 余量。

第一次按 Q 到切换轴之间，V13 六次、V14 五次记录到 49.7–51.0 ms 的长帧。第二次按 Q 到确认旋转之间都没有记录到长帧。逐次表里的空值表示未记录到峰值。日志只能定位时间段，尚不能确定是方向检查、预览绘制还是其他首用开销。

[逐次计时](../../Builds/Visual14/Evidence/hall-school-fcc78c11/timing.csv) · [两次预览对应的日志行](../../Builds/Visual14/Evidence/hall-school-fcc78c11/preview.csv) · [图像差异](../../Builds/Visual14/Evidence/hall-school-fcc78c11/r1-shots.csv)

## 验证与限制

- 两处都在原房间的 `PaintedSheet` 上加图形，大厅增加 40 个三角形，学校增加 44 个。沿用原渲染器、材质和烘焙，不增设实时灯、反射相机或碰撞体。光影随房间转动，不会随动态物体重新投影。
- 正式包包含 52 个场景，构建摘要为 0 错误、0 警告。通过签名检查和[八个启动器的脚本检查](../../Builds/Visual14/Evidence/hall-school-fcc78c11/verify/pack1.log)。本轮在 Mac 上进行了内部实测，未在 Windows 或新玩家中验证。
- 对照页 47 处本地引用均有效。Chrome 通过本机回环地址检查了机位切换、拖动、进出全屏、播放暂停和两版同步。大厅以原速播放，教室以半速播放，抽查时两版播放位置相差均小于 1 ms。[390 px 窄屏截图](../../Builds/Visual14/Evidence/hall-school-fcc78c11/output/playwright/mobile.png)没有整页横向溢出。
- 与 V13 的场景指纹对照，大厅 82 行、学校 2,064 行碰撞记录逐行相同。两个场景的 MeshRenderer 记录数分别保持在 198 和 6,205。学校指纹中的位置变化涉及 LT-1、六面轴盘和对应的教室布景副本。[指纹文件](../../Builds/Visual14/Evidence/hall-school-fcc78c11/fp/) · [对照日志](../../Builds/Visual14/Evidence/hall-school-fcc78c11/verify/fp-result.log)
- 自动回归中 EditMode 4,695 项、PlayMode 117 项通过，4 项其他章节和菜单的慢速测试按配置跳过。另跑大厅和学校的 PlayMode 测试 14 项，全部通过。美术检查覆盖 405 处摆放、612 个文件。新增断言检查柱后光带、课桌上的受光范围、LT-1 位置和轴盘间距。验证范围由 `Tools/verify.sh auto` 选择，补跑 `LevelC1M02PlayTests`、`LevelC4SchoolPlayTests` 和 `LevelC4SchoolThroughViewPlayTests`。自动审计仍提示两项歌剧院测试引用的水庭场景没有同名 JSON，该场景由生成器创建。未重跑全项目慢速测试或全套求解器。[自动回归](../../Builds/Visual14/Evidence/hall-school-fcc78c11/verify/auto.log) · [补跑记录](../../Builds/Visual14/Evidence/hall-school-fcc78c11/verify/focused.log)

## 复拍

从工程根目录运行。单屏去掉 `-monitor 2`。生成脚本只输出路线，录像使用固定 30 帧，计时使用独立的 60 Hz 路线。脚本生成的四条路线已与实际运行的 JSON 逐字节核对。

```zsh
P="$PWD/Builds/Visual14/v14.0-r1/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$PWD/Builds/Visual14/Evidence/replay-$(date +%Y%m%d-%H%M%S)"
mkdir -p "$O"
for room in hall school; do
  level=Level_C1M_02_ShedHall
  if [[ "$room" == school ]]; then level=Level_C4_School; fi
  python3 Tools/BuildTour/v14_motion.py "$room" > "$O/$room.json"
  python3 Tools/BuildTour/v14_motion.py "$room" --timing > "$O/$room-bench.json"
  zsh Tools/Visual12/ns12_tour.sh "$P" "$O/$room-stills" "$level" shots \
    -monitor 2 -aa smaa-high -tourShots "$PWD/Tools/BuildTour/v14_$room.json"
  zsh Tools/Visual12/ns12_tour.sh "$P" "$O/$room-film" "$level" shots \
    -monitor 2 -aa smaa-high -tourShots "$O/$room.json" \
    -record "$O/$room-film/movie" -recordFps 30 -recordQuality 95
  zsh Tools/Visual12/ns12_tour.sh "$P" "$O/$room-time" "$level" shots \
    -monitor 2 -aa smaa-high -tourShots "$O/$room-bench.json"
done
```

墙缝分析用 `Tools/BuildTour/measure-seam.py`，分别带 `--check` 和 `--walk` 读取同一份 `hall-motion.json` 录像。单独的 `hall-close.json` 只供近看，缺少慢转起止帧。[本机证据目录](../../Builds/Visual14/Evidence/hall-school-fcc78c11/)保留调用脚本、画面、逐帧录像、日志和数据，均不进 Git。
