# 交接 2026-11-27（主线：第 5 章夜线 P3 + P4 已合进 main）

接手主线的会话从这里开始。先读 `CLAUDE.md` → `Handoff_2026-11-26_Main.md`（规矩、仓库布局）→ 本文。用户用中文交流；用户指挥、试玩、拍板，AI 开发并自验。设计基线：`Documentation/Architecture/Ch5_Night_Amendment.md`（含文末「新规则 C」）、`Documentation/GDD/c5/Level_C5_Night_v0.1.md`。

## 1. 仓库状态（只在本地，**没推送**）

| 位置 | 分支 | HEAD | 说明 |
|---|---|---|---|
| `~/Dev/NullSpace` | `main` | `51834e2`（合并 `c5-night-p3` `21cf0cd`，`--no-ff`） | 第 5 章夜线六区内容 + 夜间自动通关全部在 main |
| `~/Dev/NullSpace-c5-monument-art` | `c5-monument-art` | 美术会话 nullspace-76 在用 | 已通知合并；他们 rebase / merge main 后全量重编（约 20 分钟占满 CPU，期间别在美术工作区跑 Unity），再做夜版烘焙 |
| `~/Dev/NullSpace-night-restart/Builds/macOS-integ/NullSpace.app` | — | 由 `cb8a075` 构建 | **验证过的含夜线 Release 构建**（233 MB），可直接试玩；`~/Dev/NullSpace/Builds/macOS` 是旧的 |

## 2. 这次进 main 的内容

- **规则 C（用户 2026-11-27 定）**：`timeSwitch.requires.latched` = `Sensor_W4`、`Plate_E5`、`D3_Sensor` 三道锁都锁存后，经 `Socket_H1_D` 回 H1 才入夜；否则一律白天。Python（`ch5_model.time_after_arrival`、`check_ch5`）、C#（`LevelTime.TimeAfterArrival`、`LevelLayoutCh5Night`、`NightDirector`）、契约三处一致。
- **六区夜间内容**（`Tools/LevelSolver/c5_night/zone_{s,h,w,e,d,n}.py`，`gen_c5_monument.build()` 调用；改完跑 `gen_c5_monument.py` + `--check`）：
  - S：院子北门里视点（用户定）看出横向月光坡 F_S3（40.6°），上 `S1_MoonLedge` 拿 `Star_S`。
  - H：西北平台 `H1_LandingNW`、夜间影面 `S_HN_N` / `S_HNW`、夜桥 `F_HW_N` / `F_HE_N`、`Star_H`。**NH 夜路要每个方向跳两次**（1.45 m 缺口，唯一要跳的夜路）。
  - W：月光感光板 `Moon_W3`，第二次 X− 得 `Star_W`。
  - E：月光天窗 `Moon_E1`，×2 挡月得 `Star_E`（余量 1.77 m）。
  - D：夜间窄桥 `F_D_N`（0.8 m），深渊里 `Star_D`。
  - N（隐藏结局）：五星齐后镜子 46.5°，N5 碑顶看出夜桥 `F_N_N`（28°），上星盘 = `nightGoal` → 夜结局「SUN AT MIDNIGHT」。
- **求解器**：`--latched`；锁存源算作亮；`day-via` 抽象走法；`nightGoal` 按"脚在盒子里"判定；`Ch5Model` 会拒绝写错的 `requires`。跨时间证明 `tests/test_c5_night_crosstime.py`（快类常跑；慢类只在 `NULLSPACE_TEST_EXHAUSTIVE`，即 `verify.sh full`）。`gen_c5_monument.build()` 每次返回新数据（以前两次 build 会共用列表）。
- **运行时**：重开关卡释放全部锁存（`NightDirector.BeginRestart` / `FinishRestart` + `PressurePlate.ResyncImmediate`）；夜间存档缺锁会被拒；C# / Python 校验对齐。
- **P4**：`Puzzles/LevelC5NightAutoplay.cs`（`-autoplay -night`，只跑 Monument：白天线 → ND → NH → NW → NE → NS → NN → N → 夜结局）；`Tests/PlayMode/LevelC5NightPlayTests.cs`（13 项）。
- **生成器落脚检查** `Puzzles/AnamorphFootingCheck`（生成时日志 + EditMode `AnamorphFootingTests`）：视点站不平、桥端台阶报警告；深渊路缘台阶和桥高端外伸小棱只记 info。不改碰撞（57 场景指纹不变）。它查出并修了 F_N_N 视点 / 桥端、白天 F_S2 视点（z −49.40 → −49.58）。
- 美术参考：`Documentation/ArtBible/Ch5_Night_Gameplay_Objects.md`（`c5_night/dump_art_sheet.py` 生成；改夜间数据后重跑）。

