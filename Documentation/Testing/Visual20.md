# V20 神殿外景试拍

## 第二轮 · 街背、西侧水闸和回程楼梯

2026 年 12 月 13 日，基于 `bded0f20`，试玩包 v20.0-study5。[上轮和本轮对照](../../Builds/Visual20/Evidence/terraces-bded0f20/index.html) · [从夜街自由走动](../../Builds/Visual20/v20.0-study5/01-神殿外景自由走动.command) · [从歌剧院开始](../../Builds/Visual20/v20.0-study5/02-从歌剧院开始.command)

本轮沿用峡谷水城方向。机位和走动对照用同一份 study4 程序。study5 沿用相同的模型、材质和光照，另加了可选的加载实验。下文的“上轮”指第一轮加了峡谷的外景。启动脚本会传入同目录下的 `terraces.bin`，每次建立独立存档。直接双击 app 不加载外景。主工程的正式场景、灯光烘焙、谜题和碰撞没有改动。

### 看得见的变化

- 从下层拱廊往右看，红砖街下面的排水拱和扶壁连到岩壁，上面增加一层柱廊。近处住宅增加窗台、百叶和檐口。高渠回望时能看到街区的侧面。原来的蓝色机关、穹顶和水庭灯光保留。
- 从西侧高渠看，原来三条水流断在石头上。第二轮第一次试做也有这个问题。复拍前把出水口移到崖面前，补上水槽、闸墩和格栅，三道水流能从闸口连到栏杆下方。远处岩壁和树冠还有明显折面。
- 从下层回望，楼梯原先几乎融入暗墙。两盏不投射阴影的侧灯只随第二轮外景加载。第一次主灯强度为 8，楼梯上有两块黄斑，最后降到 5。上方灯光的强度始终为主灯的 68%。塔顶出口保留落日。

[楼梯同机位读数](../../Builds/Visual20/Evidence/terraces-bded0f20/stairs.csv)取 `rise.png` 中心台阶的固定区域，横向 880–1039、纵向 590–989 像素。按 0.2126 R + 0.7152 G + 0.0722 B 计算 8 位图像亮度，统计每行均值的 P90 与 P10 之差。

| 版本 | 平均亮度 | 亮度低于 10 的像素占比 | 行均值跨度 |
|---|---:|---:|---:|
| 上轮 | 18.78 | 20.73% | 41.48 |
| 侧光强度 8 | 36.56 | 0% | 38.54 |
| 侧光强度 5 | 30.37 | 0% | 38.38 |

暗部提亮了，但该区域的明暗跨度有所收窄。仅凭这些数值不能判断新玩家会不会更容易认路。

### 帧时间和过门

M3、Metal、1920 × 1080、FOV 75、SMAA High、60 Hz 垂直同步。走动计时与录像分开，两版各三次，共 28,744 帧。下表列出各段三次中最高的 P95、P99、单帧峰值，以及三次合计的长帧数。箭头左侧是上轮，右侧是本轮。[六次逐段结果](../../Builds/Visual20/Evidence/terraces-bded0f20/timing.csv)

| 路段 | P95（毫秒） | P99（毫秒） | 峰值（毫秒） | 超过 25 毫秒 | 超过 33.3 毫秒 |
|---|---:|---:|---:|---:|---:|
| 水庭往返 | 17.58 → 17.48 | 17.80 → 17.71 | 37.49 → 34.23 | 11 → 7 | 7 → 7 |
| 高渠转弯 | 17.17 → 16.95 | 17.71 → 17.68 | 30.84 → 31.45 | 1 → 5 | 0 → 0 |
| 塔顶环视 | 16.91 → 16.83 | 17.66 → 17.69 | 17.87 → 17.87 | 0 → 0 | 0 → 0 |

三段走动的帧时间大致持平。高渠本轮 5 帧都出现在第一次试跑。水庭仍有长帧。垂直同步限制了帧率，现有数据不能判断显卡还剩多少余量。

[study4 正向过门](../../Builds/Visual20/Evidence/terraces-bded0f20/door.csv)时，外景创建耗时中位数从 5.52 增至 6.94 毫秒，过门峰值从 83.32 增至 100.02 毫秒。新外景三次峰值为 100.05、100.00、100.02 毫秒。场景切换中位数从 580.4 变为 581.0 毫秒，恢复移动从 644.0 变为 641.9 毫秒。单独关掉楼梯侧光、减少模型面数，以及同时做两项改动，各试一次，峰值为 83.39、100.10、100.06 毫秒。同批完整外景为 101.05 毫秒。样本不足，未采用这三项改动。见 `diag.log`、`diag/`、`compact.py`。

[study5 正向过门](../../Builds/Visual20/Evidence/terraces-bded0f20/early.csv)用同一个程序轮换三种加载方式。提前准备组在原转场开始后等 6 帧创建外景，直到场景切换才显示。三次分别提前 20、21、20 帧备好，没有延长淡入。下表除三次峰值外均为中位数。耗时以毫秒计，最后一列为帧数。

