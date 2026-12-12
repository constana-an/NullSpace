# 第八轮 · 关卡辨认与章节菜单

2026 年 12 月 12 日。游戏提交 `bfa92c32`，接在第七轮 `064af7b1` 之后，包含本轮开始时的 `origin/main`（`14c69eee`）。真人试玩留到下一次。首次体验仍用[第七轮盲测包和观察页](Round7_Mac.md)，不要提前给玩家看这次的镜头和剪辑。

## 自己看哪几处

解压后用 00 进入主菜单，下次用同一个入口继续。01 至 06 从各章起点开始，A 至 D 直达四个关卡。除了 00，每次打开入口都会创建新进度。Mac 的进度和日志在 `~/Library/Application Support/NullSpace-Round8`，Windows 在 `%LOCALAPPDATA%\NullSpace-Round8`。请使用包里的启动脚本。直接运行游戏程序会使用默认存档位置，部分显示和声音设置仍由系统偏好保存。

| 入口 | 复查动作 | 画面或声音 |
| --- | --- | --- |
| A 重力 | 站在矮墙前看箱子、转轴和托盘 | 两侧的圆弧刻度和托盘四角相呼应，红色电路线仍可见 |
| B 递送 | 看 H-2，再看仓库和接收台 | 包裹印记重复出现。压板和供电标志没有被盖住 |
| C 双票 | 依次看 H、R、K、V 门，折叠后回看 | 票根分别有一、二、三、四个孔。孔数帮助认门，不表示顺序 |
| D 光路剪切 | 按住剪切，再放手 | 裁口固定在外侧，内圈虚线、剪刀和剪切进度仍由游戏控制 |
| 01 小屋 | 走过小屋南门，再回头看 HALL-1 | 高台和地面各有三道斜光，高差保持原样 |
| 03 学校 | 走到阶梯教室的讲台前 | 窗光落在黑板、书页和讲台上，粉笔线依然可辨 |
| 05 雪宿 | 斜看浴池木沿 | 木沿有断续的冷暖反光。室外装饰蒸汽发射率从每秒 7 降到 4.5，机关蒸汽保持原样 |
| 05、06 菜单 | 分别载入雪宿和歌剧院进度 | 雪夜山门和红幕侧台各自取代通用大厅。舞台只留一盏工作灯作为近景焦点 |

普通折叠进行到 19% 时，第二声纸响起，和第二张纸同步，约晚 95 毫秒。声像按目标门相对镜头的左右方向分配。减少运动时两声同时播放，门立即打开。新增的绘制细节随房间移动，没有新增碰撞体或实时光源。这两张新菜单只保留取景所需的房间和环境，去掉互动、音源、碰撞和远处的浴池蒸汽。

## 实机检查

Mac 在 1920 × 1080 窗口下，各按七条路线拍摄第六轮和第八轮的 27 个镜头。第七轮沿用了第六轮游戏。另用相同章节进度打开两张菜单。对照页选了 12 组画面。小屋先走过入口，雪宿先经庭院进入前厅，确认房间后再定位镜头，避免室外越界保护把玩家送回出生点。取景脚本直接指定了部分站位和折叠连接，不能据此推断新玩家能自己解开谜题。

[七处帧时间](Round8/shots.csv)只记录每条路线末尾约 2.5 秒，垂直同步开启。第六轮的 P95 为 16.86–17.45 毫秒，第八轮为 16.97–17.44 毫秒。第八轮有三个采样点各出现一帧超过 33 毫秒。两次有不同的后台负载，短采样只用来排查明显异常。两版退出日志都有线程可能提前结束的提示，原因仍待定位。

- 雪宿和歌剧院各检查两遍主菜单、新游戏确认、章节、关卡和设置返回。中文默认设置、英文加 150% 面板缩放、高对比和减少运动，共四次都通过。缩放只乘在本次测试的面板上，设置页仍显示用户原来的比例。
- 从《致牛顿》日间结局进入《雪宿》，默认设置跑通一次，同时开启减少运动和高对比又跑通一次。首帧分别为 3257.0 和 1725.6 毫秒。当时后台在编译 Windows 着色器，不能用这两个值判断舒适模式的性能差异。
- 歌剧院用两次实际换景和穿门录制。提前布置了道具和机位，跳过寻找道具的路程。113 号门的去向先是 101，换景后变成 114。预告在第 608 帧切入这段，四个镜头各 72 帧，其余画面沿用第五轮实机素材重新剪辑。两版为 1920 × 1080、24 帧每秒、48 kHz 双声道，分别为 288 帧和 1440 帧。[剪辑表](Round8/edit.csv)中的结束帧不计入片段。

