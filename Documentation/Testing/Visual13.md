# NULL SPACE V13 · 113 号门、夜街与水庭

[从歌剧院开始试玩](../../Builds/Visual13/v13.0-r3/03-歌剧院.command)　[实机对照](../../Builds/Visual13/Evidence/street-af7059ed/Review/index.html)　[连续走到下层再回头](../../Builds/Visual13/Evidence/street-af7059ed/Review/passage.mp4)

在调度台完成两次换幕，每次都回到 113 号门前。第一次看门牌是否指向 101，第二次看 114 后面的街景。穿门后看右侧已经打烊的售票处。走到两盏立灯之间再回头，看看剧院门楣上有没有同样的琴徽。上台阶，从拱门内看桥柱上的暖灯、落水和圆顶。沿桥走到下层通道，回望入口。

## 哪些地方改了

- **票窗**　V12 的灰盒把墙当成平面。原有盲框、壁柱和门楣在 61 个候选位置挡住了试装件。V13 在 Blender 里分别导入夜街的外观和碰撞 FBX，沿街每 2 cm 取样。在右侧现有暗窗上加卷帘、铜饰扇窗和一块双面琴徽，保留另一侧的暖窗。卷帘闭合，票窗不能互动。[弧棚和琴徽两版实拍](../../Builds/Visual13/Evidence/street-af7059ed/Review/trial.html)中，弧棚挡住了窗上石线，琴徽能和剧院门楣呼应。
- **脚下**　铜管落到路缘的格栅。管口附近的湿痕向石板摊开，墙脚更暗，路中间保留原有石缝和反射。两盏立灯下加深接触阴影。
- **水庭**　外侧桥柱各挂一盏灯。灯罩靠材质显示暖光，附近石面按位置补色。保留落水的冷色，用距离拉开远处拱廊和中桥。没有新增实时灯、反射相机或碰撞体。
- **门里和门外**　113 号门里有五张静态投影图。用 r2 在同一落点重拍正前方、左右、上下五张图，按原尺寸 1280 × 720 转为 JPEG。r3 重新构建门内布景。投影仍有固定视点，贴近门框斜看时，视差和分辨率仍受限制。

## 几何和接入

夜街使用 `Sandbox_ParadoxSanctuary_V103` 的正式副本。外观来自 `ParadoxV103_Lookdev.fbx` 与现有细节模型，碰撞来自 `ParadoxV103_Collision.fbx`。`ParadoxCampaignScene.Build` 保留烘焙贴图，并把渲染器表绑定到正式场景。`ParadoxStreetArrival` 调用 `OperaStreetLight.Apply` 时只在正式场景加载装饰。新增两个网格渲染器，共用一个材质，可以分别剔除。两者都关闭了阴影投射。没有重烘焙，也没有修改谜题、门的连接或玩家可走范围。

Blender 5.2.3 重新导入 FBX 后，工程检查与独立插件都通过。票窗 3,624 个三角形，桥灯 1,072 个，共 4,696 个。两者各有一套 UV，未检出零面积 UV、同向重面、非流形边或悬空部件。第一版琴徽的支架和铜包边有一对近乎共面的三角形，已缩短包边并复查。预览器按 FBX 材质判断为纯色，运行时着色器读取 `Finish` 顶点色。票窗饰条仍有 4 个重复顶点和 136 对背向接触面，属于独立封闭构件。最低点在路缘处，模型不以世界原点为落脚点。[工程检查](../../Builds/Visual13/Evidence/street-af7059ed/verify/pendants-asset.json)和[网格报告](../../Builds/Visual13/Evidence/street-af7059ed/models/pendants-qa.json)保留了警告。

## 怎样核对画面

