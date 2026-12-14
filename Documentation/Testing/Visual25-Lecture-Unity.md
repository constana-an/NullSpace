# 学校 · 可走的阶梯教室

2026 年 12 月 13–14 日，基于 `f5c44277`，Unity 6000.3.28f1。r9 是只含学校这一关的 macOS 试玩包。主工程的正式场景、存档和谜题规则不变。

[从二楼门外开始](../../Builds/Visual25/v25.0-r9/阶梯教室.command) · [五个机位的新旧对照](../../Builds/Visual25/Evidence/lecture-f5c44277/review9.html) · [连续实机录像](../../Builds/Visual25/Evidence/lecture-f5c44277/movie9d/classroom.mp4) · [原始记录](../../Builds/Visual25/Evidence/lecture-f5c44277/)

穿过二楼门，走到房间中线附近。依次按 Q、V、A、R，等房间停稳，再按 Q、R。转正后沿中央台阶走到最后一排，回身能看见黑板和讲台。下楼后从 LT-2 去一楼。每次启动另建存档。

## 后半间教室抬高了 1.20 米

[旧版侧面](../../Builds/Visual25/Evidence/lecture-f5c44277/before-view/v2/across.png)的三排桌椅只占北墙边的 1.7 米。新版把两组固定长桌嵌进抬高的地面，每侧四排，每排四席。墙裙跟着座席逐排升高。走道宽 1.60 米，八级台阶每级高 0.15 米，尽头留出 0.90 米深的平台。

![从讲台看中央台阶和两组座席](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/stairs/rake.png)

[二楼刚进门](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/stairs/entry.png) · [第一次旋转后](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/stairs/half.png) · [侧面看排距](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/stairs/across.png) · [末排回看讲台](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/stairs/rear.png) · [一楼门口回望](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/stairs/reverse.png)

新座席、护墙和格栅合成一张网格，用一个材质，26,078 个顶点，12,234 个三角形。Blender 在沙箱外重开[样板](Visual25-Lecture.md)并烘焙接触阴影。木纹和窗格投影按房间局部坐标计算，转动时随教室走。远处的细木纹逐渐减弱。高窗仍是实墙上的透光效果，没打通相邻房间。录像从编号为 65 的原帧开始，此时角色已进教室，保留了两次旋转和上下楼，未插帧。另存[完整录像](../../Builds/Visual25/Evidence/lecture-f5c44277/movie9d/lecture.mp4)。

## 转动时露出了外墙

r7 在静止机位看不出问题。把第一次旋转拆成连续帧后，能看见旁边的砖墙从门口扫到座席。r8 按教室内壁裁切，门洞里还留着一条黑边。r9 把门框厚度和门内景所在位置也算进去。只在转动时，学校着色器才会裁掉落在教室内部的其他墙面。颜色、深度和法线用相同的范围，教室自己的外壳不裁。房间停稳、重置或组件停用时恢复原样。

[穿入室内的砖墙](../../Builds/Visual25/Evidence/lecture-f5c44277/movie7/movie/frame_000311.jpg) · [门洞里的黑条](../../Builds/Visual25/Evidence/lecture-f5c44277/movie8/movie/frame_000275.jpg) · [r9 同一转角](../../Builds/Visual25/Evidence/lecture-f5c44277/movie9d/movie/frame_000274.jpg)

每版选取覆盖该转角的连续 20 帧，起始原帧号依次为 303、270、265。在 1920 × 1080 原帧上，取左上角 (192, 108)、右下角 (1344, 864) 的矩形，统计转成 8 位灰度后低于 32 的像素。[暗像素占比](../../Builds/Visual25/Evidence/lecture-f5c44277/turn-contrast.csv)峰值依次为 21.649%、3.577%、0.033%。这组数只用于找出黑块，仍需查看门框和桌沿。另查 [r9 短片的 721 帧](../../Builds/Visual25/Evidence/lecture-f5c44277/movie9d/brightness.csv)，未见整屏黑帧。

## 走动、碰撞和光路

旧的三段座席碰撞和栏杆换成 16 个桌面与椅背碰撞盒、8 个踏步碰撞盒。讲台沿用原碰撞。角色不能钻进座椅和桌沿之间的窄缝。没有改角色的步高、跳跃或旋转条件。