| 外景与加载方式 | 过门三次峰值 | 峰值中位数 | 切换场景 | 恢复移动 | 切场前超过 25 毫秒的帧数 |
|---|---|---:|---:|---:|---:|
| 上轮，同步 | 83.33、83.35、83.33 | 83.33 | 580.3 | 644.0 | 1 |
| 本轮，同步 | 83.37、83.29、100.13 | 83.37 | 564.9 | 628.7 | 1 |
| 本轮，提前准备 | 82.35、83.35、84.24 | 83.35 | 561.5 | 622.9 | 2 |

九次过门的峰值都落在夜街首帧。首帧后的 300 帧里，每次还有 1 帧超过 25 毫秒。同步加载在两批测试中表现不同，不能断言新外景每次都多花一帧。提前准备组这次没出现 100 毫秒的峰值，但峰值中位数只少 0.02 毫秒，切场前的慢帧还多了。两个试玩入口都保留同步加载。实验可用 `-v20Early` 单独开启。

### 证据与复现

本轮目录为 [terraces-bded0f20](../../Builds/Visual20/Evidence/terraces-bded0f20/)。`sunset`、`r1` 和 `r2` 分别存放上轮、第一次试做、最终复拍的各 29 张实机图。各版使用相同的 `inspect.json`，`r1.py`、`r2.py` 和对应二进制文件保留。上轮模型 76,920 个三角形，本轮 99,994 个，网格包由 3,954,344 字节增至 5,061,900 字节。仍为单个网格，未按区域剔除。

[从 113 穿过夜街，下到拱廊再回到水庭](../../Builds/Visual20/Evidence/terraces-bded0f20/long/terraces/walk.mp4) · [上轮同路线](../../Builds/Visual20/Evidence/terraces-bded0f20/long/sunset/walk.mp4)。录制版 study6 仅为拍摄增加行走和转头指令。脚本准备道具并执行两次换幕。录像从第二次换幕后站定在门前开始，保留游戏原有转场。第 6 秒可看票窗，第 24 秒回望街背和楼梯，第 30 秒走近台阶，第 36 秒回到上层。上轮连续 45.27 秒、1,358 帧，本轮 44.97 秒、1,349 帧。两次终点坐标相同，时长相差 0.30 秒，均无剪接。首次用 study5 录的 [18.43 秒短片](../../Builds/Visual20/Evidence/terraces-bded0f20/launch/passage/walk.mp4)在下层结束，另行保留。

study4 的水庭往返、高渠转弯和塔顶环视分别为 39.07、26.87、13.47 秒。所有录像均为 1080p、固定步长每秒 30 帧、无声。按秒抽帧和检查转角时没看到整片外景消失。回程楼梯上半段仍偏暗，树冠和岩壁近看仍有折面。斜向过门和减少动态另有[两次换幕与落点截图](../../Builds/Visual20/Evidence/terraces-bded0f20/review/check.jpg)。斜向落地偏航 17°，减少动态正向过门为 0°，俯仰均为 10°。录像与截图不用于计时。

在仓库根目录使用新输出目录。重新构建时先按第一轮的构建说明选择未占用的版本号，并修改下面的程序路径。重建连续录制版需在 `build.zsh` 的新版本号后加 `--film`。脚本默认在 Mac 上使用 1 号显示器，测试时保持游戏窗口有焦点。

```zsh
T="$PWD/Tools/Visual20"
P="$PWD/Builds/Visual20/v20.0-study5/NullSpace.app/Contents/MacOS/NULL SPACE"
D="$(mktemp -d "$PWD/Builds/Visual20/Evidence/terraces-replay-XXXXXX")"
PY="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
"$PY" -B "$T/canyon.py" "$D/sunset.bin"
"$PY" -B "$T/canyon.py" "$D/terraces.bin" --terraces 5
python3 -B "$T/routes.py" "$D"
for key in sunset terraces; do
  zsh Tools/Visual12/ns12_tour.sh "$P" "$D/$key" Level_ParadoxSanctuary shots -tourShots "$T/inspect.json" -aa smaa-high -monitor 1 -v20Landscape "$D/$key.bin"
done
"$PY" -B "$T/stairs.py" "$D/sunset" "$D/terraces"
zsh "$T/pair.zsh" "$P" "$D" measure
zsh "$T/pair.zsh" "$P" "$D" passage
zsh "$T/pair.zsh" "$P" "$D" capture
zsh "$T/pair.zsh" "$P" "$D" early
F="$PWD/Builds/Visual20/v20.0-study6/NullSpace.app/Contents/MacOS/NULL SPACE"
zsh "$T/film.zsh" "$F" "$D"
```

`pair.zsh` 每次启动写入不同的目录，保留原始日志、逐帧记录或录像帧。两版走动和常规过门各测三次，顺序为上、本、本、上、上、本。录像和计时分开。遇到并发 Unity 编译时，计时样本移至 `rejected` 并补跑。本轮有 2 次走动计时和 4 次过门计时与其他 Unity 进程重叠，已保留记录并补测。斜向和减少动态另留截图，不计入正向过门的统计。重建试玩目录时，将 `terraces.bin` 放在新 app 旁，用 `install -m 755` 把 `play.command` 分别装为上面两个文件名，保留 01 和 02 前缀。

