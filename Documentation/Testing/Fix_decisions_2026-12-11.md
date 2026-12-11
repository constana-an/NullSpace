# 用户拍板后续修复（2026-12-11，分支 `fix/decisions-1211`）

依据：`Fix_c1fin_2026-12-10.md`「需要用户定」1、2，`Fix_c6fix_2026-12-10.md` §2 遗留，`Fix_T_2026-12-10.md` §2.5 第 2 条，以及一次偶发失败的测试。用户：全部按推荐做。
截图（不入库）：worktree `~/Dev/NullSpace-dec` 的 `Screenshots/fix_dec1211/`，`*_before.jpg` / `*_after.jpg` 同机位成对。
截图工具：PlayMode 探针 `ZzDec1211ShotsPlayTests`（三个类，环境变量 `DEC1211_OUT` 不设就跳过），在 Play 模式里渲染玩家相机，所以运行时才打开的灯 / 光晕都在图里。

## 1. 1-06（`Level_C1M_05_Parcel`）箱子从出生点看像一扇窗

- **问题**：出生点隔 H 的南窗看到 S 里贴着玻璃的箱子，浅色箱体 + Navy 边框 + 腰带，正好是「亮窗 + 窗框 + 横梃」。
- **改了什么**（只换外观，不挪窗、不重烘）：`Editor/ArtLevelStyle.cs` 新增 `InvertedCrateLevels`（目前只有 1-06）：这一关的箱子用反色——Navy 箱体 + 半自发光 Peach 边框（阴影里也保持 Peach），并去掉腰带（`ArtObjects.Crate(name, band: false)`；有亮边框时腰带会把每个面画成四格窗）。其他关卡的箱子不变。箱子不是烘焙输入，1-06 的烘焙不过期。`WayLights.json` 的两盏补光保留。
- **证据**：`t1_spawn_box_{before,after}.jpg`（出生点长焦）、`t1_spawn_*`、`t1_window_close_*`。after：窗里是一个深色方块、亮色描边的立方体，读成实物，不再是一扇小窗。
- **测试**：`LevelC1M05PlayTests` 全部通过（含 `SpawnView_TheBoxFaceTurnedToTheSpawnIsLit`、`SpawnView_BoxOnTheGlassAndTheDoorInOnePicture`、主解）。
- **遗留**：反色只在 1-06；如果试玩觉得和第 1 章其他关的箱子不统一，可以改成全章统一。

## 2. 第 1 章终章 `Level_06_Outside`：小屋两扇门是灰色实心膜

- **改了什么**（纯表现，不改玩法 / 碰撞，不进烘焙输入）：
  - `WayLights.json` 新增 `glows`（`Editor/ArtWayLights.cs` `BuildGlow`）：06 的 `Socket_FY_01`（南门）、`Socket_FY_03`（北门）正面。
  - 每扇门：膜外面套一个盒子，用新的手写着色器 `Art/Shaders/SHD_DoorGlow.shader` 画成「门后亮着暖光的房间」（interior mapping：视线穿过门洞进入一个假想的房间，地面靠门最亮、最饱和，墙由下往上变暗，天花板暗，门洞四周有和已连接膜一样的暖色边光）；亮度峰值明显高于被太阳照的墙。
  - 门前地面：Spot 灯（14 / 6.5 m）+ 一块光斑（复用 `SHD_Boullee_LightWash`，dst ×(1 + 暖色)，门槛处最亮、2.6 m 外消失）。原因：院子铺地在阳光下已经在平面着色器最亮一档，单靠 Spot 灯看不出。
  - 三样东西生成时都关着（不是烘焙输入，H / V 烘焙不过期），`Rendering/WayDoorGlow` 运行时打开；没有碰撞体，膜仍然是密封实心。光斑用生成器自己的四边形网格（Art 场景不许用内建 Quad，`ExteriorArtTests`）。
  - 没做「静态采集 1-02 大厅」的方案：要在 06 的生成里打开另一关场景渲染立方体贴图，不算便宜。