- [进门到出门](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/stairs/run.log)从 G2 门外定位，穿门后先绕 Z 轴转到姿态 11，再绕 X 轴转到姿态 0。上下楼三次，脚底世界坐标从 −0.09 米升至 1.11 米，再回到 −0.09 米。角色能通过 LT-2 进入 G1。
- [靠墙起跳](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/edge/run.log)从末排走道横向前进，在距中线 0.44 米处被座席挡住。可以跳到椅背上。沿墙再跳落回座席，没穿过高门，随后能走回平台。这一条路线不能排除所有斜跳捷径。
- [站偏后旋转](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/offset/run.log)时，目标姿态会与角色重叠，游戏拒绝了这次操作。回到中心可以转正。站在末排座席上时，游戏提示靠近旋转轴。
- [折返和重置](../../Builds/Visual25/Evidence/lecture-f5c44277/view9/recovery/run.log)从 G1 回到教室，走到末排长按退格键。角色回到 G2 检查点，可以再次进门。
- [生成器对照](../../Builds/Visual25/Evidence/lecture-f5c44277/parity2.txt)确认关卡数据只有教室座席和踏步发生变化，68 组门与姿态的净空一致。[24 个姿态](../../Builds/Visual25/Evidence/lecture-f5c44277/trace.txt)中仍只有姿态 0 能让光线贯通。[C 区 9 项测试](../../Builds/Visual25/Evidence/lecture-f5c44277/zone.log)全部通过，包括主解、双轴必要性和零死状态检查。

## M3 帧时

Apple M3、Metal、1920 × 1080 窗口、SMAA High、60 Hz 垂直同步。旧教室和 r9 都用单关包、同一套着色器变体筛选及同一串操作。截图里的旧版来自原 V25 r2。计时另建匹配的[旧教室对照包](../../Builds/Visual25/Evidence/lecture-f5c44277/control/NullSpace.app)。两版交错各跑三次，另跑三次上下楼。每次用独立存档，不截图、不录像。

下表按每轮先算指标，再取三轮中位数，单位为毫秒。教室段从进入 LT 算到离开，含旋转。旋转段从确认到落稳，不含按 Q 打开预览。行走段从走向侧面开始，到前往一楼门之前为止。

第一组 r9 计时期间，另一份工程正在编译着色器。超过 25 毫秒的帧在旧教室和 r9 中分别出现 41、26 次，两版各有两帧落在旋转中。三次上楼、下楼的 P95 中位数分别为 17.162、17.294 毫秒。下楼出现一帧 34.172 毫秒。六次 r9 计时第一次按 Q 后第 2 帧均为 49.511–50.382 毫秒。后台负载会影响这些数字。

| 后台编译期间 | 旧教室 | r9 |
| --- | ---: | ---: |
| 教室段平均帧时 | 16.935 | 16.811 |
| 教室段 P95 | 17.380 | 17.470 |
| 教室段 P99 | 33.202 | 17.686 |
| 两次旋转 P95 | 17.301 | 17.513 |
| 行走和转头 P95 | 17.356 | 17.406 |

[带后台负载的计时](../../Builds/Visual25/Evidence/lecture-f5c44277/pair9/metrics.json) · [原始记录](../../Builds/Visual25/Evidence/lecture-f5c44277/pair9/) · [修复前 r7 的独立计时](../../Builds/Visual25/Evidence/lecture-f5c44277/pair/with-q.json)

另起一组[交错复测](../../Builds/Visual25/Evidence/lecture-f5c44277/pair9b/metrics.json)，在项目回归和录像都结束后运行。[每六秒一次的后台采样](../../Builds/Visual25/Evidence/lecture-f5c44277/load9b.csv)共 62 次，每次都能看到两个 Unity 编辑器和九个着色器编译进程。后者合计 CPU 占用中位数为 484.3%（一个核心满载记为 100%）。这一组也无法代表空闲设备。

- 教室段 P95 中位数从 17.548 变为 17.451 毫秒，平均帧时从 16.739 变为 16.856 毫秒。旧版和 r9 的峰值分别为 83.341、100.053 毫秒，r9 的峰值出现在首次按 Q 前。
- r9 另测三次上楼和下楼，P95 中位数分别为 17.599、17.688 毫秒。上楼没有超过 25 毫秒的帧，下楼有 6 帧。最差一轮包含上下楼的整段 P95 达到 32.474 毫秒。
- 保留了三次未走完的样本。旧版一次启动失焦。r9 一次在转正后斜走时，日志在前进 0.267 秒后就记录了 W 松开，角色停在座席前方的空地上，随后路线超时。另一次从一楼门口连续穿门两次，最终回到教室。原样复跑通过后才纳入统计。详见[原始记录](../../Builds/Visual25/Evidence/lecture-f5c44277/pair9b/)。

两组对照里的 P95 变化方向不同，未测出稳定提速。后续先在没有后台编译时复查首次按 Q 和下楼的长帧，再上 Windows 和低配置设备。

## 一楼门口的折返

用[同一组操作](../../Builds/Visual25/Evidence/lecture-f5c44277/door9/route.json)在两版各试八次。房间转正后从 (27.66, 0.01, 2.24) 出发，朝向 3.2°。保持朝向按住 W，分别走 0.56、0.66、0.86 秒，各试两次。两版各六次都留在 G1。