两个试玩入口第一次安装时缺少执行权限，游戏未启动。保留 `launch-no-exec`，修正权限为 755 后逐个执行。01 入口复拍 9 处，角色均站在地面上。[复拍图与 study4 同机位原图](../../Builds/Visual20/Evidence/terraces-bded0f20/launch/repeat.csv)的 RGB 通道平均绝对差在 0.04–0.79 之间，取值范围 0–255。中心台阶平均亮度 30.36，低于 10 的像素占 0.01%。02 入口从歌剧院启动，完成两次换幕和过门，转身回望。两次均使用独立存档。

study5 构建零错误、零警告，签名校验通过。[Unity 回归](../../Builds/Visual20/Evidence/terraces-bded0f20/verify/auto.log)在隔离工程运行 `SHARDS=1 EXHAUSTIVE='OperaStreetPassage|ParadoxSanctuary' Tools/verify.sh auto`。自动选择 play，未选求解器。资源检查、场景生成和 4,699 项 EditMode 通过。PlayMode 通过 872 项、跳过 128 项、失败 0 项。歌剧院过门和神殿四项均通过。第五章 `WellLanding_ThirtySixtyAndOneTwenty_StraightOffsetAndStop` 耗时 40 秒，仍超出常规档时限。审计仍提示没有与神殿场景同名的 JSON。编辑器测试不加载外景，画面核对用的是独立运行的 Mac 试玩包。


录制版 study6 构建零错误、零警告，签名校验通过。[加入录制路线后的第二次回归](../../Builds/Visual20/Evidence/terraces-bded0f20/verify-film/auto.log)沿用上述命令。两次通过、跳过和失败的项数一致，歌剧院和神殿四项仍全部通过。第五章同一项测试耗时 51 秒。

对照页用 Playwright 在 1366 和 390 像素宽度下离线检查。56 个本地链接和资源引用、14 张原图、7 处分界线、4 段视频的拖动、半速和正常播放均通过。[检查记录](../../Builds/Visual20/Evidence/terraces-bded0f20/output/playwright/qa.log)

下一步先看街区与崖壁的衔接、回程楼梯是否清楚。正式场景待确认。V20 还要走普通包厢走廊，检查斜向门牌、票窗、近景树形和高渠转弯，复测快速连换、读档和 113 偶发长帧。首玩和跨设备表现仍待验证。

---

## 第一轮 · 峡谷水城

2026 年 12 月 13 日，main `8a4d6581`。[同机位对照与走动录像](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/index.html) · [从夜街自由走动](../../Builds/Visual20/v20.0-study3/01-神殿外景自由走动.command) · [V20 安排](../Handoff/Visual12/Plan_V19-V26.md) · [逐关检查表](../Handoff/Visual12/Coverage_V19-V26.csv)

**第一轮试拍。** 试拍只在 v20.0-study3 中开启。主工程的游戏场景、玩法、碰撞、烘焙和存档逻辑都保持原样。V18 r3 和 V12 r8 仍可试玩。确认前不铺开，也不作为正式版本发布。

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

如需重新构建，从没有 `Builds/Visual20/StudyProject` 的工作区运行 `zsh Tools/Visual20/build.zsh v20.0-study7`，版本目录须未占用。脚本用 APFS 写时复制建立临时工程，仅在副本内加入材质、网格加载和计时脚本。每轮结束保留日志和数据，清理前先检查自己的副本没有编辑器锁。

隔离工程运行 `SHARDS=1 EXHAUSTIVE='OperaStreetPassage|ParadoxSanctuary' Tools/verify.sh auto`。自动选择 play，未选求解器。[回归日志](../../Builds/Visual20/Evidence/sanctuary-8a4d6581/verify/auto.log)与两份 XML 保存在 `$O/verify`。生成和资源检查通过，EditMode 4,699 项全部通过。PlayMode 通过 872 项，跳过 128 项，失败 0 项。歌剧院过门和神殿的四项测试均通过。编辑器回归不加载试拍外景，实际渲染和过门另用上面的发行包验证。

审计提示第五章 `WellLanding_ThirtySixtyAndOneTwenty_StraightOffsetAndStop` 用了 41 秒，超过常规档时限。审计另提示找不到 `Level_ParadoxSanctuary` 的同名 JSON。过门实测已加载此场景。未修改这些测试。

试拍包构建零错误、零警告，签名校验通过。离线重建的外景文件和试拍文件逐字节一致。用 Playwright 在 1366 和 390 像素宽度下核对 49 个本地链接和资源引用、14 张原图、分界线、半速回放和拖动进度。

第一轮结束时，近处墙脚、窗洞、树形和下层暗阶仍需调整。从 113 到水庭的完整路线、斜向门牌、票窗、过门长帧和回程仍需核对。新玩家认路、跨设备和整章画面仍待验证。