- **门前与穿门**　[从两次换幕看起](../../Builds/Visual13/Evidence/street-af7059ed/Review/full-run.mp4)共 1,190 帧。脚本布置道具，调用两次 GO，分别检查前厅和夜街的落点。它在调度台和门前之间切换位置，过门前也会把玩家放到规定的起步点。穿门、上台阶和走进下层使用游戏内的移动和碰撞。这里记录的是内部检查，尚未邀请新玩家试玩。
- **机位对齐**　录像按每秒 24 帧采集。第二次换幕后，两版在门外的停步距离不同。滑动对照用两版录像的第 670 帧看门牌，用 r8 第 730 帧和 r3 第 728 帧看门框内的街景，编号从 0 开始。双屏视频以门框近景对齐，各 349 帧，保留前 1.5 秒的距离差和原有切镜。另有[穿门到下层的连续录像](../../Builds/Visual13/Evidence/street-af7059ed/Review/passage.mp4)，共 499 帧。原始录像均为 1080p，对照页的视频为 1600 × 900。
- **街景**　先实走八个机位。两版在桥前的停步位置差 6 cm，直接拖动分界线会看到栏杆错位。再用[固定坐标](../../Tools/BuildTour/v13_street_fixed.json)各补拍八张。滑动对照使用固定坐标图，保留[步行记录](../../Builds/Visual13/Evidence/street-af7059ed/r3-views/run.log)和[固定机位差异表](../../Builds/Visual13/Evidence/street-af7059ed/fixed.csv)。r2 和 r3 按门内投影的五个方向复拍，单通道平均绝对差都小于 0.5 级（8 位）。这只检查取景的一致性。
- **界面**　通过 `03-歌剧院.command` 实际启动 r3，另拍[第二次换幕](../../Builds/Visual13/Evidence/street-af7059ed/r3-hud/stage2.png)和[水庭](../../Builds/Visual13/Evidence/street-af7059ed/r3-hud/arch.png)。录制时打开 `-recordClean` 仍会留下左下角的按键提示。站在 113 号门前能读到目的地，靠近门槛才看得到右侧招牌。

对照页与票窗方案页分别检查了 38 和 9 处本地引用，未发现失效链接。用本机回环地址在 Chrome 验证了切换机位、拖动分界线、全屏按钮、暂停、半速同步和方案页跳转。390 px 宽度下未出现整页横向溢出。自动化按 Esc 后仍处于全屏，可点「退出全屏」。[窄屏截图](../../Builds/Visual13/Evidence/street-af7059ed/output/playwright/mobile.png) · [半速采样](../../Builds/Visual13/Evidence/street-af7059ed/output/playwright/play.log)

## 过门和步行耗时

同一台 Apple M3，Unity 6000.3.28f1，macOS Release，Metal，1920 × 1080，SMAA High，垂直同步开启，约 60 Hz。每次都用新进程和独立存档，关闭录屏和拍照。r8 和 r3 交替先跑，每版六次直行。首轮是本组第一次计时，前面已经拍过画面，不能视为冷启动。12 次路线标识相同，均通过焦点、暂停、退出码和运行错误检查。没有有效的 GPU 计时。

下表单位为毫秒。「复跑」取第 2 至 6 次的中位数，「最差」取六次中的最大值。P95 是各进程在对应路段内统计的第 95 百分位帧耗时。

| 指标 | r8 首轮 | r3 首轮 | r8 复跑 | r3 复跑 | r8 最差 | r3 最差 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 场景切换 | 567.9 | 565.3 | 565.2 | 566.3 | 580.2 | 568.8 |
| 恢复移动 | 629.4 | 626.9 | 627.0 | 629.0 | 642.1 | 636.0 |
| 过门最长帧 | 83.37 | 83.36 | 83.34 | 83.37 | 83.38 | 83.39 |
| 夜街 P95 | 16.71 | 17.54 | 16.87 | 17.11 | 17.60 | 17.54 |
| 水庭 P95 | 16.71 | 16.94 | 17.08 | 16.94 | 17.40 | 17.06 |

夜街复跑中位数增加 0.24 ms，水庭减少 0.14 ms。两处都在 18 ms 以内，增幅也都小于 1 ms。过门仍会出现约 83 ms 的长帧，恢复移动约需 0.63 秒。r8 第三次的五个阶段都报 16.67 ms，计时可能受限。保留该样本，另算去掉第三组后的结果，夜街从 17.000 增至 17.185 ms，水庭从 17.125 降至 16.935 ms，两处仍达标。[逐次计时](../../Builds/Visual13/Evidence/street-af7059ed/timing.csv) · [汇总表](../../Builds/Visual13/Evidence/street-af7059ed/summary.csv)

r3 另跑[斜进](../../Builds/Visual13/Evidence/street-af7059ed/r3-angle/run.log)和[停步再走](../../Builds/Visual13/Evidence/street-af7059ed/r3-stop/run.log)各一次。交接后的偏航角分别为 17° 和 0°，俯角均为 10°，两次都能继续前进。r8 前两次拍片时窗口失焦，保留原日志，采用第三次有效录像。录像和补拍都没有混入计时。

## 工程验证