余下两次用自动路线的 `walkdoor` 追踪门槛坐标。过门后仍有一小段时间在按住 W，目标点可能已落在身后。折返样本里，松键时朝向从 3.2° 变为 183.2°。[旧版](../../Builds/Visual25/Evidence/lecture-f5c44277/door9/before1/run.log)两次折返，[r9](../../Builds/Visual25/Evidence/lecture-f5c44277/door9/after1/run.log)一次。现有证据指向自动转向，未改角色胶囊尺寸、门的触发范围或输入规则。

## 构建过程

r3 菜单背景仍读旧座席，后来让场景、菜单背景、检查脚本和求解器统一使用隔离关卡。r4 构建全部场景时，着色器一轮编译 953 秒只完成 68 / 1,920 个变体，手动停止。r5 只打学校，筛选变体时误删必需的空阴影路径，构建失败。r6 保留必需关键字后通过，实机发现黑板下方的墙裙露边。r7 调整墙裙和墙面凸起，保留原讲台与黑板。变体筛选只在单关构建时生效。

[构建日志与失败记录](../../Builds/Visual25/) · [r4 停止时的进度](../../Builds/Visual25/Evidence/lecture-f5c44277/r4-stopped.txt) · [r6 原图](../../Builds/Visual25/Evidence/lecture-f5c44277/view6/) · [启动入口验证](../../Builds/Visual25/Evidence/lecture-f5c44277/visit9.log)

r9 前三次录像启动时窗口失焦，角色停在原地，保留了 [movie9](../../Builds/Visual25/Evidence/lecture-f5c44277/movie9/)、[movie9b](../../Builds/Visual25/Evidence/lecture-f5c44277/movie9b/) 和 [movie9c](../../Builds/Visual25/Evidence/lecture-f5c44277/movie9c/)。第四次从头到尾保持焦点，路线通过。r7 两个失焦计时样本也保留在原目录里。

## 回归

[首轮 auto](../../Builds/Visual25/Evidence/lecture-f5c44277/verify/auto.log)选择 play，加跑相关章节的慢速用例。EditMode 4,701 项通过。PlayMode 974 项通过、45 项跳过，歌剧院后台的 `FourQuarterTurns_ShowFourUprightPrints_AndReturnToTheStoreDoor` 超过 180 秒。求解器 661 项通过、2 项跳过。学校相关用例没有失败。

[r9 的 full 回归](../../Builds/Visual25/Evidence/lecture-f5c44277/full9/full.log)退出码为 0。EditMode 4,701 项通过，PlayMode 1,006 项通过、14 项跳过，求解器按项目默认范围跑了 663 项，661 项通过、2 项跳过，均无失败。歌剧院后台同一用例用原时限跑完，耗时 7.29 秒。耗时审计另列出六项较慢的非学校用例，未改测试时限或分组。[测试结果](../../Builds/Visual25/Evidence/lecture-f5c44277/full9/TestResults/)和[文件校验值](../../Builds/Visual25/Evidence/lecture-f5c44277/full9/archived.json)已保留。对照工程、试玩工程和两个测试副本已删除，试玩包与录像都在。

## 本机复现

关闭工程，在仓库根目录、沙箱外用 zsh 运行。选未用过的版本号，确认 `Builds/Visual25/StudyProject` 和同名的两个测试副本都不存在。两次构建结束后保持游戏在前台，让各条路线依次跑完。不要和 Unity 回归同时计时。

```sh
set -eu
T=Tools/Visual25/Lecture
D="$PWD/Builds/Visual25/Evidence/lecture-$(date +%Y%m%d-%H%M%S)"
V=v25.0-r10
P="$PWD/Builds/Visual25/$V"
zsh "$T/rebuild.zsh" "$D" "$V"
zsh "$T/control.zsh" "$D/control"
U="NullSpace.app/Contents/MacOS/NULL SPACE"
python3 -B "$T/pair.py" "$D/control/$U" "$P/$U" "$D/pair"
for mode in stairs edge offset recovery film; do
  python3 -B "$T/tour.py" "$P/$U" "$D/view/$mode" "$mode"
done
ffmpeg -n -framerate 30 -i "$D/view/film/movie/frame_%06d.jpg" -c:v libx264 -crf 16 -pix_fmt yuv420p "$D/view/film/lecture.mp4"
python3 -B "$T/visit.py" "$P/阶梯教室.command" "$D/launch"
# 在隔离工程内运行最终 full 回归，使用独立 Git 索引。
(
  mkdir Logs/.verify.lock
  export GIT_DIR="$PWD/.git" GIT_WORK_TREE="$PWD/Builds/Visual25/StudyProject"
  export GIT_INDEX_FILE="$D/study-index" GIT_OPTIONAL_LOCKS=0
  trap 'rmdir "$GIT_DIR/../Logs/.verify.lock"' EXIT
  cp -p "$D/before/index" "$GIT_INDEX_FILE"
  cd "$GIT_WORK_TREE"
  Tools/verify.sh full > "$D/full.log" 2>&1
)
```
