# V20 神殿外景试拍

2026 年 12 月 13 日，main `8a4d6581`。[同机位对照与走动录像](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/index.html) · [从夜街自由走动](../../Builds/Visual20/v20.0-study3/01-神殿外景自由走动.command) · [V20 安排](../Handoff/Visual12/Plan_V19-V26.md) · [逐关检查表](../Handoff/Visual12/Coverage_V19-V26.csv)

**先确认峡谷水城的方向。** 试拍只在 v20.0-study3 中开启。主工程的游戏场景、玩法、碰撞、烘焙和存档逻辑都保持原样。V18 r3 和 V12 r8 仍可试玩。确认前不铺开，也不作为正式版本发布。

## 先看四处

[左侧原景，右侧试拍](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/review/match.jpg)。游戏内截取 20 对 1920 × 1080 原图，对照页选了 7 对。目录下的 `base3`、`dusk` 对应前 12 对，`heroOff`、`hero` 对应补拍的 8 对。未修改原图或另调曝光。

- 下层拱廊。原来转头只能看到一片雾。现在暖灯照着左侧的路，右边能沿两层渡槽看到对岸。近处树形、窗洞和岩层仍偏硬，挡墙边缘有拱饰被岩石截断。
- 高渠回望。红砖街下接排水拱，上方是错开的屋顶和塔。看蓝色机关时，远处亮窗会不会分散注意力，留给首玩复核。
- 水庭。保留水帘、蓝穹顶和原有灯光。山脊从桥后露出。回去上楼时，暗阶和墙仍难分开。
- 塔顶。从栏杆望出去能看到谷地，从另一边的门洞看出去仍有落日。门前只验证了取景，还没跑完所有解谜状态和出口动画。

## 走动与计时

下文用 `$O` 表示[原始目录](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/)。M3、Metal、1920 × 1080、FOV 75、SMAA High、垂直同步 60 Hz。原景和试拍使用同一份签名通过的 Unity 6000.3.28f1 Mac 发行包。后者多传 `-v20Landscape "$O/sunset.bin"`。每次启动用新目录和独立存档。常规计时无录制、截屏或 Profiler。原景与试拍交替，顺序为原、试、试、原、原、试。

三段分别从水庭、蓄水室旁和塔顶起步。仅段间定位。脚本模拟 W 键行走，使用角色碰撞，控制转向。塔顶只转身。计时保留高渠的快速转向，录像在两个拐角先转身再起步。录像每秒 30 帧，无声，按引擎帧号导出每段全部连续画面。分段录像不用于判断帧时间。

试拍录像为[水庭往返 39.20 秒](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/fixedFilm/court.mp4)、[高渠转弯 26.93 秒](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/fixedFilm/gallery.mp4)、[塔顶回望 13.40 秒](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/fixedFilm/tower.mp4)。原景与试拍的终点和朝向一致。核对了六段导出帧数，每两秒抽帧复看试拍，没看到之前转身时整片外景消失的情况。自由探索、极端视角和其他画质档位尚未覆盖。

[逐次计时](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/timing.csv) · [逐帧记录](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/time/)。按段排序后取下标 `floor(n × p)`，P95、P99 和峰值各取三次中的最大值，长帧数为三次合计。单位为毫秒。垂直同步会掩盖余量变化，没有可靠的 GPU 分项数据。

| 地点 | 原景 P95 / P99 | 试拍 P95 / P99 | 峰值（原景 → 试拍） | >33.3 帧数（原景 → 试拍） |
|---|---:|---:|---:|---:|
| 水庭往返约 36.8 米 | 17.49 / 17.81 | 17.56 / 17.73 | 33.32 → 33.71 | 3 → 4 |
| 高渠约 8.8 米 | 17.63 / 17.69 | 17.66 / 17.70 | 25.52 → 24.48 | 0 → 0 |
| 塔顶转身 | 17.61 / 17.65 | 17.67 / 17.71 | 17.82 → 17.83 | 0 → 0 |

六次有效记录共 28,737 帧。两组都达到了 P95 ≤ 17.7、P99 ≤ 20 的目标。试拍每段最差 P95 增幅均低于 0.1 毫秒。水庭超过 25 毫秒的帧从 4 增到 7。试拍第三次站在水庭朝楼梯转身时，第 681–683 帧连续约 33 毫秒。另一次在楼下朝向街背时出现，原景也在同一位置出现过。前两次试拍没有连续慢帧，不能认定这次停顿由外景引起。

### 从歌剧院过 113 号门

脚本准备道具，执行两次换幕，正向穿门进入夜街。过门峰值用 `BuildTour` 的完整 `crossing` 计数。逐帧位置记录在角色重绑时有缺口。场景耗时从进入完成状态算到切换后取到新角色，恢复移动从同一起点算到按 W 移动超过 5 厘米。这里没有测斜向过门、快速连换或读档。

[过门逐次数据](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/door.csv)的单位为毫秒。试拍从读取外景到向 Unity 提交网格分别用了 6.62、5.21、5.17 毫秒。这里只测到 CPU 端提交，未测到 GPU 首帧执行完毕。

| 三次中位数 | 原景 | 试拍 |
|---|---:|---:|
| 过门最长帧 | 83.39 | 83.36 |
| 场景切换 | 578.0 | 576.3 |
| 恢复移动 | 644.5 | 644.1 |