- **证据**：`t2_south_door_from_pad_{before,after}.jpg`（站在 EXIT 垫看南门）、`t2_south_door_wide_*`、`t2_north_door_*`、`t2_from_gate_*`。
- **测试**：PlayMode `Level06PlayTests.ShedDoors_ReadAsALitRoom_PresentationOnly`（只有这两扇；运行时光晕 / 灯 / 光斑都开；材质是 `SHD_DoorGlow`；无碰撞体；门仍是密封；光晕在膜上；灯向下照；光斑贴地）。
- **遗留**：门里的「房间」是画出来的，不是 1-02 大厅的真实画面；白天远看是暖色门洞，近看有地面 / 墙 / 进深。

## 3. 雪宿第三幕 D1：铜牌发光

- **改了什么**（纯表现）：`Rendering/InletPlaqueGlow`（`SnowInnLevelStyle.Mech` 给每个进水口阀门铜牌 `InletPlaque_*_Valve` 装上）：`WaterSystem.Hint` 触发且本进水口开着、它的池子在进水时，铜牌后面一圈暖色无光照光边 + 前方一盏小暖光：字幕期间（6.6 s）明显脉动，之后柔和常亮；关上进水口就灭；Reset / 区域重置 / 撤销 / 换幕也灭。生成时光边和灯都关着。
- **证据**：`t3_plate_near_{0_idle,1_hint,2_gentle,3_closed}_after.jpg`、`t3_plate_far_*`（同一机位：提示前暗、提示时亮、之后柔和、关进水口后暗）。
- **测试**：`LevelC6SnowInnReviewV2PlayTests.Dawn_ValveWithTheInletOpen_SaysWhy` 增加断言：提示前不亮；提示时亮（光边、灯开）；拧回阀门后、脉动结束仍柔和地亮（0.3–0.55）；关进水口后灭；先关进水口再拧阀门不亮。
- **遗留**：无。

## 4. `Level_C1M_A2_BoxOnly`：箱子卡死区

- **分析**：箱子只能沿房间轴向推、不能拉。靠墙的箱子只能沿墙滑；墙上没有对齐的门（或是 1.5 m 的台阶立面 / P 的路缘另一侧）就永远离不开。逐个检查：
  - 4F 西南角 `(-11.5, 4.5, -3.5)`：**死**（西墙 BOX ONLY 门在 z −3.1…−0.9、南墙去 M 的门在 x −10.1…−7.9，都对不上）。箱子从 BOX ONLY 出来往南推、再往西推就进去。4F 西北角被 `Curb_4F` 挡住到不了；4F 东侧是台阶边，箱子会掉下去，不是角。4F 南墙 / 西墙其余位置有门可救。
  - 1F 四个角：**死**（东南角离 BOX ONLY、去 M 的门都差一点；西侧两个角是 2F 台阶立面）。
  - 1F / 2F / 3F 北墙：**整条死**（北墙没有门；从 2F / 3F 推下去仍贴北墙）。三段台阶立面（1F、2F、3F 上贴着上一层立面）：**整条死**。南墙有去 M 的门、1F 东墙有 BOX ONLY，可救。
  - P（路缘东侧）：四个角**死**；北墙、南墙**整条死**（P_in 在东墙正中，台在 z −1…1）。东墙可救。
  - M：箱子过不了 `Socket_S_walk`（`TypeBlocked`，实测），M 到不了，不加。
- **改了什么**：关卡 JSON 加 17 个 `boxTraps`（不改几何、不重烘）：9 个角（排在前面，角优先）+ 8 条墙带（1F/2F/3F 北墙、三段立面、P 北 / 南墙），每条只覆盖「贴墙」那 0.5 m（箱心离墙 0.25–0.75 m），两端让开角。不覆盖任何合法停放位置：4F 贴 `Curb_4F` 对准 `Socket_S_p` 的位置、P 里压在台上贴 `Curb_P` 的位置、主解路线都不在任何区内（主解和两条过推测试仍通过）。
- **`StuckDetector` 修正**（共享运行时）：以前只在「卡住的箱子数量」变化时重新判断，箱子从一条墙带推进角落（数量不变）时原因和提示不更新。改成按「箱子 → 卡死区」的集合（不分配内存的无序哈希）变化重新判断。
- **测试**（`LevelC1MA2PlayTests`，箱子都是用机器人真实推过去的）：
  - 1F 四个角各一项；1F 北墙带、立面带各一项；西南角那项先停在立面带（等到 `A2_1F_RISER` 提示）、再沿立面推进角落，断言原因**自己**变成 `A2_1F_SW`（测 `StuckDetector` 修正；测试里不手动 `Evaluate()`）。
  - 4F 西南角一项；P 两项（路缘角 → 墙带中段 → 东角，三个区依次判到）。
  - 全部在快档（单项 4–11 s），都标 `AllowStuck`（故意卡死）。
  - 第一轮实测发现的问题都已改：推箱「顶 2.5 s」不够把箱子推到墙（改成推到箱子 0.5 s 不动为止）；箱子过不了 `Socket_S_walk`（`TypeBlocked`），所以 M 的两条墙带和对应测试删掉；旧的 `StuckDetector` 让原因停在上一个区（见上）。
