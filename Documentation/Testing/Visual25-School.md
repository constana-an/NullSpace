# V25 学校阶梯教室首次选轴

2026 年 12 月 13 日，基底 `8cb01e5e`，联合包 [v25.0-r1](../../Builds/Visual25/v25.0-r1/)。

**保留原有选轴流程，试玩入口不启用 `-v25School`。** 试验版首次按 Q 后，控制器开始处理到主相机结束的耗时中位数从 32.47 降到 13.61 毫秒。但角色刚进入阶梯教室就要花约 20 毫秒准备提示文字。从进入教室到首次按 Q，原版三次都没有超过 25 毫秒的帧，试验版每次都出现，合计 8 帧。把首次 Q 也算进去，长帧从 2 帧增至 11 帧。

## 同包对照

两组都启用 `-v21Study`，保留 [V21 走廊样板](Visual21.md)。只有试验组启用 `-v25School`。进入阶梯教室且尚未选轴时，试验版按当前语言和按键绑定生成提示，调用 `MeasureTextSize` 测量排版。随后四帧各创建一个未启用的线条对象。按 Q 后仍重新检查旋转方向、生成预览，根据当前绑定一次写入完整提示。碰撞、旋转条件、落点计算和确认时长都没改。[隔离补丁](../../Tools/Visual25/School/prepare.py)

[设备](../../Builds/Visual25/Evidence/pass-8cb01e5e/device.txt)为 Apple M3，Metal，1920 × 1080，FOV 75，SMAA High，开启垂直同步。[计时路线](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/time.json)沿用 V21 阶梯教室段。脚本把角色定位到教室内，等站稳后用 3 秒转向，再按 Q、Q 取消、Q 重开、V 换轴、A 换向、R 确认，最后按 Q、R 转回。每次约 13 秒。这里的“入室”从脚本定位开始，不包含从走廊穿门进入教室的过程。

[运行顺序](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/session.json)为原版、试验、试验、原版、原版、试验。每次另开进程和存档，计时期间不截图。两组[固定机位](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/shots.json)另开进程，关闭专项计时。试验组第一份数据因[窗口失焦](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/attempts/1797201854601497000/time/study1/run.log)排除，[失败记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/attempts/1797201854601497000/rejected.txt)和原始存档保留。[首次补测通过](../../Builds/Visual25/Evidence/pass-8cb01e5e/School.log)，最终采用六次计时和两组截图。

## 长帧出现在哪里

下表取 Unity 的 `Time.unscaledDeltaTime`。首次 Q 窗口从发出按键的当帧起算，共 8 帧。“至首次 Q”包括入室、转向和这个窗口。峰值单位为毫秒，长帧指超过 25 毫秒的帧。[分段数据](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/result/sections.csv) · [逐次按键](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/result/actions.csv)

| 组别 | Q 前峰值 | 首次 Q 窗口峰值 | 至首次 Q 的长帧数 | 全段长帧数 | 全段峰值 |
|---|---:|---:|---:|---:|---:|
| 原版 1 | 17.64 | 33.31 | 1 | 1 | 33.31 |
| 原版 2 | 17.32 | 16.67 | 0 | 1 | 184.24 |
| 原版 3 | 17.72 | 50.90 | 1 | 5 | 50.90 |
| 试验 1 | 33.31 | 32.56 | 2 | 3 | 33.92 |
| 试验 2 | 33.36 | 16.69 | 5 | 8 | 33.49 |
| 试验 3 | 50.05 | 34.26 | 4 | 7 | 50.05 |

首次 Q 窗口峰值中位数从 33.31 降到 32.56 毫秒，第二次试验比对照高 0.03 毫秒。全段超过 25 毫秒的帧合计从 7 增至 18。六次计时从入室到首次 Q 都记录到 36 次门内景渲染开始事件，全段都是 60 次。次数相同不能说明每次耗时也相同。

[原版第 2 次](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/time/control2/trace22.csv)的 184.24 毫秒出现在第 648 帧，当时已按 R，房间正绕 Z 轴旋转。第 646 至 647 帧的单调时钟采样间隔也达 115.73 毫秒。两者记录时点不同，不能相加。这次停顿保留在全段统计中，原因尚未确定。