试拍三次峰值为 83.37、83.31、83.36 毫秒，仍有停顿。原景第一次第 1262 帧达到 1,099.91 毫秒，另两次为 83.39、83.37 毫秒。异常前一帧的 `PsoWarmup` 记录了 1,126.08 毫秒的调度时间，其余五次为 3.85–4.18 毫秒。异常发生在加载神殿前。保留这次记录，不据此判断试拍提速。

## 试拍实现和未采用的版本

- [制作工具](../../Tools/Visual20/)离线生成山体、断崖、渡槽、屋顶、塔楼和排水拱。一个静态外景网格，153,840 个顶点，76,920 个三角形。使用顶点预着色、一个不透明材质和单独的天空材质。未加实时灯、碰撞或动态阴影。网格整体常驻，近看细节、远处分区剔除和低配置开销还要复查。
- `run1` 上传噪声纹理时缺少 mip 数据，改成只写第 0 层再生成其余层。`run2` 下层和塔顶转身时外景消失。Unity 报告的原始网格包围盒为零。study3 重算包围盒，显式设置渲染器范围并关闭此网格的动态遮挡剔除。`dusk/run.log` 记录修正后的半尺寸为 (201.62, 77.60, 200.93) 米。
- `run3`、`quay1` 保留了试构图。第二版住宅挡住山谷，塔顶出口看不到落日。`sunset.bin` 后退住宅、压低门洞方向的山脊。保留各版生成脚本、二进制文件和原图。
- 原录像 `film`、`filmOff` 用实际耗时推进转身。写 JPG 会改变转身速度。重录时按每一帧指定朝向，保留原来的行走和碰撞。
- 检测到其他 Unity 工程运行时暂停下一次计时。三份重叠样本移到 `rejected` 后补跑。`time-land2-busy` 塔顶最长帧 38.17 毫秒，补测为 17.70 毫秒。其余剔除记录见 `resume.log`。

## 复现与验证

在仓库根目录执行。先为新输出选一个空目录，不复用历史证据。Python 生成器需要 NumPy 和 SciPy，录像导出需要 ffmpeg 和 ffprobe。没有调用 Blender。

```zsh
T="$PWD/Tools/Visual20"
O="$PWD/Builds/Visual20/Evidence/sanctuary-8a4d6581"
D="$(mktemp -d "$PWD/Builds/Visual20/Evidence/replay-XXXXXX")"
P="$PWD/Builds/Visual20/v20.0-study3/NullSpace.app/Contents/MacOS/NULL SPACE"
"$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3" -B "$T/canyon.py" "$D/sunset.bin"
cmp "$D/sunset.bin" "$O/sunset.bin"
python3 -B "$T/routes.py" "$D"
zsh Tools/Visual12/ns12_tour.sh "$P" "$D/land1" Level_ParadoxSanctuary shots -aa smaa-high -monitor 1 -v20Landscape "$D/sunset.bin" -tourShots "$D/walk.json"
python3 -B "$T/timing.py" "$D/timing.csv" "$D/land1"
```

原景去掉 `-v20Landscape` 及其路径，将输出名换为 `off1`。拍原图改用 `$T/views.json` 或 `$T/hero.json`。重录改用 `$D/fixed.json` 并增加 `-record "$D/fixedFilm/raw" -recordFps 30 -recordClean`，对应输出目录用 `$D/fixedFilm`。结束后执行 `python3 -B "$T/clips.py" "$D/fixedFilm"`。过门用 `Level_C7_Opera opera -tourInput straight` 替换场景、模式与 `-tourShots` 参数。六次结果放入 `$D/door/{off1,land1,land2,off2,off3,land3}` 后执行 `python3 -B "$T/door.py" "$D"`。原始调用见 `$O/test.zsh`、`measure.zsh`、`restart-time.zsh`、`fixed.zsh`。

如需重新构建，从没有 `Builds/Visual20/StudyProject` 的工作区运行 `zsh Tools/Visual20/build.zsh v20.0-study4`，版本目录须未占用。脚本用 APFS 写时复制建立临时工程，仅在副本内加入材质、网格加载和计时脚本。每轮结束保留日志和数据，清理前先检查自己的副本没有编辑器锁。

隔离工程运行 `SHARDS=1 EXHAUSTIVE='OperaStreetPassage|ParadoxSanctuary' Tools/verify.sh auto`。自动选择 play，未选求解器。[回归日志](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/verify/auto.log)与两份 XML 保存在 `$O/verify`。生成和资源检查通过，EditMode 4,699 项全部通过。PlayMode 通过 872 项，跳过 128 项，失败 0 项。歌剧院过门和神殿的四项测试均通过。编辑器回归不加载试拍外景，实际渲染和过门另用上面的发行包验证。

审计提示第五章 `WellLanding_ThirtySixtyAndOneTwenty_StraightOffsetAndStop` 用了 41 秒，超过常规档时限。审计另提示找不到 `Level_ParadoxSanctuary` 的同名 JSON。过门实测已加载此场景。未修改这些测试。

试拍包构建零错误、零警告，签名校验通过。离线重建的外景文件和试拍文件逐字节一致。用 Playwright 在 1366 和 390 像素宽度下核对 49 个本地链接和资源引用、14 张原图、分界线、半速回放和拖动进度。

下一步等用户确认。确认后先处理近处墙脚、窗洞、树形和下层暗阶，核对从 113 到水庭的完整路线、斜向门牌、票窗、过门长帧和回程。新玩家认路、跨设备和整章画面仍待验证。