## 3. 验证（`cb8a075`，合并前）

EditMode 3759/3759；全量 PlayMode 571/571；Python 第 5 章求解器 243 项（1 跳过 = 慢类）全过；Release 构建 0 错误 233 MB；构建内 `-autoplay` 整链 30/30 PASS（1240 s），`-autoplay -night` PASS（669 s，五星、夜结局、21 步），0 异常 0 困死。意外对齐：F_S3 6 处 / 2.95 m，F_N_N 3 处 / 3.95–4.0 m，F_D_N 10 处 / 3.1 m。

## 4. 用户睡觉期间替用户做的决定（醒来请过目）

1. F_N_N 意外对齐（当时 5 处 / 4.5 m）先接受；后来数据修正降到 3 处 / ≤ 4.0 m。
2. 白天关卡里手写空 `requires` 的 C# / Python 差别：已在 night-parity 里基本补齐，只剩与序列化默认值完全相同的写法。
3. F_N_N 视点被路缘垫高、桥终点伸进星盘：改数据。
4. 所有桥高端 0.3 m 外伸留下 0.12–0.16 m 小棱：接受（两向都低于 0.3 m 台阶），不改碰撞。
5. 白天 F_S2 视点搭在台阶边：改数据（S 区白天证明不变）。
6. 深渊路缘在桥端的 0.2 m 台阶：按设计，只记 info。
7. 三道锁没齐走墓室门：**加了提示**（`cc26d72`，HUD「门外还是白昼 · 3 道锁还有 N 道没锁上」，日志 `night_refused`）。不想要就删 `HUDController.OnNightRefused` 一行订阅。
8. NH 夜路跳两次、S 区 40.6° 坡：维持原样，等真人试玩再改。
9. 仍未推送 main。

## 4b. 美术合并与里程碑验收（2026-11-27 下午）

- 美术线 `c5-monument-art` `29542ea` 以 `--no-ff` 合进 main（`4693fa2`）：第 5 章风格 = `Boullee_v1`（E2/E3/E4/N4/W3 仍灰盒，用户同意），日 / 夜烘焙、月光色光束。关卡 JSON 无改动，美术线证明碰撞逐行不变。
- 验收（`4693fa2`）：EditMode 3771/3771；全量 PlayMode 572/575（3 项 `SchoolPropsPlayTests` 声音断言，单跑 5/5，记 #54 偶发）；求解器全套 486 项通过（3 跳过，86 分钟）；Release 构建 0 错误 292.4 MB；构建内 `-autoplay` 整链 30/30 PASS（1241 s），`-autoplay -night` PASS（669 s，五星、夜结局、21 步），0 异常 0 困死。
- **试玩包** = `~/Dev/NullSpace/Builds/macOS/NullSpace.app`（含美术和墓室门提示）；说明 `Documentation/Testing/Playtest_Ch5_v0.1.md`；看日志用 `Tools/playtest_timeline.py`。
- 顺手修：`verify.sh` 全量从没跑过求解器（#53，现在按实际：只在数据改动或 `SOLVER=1` 时跑）。

## 5. 待用户定 / 待做

- 设计点（试玩后定）：NH 夜路要跳两次；S 区 40.6° / 1.6 m 坡道真人会不会走偏；墓室门提示的文案 / 去留。注意 `macOS-integ` 构建早于 `cc26d72`，**没有这条提示**。
- 真人试玩第 5 章（白天 + 夜线），用 §4b 的试玩包（`macOS-integ` 已过时）。
- 推送 main（用户点头才推）。
- 美术线重编、夜版烘焙后再合（美术会话负责）。
- 零碎：`Builds/macOS-integ` 用完可删（字体许可记录已更新，`e6e28d8`）。