这次运行首次按 Q 时，Unity 报告的最大帧时间只有 16.67 毫秒，但连续两次采样间隔为 31.71 和 32.09 毫秒。因此另按 `trace22.csv` 的 `t` 列计算[相邻时间戳之差](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/review/clocks.csv)。按这个方法，入室到首次 Q 前的峰值中位数从 20.25 升到 34.24 毫秒，算到首次 Q 窗口结束，超过 25 毫秒的间隔从 5 次增至 9 次。两种方法都指向入室时新增的停顿，都无法直接测出屏幕呈现时间。

## 准备文字比创建线条更耗时

下表为[三次中位数](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/analysis.log)，单位为毫秒。控制器、主相机和提示更新有时间重叠，不能相加。首次取消时会输出此前暂存的计时日志，取消窗口可能受影响。

| 操作 | 原版 | 试验 |
|---|---:|---:|
| 入室时生成并测量提示文字 | 未执行 | 19.61 |
| 入室时创建首个备用线条对象 | 未执行 | 0.60 |
| 首次 Q 检查两个方向 | 2.72 | 2.85 |
| 首次 Q 构建预览 | 5.70 | 5.11 |
| 首次 Q 更新提示文字 | 0.77 | 0.11 |
| 首次 Q 主相机 CPU 耗时 | 1.99 | 1.85 |
| 首次 Q 从控制器处理到主相机结束 | 32.47 | 13.61 |
| 取消后再按 Q 的窗口峰值 | 16.69 | 16.72 |

[分步记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/result/stages.csv)中的 0 是文字生成和排版测量，1–4 是分帧创建线条，5 是首次按 Q 时的提示更新。三次文字准备分别用时 21.69、18.57、19.61 毫秒。当前计时把按键名称、本地化字符串和文字测量放在一起，尚不能确定哪一步最慢。后续优先拆开这三项，再单独测试只写一次提示文字，保留按键和语言切换后的即时更新。

## 画面与落点

下列对照图左为原版，右为试验版。[原版](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/shots/control/)与[试验版](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/shots/study/)各 13 个机位，含 4 个俯视落点。只核对本次中文键鼠操作，未测手柄、改键和其他语言。

- [首次预览与取消](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/review/first.jpg)中，X 轴和地面两角标记为蓝色。取消后预览提示消失。
- [重开、换轴与换向](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/review/axis.jpg)时，切到 Z 轴后标记变橙，换向后提示从 +90 变成 −90。[原版的 8 处提示记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/shots/control/run.log)与[试验日志](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/shots/study/run.log)逐字一致。
- [两次落地](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/review/landing.jpg)时，六次计时都从姿态 20 绕 Z 轴 −90° 到姿态 11，再绕 X 轴 +90° 回到姿态 0。落地时角色已站稳，脚下坐标均为 (25.75, −0.09, 0)。

[像素差异](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/result/images.csv)按每个像素三个颜色通道中最大的绝对差计算。首次预览有 52 个像素差值超过 8 级，回到姿态 0 后有 1 个，其余机位均为 0。屏幕下方 340 行的 13 组对照里，最大差值为 3 级。未见落点标记错位或提示缺失。固定机位无法判断动作过程中每一帧的表现。

## 复现

从项目根目录运行。使用[联合构建记录](../../Builds/Visual25/Evidence/pass-8cb01e5e/build1.log)对应的实测包，Python 需安装 NumPy 和 OpenCV，生成对照图另需 ffmpeg。先退出其他游戏和编辑器进程。重跑一整轮时新建目录。若只补测失败样本，保留原来的 `O` 并再次运行 `run.zsh`。脚本会复查通过的样本，每份失败样本最多补测三次。

```zsh
set -eu
T="$PWD/Tools/Visual25/School"
P="$PWD/Builds/Visual25/v25.0-r1/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$(mktemp -d "$PWD/Builds/Visual25/Evidence/school-XXXXXXXX")"
python3 -B "$T/test_school.py" -v
zsh "$T/run.zsh" "$P" "$O"
python3 -B "$T/measure.py" "$O" "$O/result" > "$O/analysis.log"
python3 -B "$T/review.py" "$O" "$O/review"
```