- **求解器**：`check_level_json.py Level_C1M_A2_BoxOnly.json` OK。
- **遗留**：2F / 3F 北墙、2F / 3F 立面没有单独的测试（同类，1F 已测）。

## 5. 偶发失败 `AudioP3AmbientPlayTests.WindGust_RandomizesPeriodBetween5And11Seconds_AndModulatesLevel`

- **原因**：最后一步只看「走 3 s 后增益离起点多远」：下一个随机目标正好落在当前值附近、又不到一个周期时，差值可以接近 0（那次 8.9e-05）。
- **改了什么**（只改测试，不改 `AmbientDirector`）：本测试内固定 `UnityEngine.Random` 种子（结束时恢复原状态）；走 45 s（≥ 4 个完整阵风周期），每步断言增益在 [0.72, 1.22] 内、重选的周期在 [5, 11] s 内，至少重选 3 次，整段增益的极差 > 0.05。检查的内容比原来多，不是放宽。
- **测试**：本项通过。

## 验证

- `SHARDS=1 SOLVER=0 EXHAUSTIVE='C1M|Level06|SnowInn|C6' Tools/verify.sh auto`（改了共享的 `StuckDetector`，`auto` 判成 `play`）：退出码 0。EditMode 4629 / 4629 通过；PlayMode 981 项：861 通过、0 失败、120 跳过（类级 `[Explicit]` 探针、慢档等），1303 s。新测试全部实际运行并通过（1-A2 的 9 项卡死区测试 4–11 s，`ShedDoors_*` 3.8 s，`Dawn_ValveWithTheInletOpen_SaysWhy` 6.8 s，阵风 0.5 s）。
- 第一轮 verify 的失败（都是本分支新增的，已修，见第 4 节）：1-A2 卡死区测试 10 项、`ExteriorArtTests` 不许 Art 场景用内建 Quad 1 项。
- 求解器便宜全关检查（`run_tests.py -m 'test_(solver|zones|portal_clearance|export_pars|ch2|ch4_extensions|ch\d_check)'`）：218 通过、2 跳过、0 失败。
- `audit` 报一个与本分支无关的旧问题：`LevelC2B2PlayTests.ConnectBeforeDelivery_OfflineExitRefuses_ThenTwoTurnsComplete` 40 s 在快档（应标 `[Exhaustive]`，没动）；`ParadoxSanctuary` 相关测试点名了不存在的关卡 JSON（同样旧问题，相关测试通过或跳过）。
- 没有提交：Unity 导入时重写的约 88 个 `Art/Models/Parts/**/*.fbx.meta`、`Props2_M_C7Puzzle_Glass.mat`、`Tools/test_timings.json`（导入 / 运行副作用，不是本次改动）。

## 改动文件

- 关卡 / 数据：`Data/Levels/Level_C1M_A2_BoxOnly.json`、`Data/Styles/WayLights.json`
- 运行时：`Scripts/Puzzles/StuckDetector.cs`（共享）、新增 `Scripts/Rendering/InletPlaqueGlow.cs`、`Scripts/Rendering/WayDoorGlow.cs`
- 着色器：新增 `Art/Shaders/SHD_DoorGlow.shader`
- 编辑器：`Scripts/Editor/ArtLevelStyle.cs`、`ArtObjects.cs`、`ArtWayLights.cs`、`SnowInnLevelStyle.Mech.cs`
- 测试：`Tests/PlayMode/LevelC1MPlayTests.cs`、`Level06PlayTests.cs`、`LevelC6SnowInnReviewV2PlayTests.cs`、`AudioP3PlayTests.cs`、新增探针 `ZzDec1211ShotsPlayTests.cs`