- Unity 生成包含 52 个正式场景的 [macOS Release](../../Builds/Visual13/v13.0-r3/)，构建摘要为 0 错误、0 警告。通过 `codesign --verify --deep --strict`。[八个启动器](../../Builds/Visual13/Evidence/street-af7059ed/verify/launchers.log)均通过脚本检查，实际启动了歌剧院入口。
- 对照 V12 的场景指纹，`Level_ParadoxSanctuary` 的 48 行、`Level_C7_Opera` 的 1,141 行碰撞记录完全一致。[逐行对照](../../Builds/Visual13/Evidence/street-af7059ed/fp/)和[结果](../../Builds/Visual13/Evidence/street-af7059ed/verify/fp-result.log)。原夜街外观与碰撞模型、r8 可执行文件的 SHA-256 均未改变。
- `EXHAUSTIVE='Opera|Paradox' SHARDS=1 Tools/verify.sh auto` 选择了 PlayMode 回归。美术检查覆盖 405 处摆放、612 个文件。[EditMode](../../Builds/Visual13/Evidence/street-af7059ed/verify/EditMode.xml) 4,695 项全部通过。新增测试核对顶点色、材质槽、位置、三角形上限，并检查模型不含额外的灯、相机和碰撞体。[PlayMode](../../Builds/Visual13/Evidence/street-af7059ed/verify/PlayMode.xml) 872 项通过，0 失败。跳过的 125 项里，112 项属于本次范围以外的慢速测试，13 项需单独指定取证目录。类名含 Opera 或 Paradox 的 40 项全部通过。
- [验证脚本](../../Builds/Visual13/Evidence/street-af7059ed/verify/auto.log)返回 0。审计报告 C5 的 WellLanding 测试耗时 39 秒，超出常规测试时长。另有两条提示指出没有与 `Level_ParadoxSanctuary` 同名的 JSON，该场景由正式副本生成。Unity 退出时改写了已有的玻璃材质设置，已根据开工前的差异恢复并核对，未纳入本轮提交。
- 这轮只验证了 Mac 候选包。没有另跑 Windows、全章慢速测试或全套求解器。下层回望时左边的楼体仍很暗，阶梯右边的拱廊比左边更容易辨认。票窗能否帮助新玩家辨认来路、会不会被误认成可操作入口，还需试玩反馈。

## 从同一个包复查

在工程根目录运行下面的命令。第一条路线会在调度台换幕两次，第二条从夜街开始走八个机位。每次重跑请换一个输出目录。单屏去掉 `-monitor 2`。拍摄固定坐标时，将第二条命令的路线文件换成 `v13_street_fixed.json`。去掉录像参数和 `-recordClean`，改用 `-tourInput straight -tourPhotos`，就能查看带界面的门牌与路标。

```zsh
P="$PWD/Builds/Visual13/v13.0-r3/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$PWD/Builds/Visual13/Evidence/replay-$(date +%Y%m%d-%H%M%S)"
zsh Tools/Visual12/ns12_tour.sh "$P" "$O/film" Level_C7_Opera opera \
  -monitor 2 -aa smaa-high -tourInput trailer -tourPhotos -tourLookBack \
  -recordClean -record "$O/film/movie" -recordFps 24 -recordQuality 93
zsh Tools/Visual12/ns12_tour.sh "$P" "$O/street" Level_ParadoxSanctuary shots \
  -monitor 2 -aa smaa-high -tourShots "$PWD/Tools/BuildTour/v13_street_views.json"
zsh Tools/Visual12/ns12_tour.sh "$P" "$O/opera-01" Level_C7_Opera opera \
  -monitor 2 -aa smaa-high -tourInput straight
```

[八个机位的走法](../../Tools/BuildTour/v13_street_views.json)和[门内五张图的拍摄点](../../Tools/BuildTour/c7_backing_round2.json)都在仓库里。[生成模型的脚本](../../Tools/Blender/ParadoxSanctuary/export_box_office.py)用 Blender 在沙箱外执行，参数为 `-b --factory-startup -P 脚本路径 -- 输出路径.fbx`。先导出到临时目录，再在 Blender 中重新导入检查。

本机的[证据目录](../../Builds/Visual13/Evidence/street-af7059ed/)保留 r8、r1、r2 和 r3 的日志、画面、模型检查与计时。构建、存档和录像不进 Git。r8 仍是 V12 稳定包，r3 使用独立存档目录 `NullSpace-Visual13`。