## 复测

每条路线都用不同的临时进度。下面以双票为例，其余路线的关卡名和文件名见 [shots.csv](Round8/shots.csv)。

```zsh
app="$PWD/Builds/Round8/NullSpace.app/Contents/MacOS/NULL SPACE"
d="$(mktemp -d "$PWD/Logs/check-r8-XXXXXXXX")"
mkdir -p "$d/profile"
"$app" -operaCandidateProfile "$d/profile" -tour shots -level Level_C3_T3_TwoTickets \
  -tourShots "$PWD/Documentation/Testing/Round8/fold.json" -tourOut "$d" \
  -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -frametimes -logFile "$d/run.log"
```

菜单测试将 `-tour shots`、`-level` 和 `-tourShots` 三项换成 `-tour frontend -tourChapter 5` 或 `-tour frontend -tourChapter 6`。英文组另加 `-tourLanguage en -tourZoom 150 -tourReduced -tourContrast`。跨章用 `-tour transition -level Level_C5_Monument`。要重录歌剧院，换成 `-tour opera -tourInput trailer -level Level_C7_Opera -tourPhotos -record "$d/movie" -recordFps 24 -recordAudio -recordQuality 94 -recordClean`。

## 构建和验证

用 Unity 6000.3.28f1 的 `NullSpace.EditorTools.BuildScript.BuildMacOS` 生成并检查一次场景，传入 `-buildOutput Builds/Round8/NullSpace.app -alsoBuildWindows Builds/Round8-Windows/NullSpace/NullSpace.exe`，两个版本共用 52 个场景和同一个版本号。确保目标压缩包尚不存在，再运行 `python3 Tools/Round8/package.py`，也可以用 `--only mac` 或 `--only windows`。

在临时项目中核对脚本和测试源码后运行 Unity 回归。4,650 项 EditMode、53 项选定 PlayMode 和另一次完整自动通关全部通过，均无跳过。新档走完 [32 个正式关卡和 1 个原型关](Round8/full-run.csv)，表中秒数为自动流程的游戏时间。返回焦点测试通过 Unity 输入系统模拟手柄。原始报告存放在本机 `TestResults/Round8` 下的 `Edit.xml`、`Play.xml` 和 `FullRun.xml`。

本机生成的两个包都通过 ZIP 校验，包含同一版本号 `2026.12.12.1555-bfa92c32-dirty` 和 11 个入口。[SHA-256 校验值](Round8/SHA256SUMS)可在解压前核对。版本号里的 `dirty` 来自 Unity 导入时重写的 88 个 FBX 元数据文件和 1 个玻璃材质。已留存补丁，核对后还原了工作树里的导入改动。

| 版本 | Unity 构建报告 | 实际检查 |
| --- | --- | --- |
| [Mac](../../Builds/NullSpace-Round8-macOS.zip) | 0 个错误，8 条警告 | 解压后通过本地签名验证，包含 x86_64 和 arm64。11 个启动脚本均通过语法检查 |
| [Windows x64](../../Builds/NullSpace-Round8-Windows-x64.zip) | 0 个错误，29 条警告 | 检查了 EXE 和 UnityPlayer.dll 的 x64 文件头、UnityFS 场景包、运行程序集和入口脚本 |

构建日志有着色器警告，包括旧版也有的 `SHD_Stylized_Flat.shader:310` 在 Metal 上的除零提示，以及材质变量可能未初始化、旧关键字和光线追踪兼容性提示。本轮没有更改这些着色器。

Mac 包为本地临时签名，未做 Apple 公证。尚未在 Windows 电脑上运行，也没有接入实体手柄。扩大试玩前，需在 Windows 上实测继续进度、手柄返回焦点和跨章加载。
