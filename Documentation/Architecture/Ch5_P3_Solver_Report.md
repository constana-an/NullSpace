# 第 5 章 P3：离线求解器报告

日期：2026-11-22　范围：`Ch5_Mechanics_Contract.md` §6　分支：`worktree-agent-a7116c50409595dcc`（基于 `36c903c`）

## 1. 交付物

| 文件 | 内容 |
| --- | --- |
| `Tools/LevelSolver/ch5_geometry.py` | `ShadowBridgeMath` / `ShadowGrid` / `RoomScaleMath` 的 Python 移植（镜子法线、反射、影子多边形、凸包、网格、实心格、合并矩形、半径 0.35 的可达平台；倍率、携带、尺寸锁），外加 `map_cells`（把影子面的格子映到整间房的网格上，同 `ShadowBridgeRuntimeTests.Reach`） |
| `Tools/LevelSolver/check_ch5.py` | 第 5 章数据校验：`LevelJsonKeys`（未知 / 重复键）、`RoomScaleLayout.Validate`、门 `concealed`、`LevelLayoutCh5.ValidateCh5`（可缩放房 ×2 包络与各档出口净空、坑、图形、镜子、影子面、caster），报错文字与 C# 相同 |
| `Tools/LevelSolver/check_level_json.py` | 接入上面的校验；新提示触发（EnterScalableRoom / FigureSpotted / MirrorSpotted）与动词（Scale / Mirror / Figure）；`abilities` 的 fold / cut / scale 缺省 false，报错改用 C# 原文 |
| `Tools/LevelSolver/ch5_model.py` | 求解器扩展：台面块模型、缩放 / 揭示 / 镜子动作、尺寸锁与封堵、分区重置、forbid 解析 |
| `Tools/LevelSolver/solve.py` | 委托给 `Ch5Model`（只有带第 5 章数据的关卡）；`light_edges`；新动作的格式化、forbid、复核标记、`state_json` |
| `Tools/LevelSolver/levels/Sandbox_{Scale_02,Shadow_01}.solver.json` | 箱位附表 |
| `Tools/LevelSolver/tests/gen_shadow_bridge_cases.py` + `tests/fixtures/shadow_bridge_cases.json` | C# ↔ Python 共用用例（8 个：大厅 4 档、大厅光规则、斜光两遮挡物、箱子跨平面、斜光光规则） |
| `Tools/LevelSolver/tests/test_ch5_{geometry,check,solver}.py` | 9 + 23 + 16 = 48 个测试 |
| `Assets/_Project/Tests/EditMode/ShadowBridgeCrossValidationTests.cs`（+ `.meta`） | C# 端读同一个用例文件（**没有编译、没有运行**，见 §6） |
| `Tools/LevelSolver/README.md` | forbid 表三行 + “第 5 章”一节 |

没有改 C# 运行时代码、关卡 JSON 或场景。

## 2. 模型

旧求解器没有“房间里的位置”，第 5 章三个机制都需要它（台面能不能跳上去、站位、曲柄够不够得着、影子桥两端）。所以加了**台面块**：

- 重力 −Y 的房间按 0.25 m 网格栅格化室内；每格保留头顶有 1.8 m 净空（按倍率）的实体顶面；落脚点在坑盒里的格子作废。
- 相邻格高差 ≤ 0.3 m 连成一块，按构成它的固定物命名。块之间的边：爬升 ≤ 1.0 m（世界米 = 台面高 × 倍率）、走下边沿、平跳 / 下跳 ≤ 2.0 m、箱顶（≤ 1.0 m 的箱子可骑）、影子桥（当前镜子档位 + 房间里的箱子作为遮挡物）、已揭示的桥图形。
- 状态里的锚点 = 所在强连通分量里编号最小的块；走路不占步数，每个动作都在某个可达块上做，做完玩家留在那里。
- 门、箱子、缩放、图形、镜子的具体规则见 `ch5_model.py` 文件头和 README。

**按契约逐条的对应**

| 契约 §6 | 实现 |
| --- | --- |
| 缩放：每间可缩放房 × 档位进状态 | `scales` |
| “够得着”= 台面高 × 倍率 ≤ 1.0 m + 携带 | 块之间的爬升边按当前倍率算；缩放时玩家留在原块（按地板中心携带），骑箱者跟箱；目标倍率下头顶不足 1.8 m 或箱子放不下就不能缩 |
| 门尺寸锁 | 两端世界门洞相差 > 5 cm 时连接不通、不透光；×½ 的 1.1 m 门只过箱子（玩家要 ≥ 0.7 × 1.8 m） |
| 缩放 × 旋转禁止 | `Ch5Model` 构造时报错；`check_ch5` 报 C# 原文 |
| 对齐：一次性揭示，前提 = 站位可达 + 姿态满足 | `reveal`；门图形解除封堵并“已发现”；桥图形永久连通两端 |
| 限时图形保守建模 | 门：`reveal-pass` = 揭示后立即穿过，之后仍算封堵；桥：`reveal-cross` = 立即跑过去，眼位 → 近端 → 远端 ≤ 10 m（4 m/s × 2.5 s），桥不进状态 |
| 影子：镜子档位组合 × 每档连通性 | `mirrors` 进状态；每个状态按当前档位和箱子位置重算平台连通（有缓存）；Shadow / Light 两种规则 |
| 箱子是遮挡物 | 房间里的箱子加入影子多边形 |
| 站在桥上不能转镜子 | 锚点只会是平台块，不会是影子格，自然成立 |
| forbid | `scale`、`scale:<房>`、`scale:<房>:<档>`、`reveal`、`reveal:<图形>`、`mirror`、`mirror:<镜子>` |
| 分区 | 区域重置同时恢复本区档位、已揭示图形、镜子档位，玩家落到本区第一个存档点；`--zone` 照常可用（有测试） |

## 3. 沙盒结果

| 沙盒 | 状态数 | 最短 | 主解 | 死状态 | forbid 实验 |
| --- | ---: | ---: | --- | ---: | --- |
| Sandbox_Shadow_01 | 16 | 5 | 近岸曲柄 0→1→2→3 → 影子桥到岛 → 岛上曲柄 3→0 → 影子桥到远岸 → H_01 出门 | 0 | `mirror` / `mirror:M_1` 无解；`box` 有解（箱子只是遮挡物） |
| Sandbox_Anamorph_02 | 49 | 12 | F_DOOR → H_02 → D_02→G_01 → F_BRIDGE → 限时 F_TIMED 跑到 FAR → G_02 → ROT 转 X+ → F_ROT → R_02 → F_RED → CONNECT X_02 E_01 → 终点 | 0 | `reveal`、`reveal:F_DOOR / F_BRIDGE / F_TIMED / F_ROT / F_RED`、`rotate`、`connect` 全部无解 |
| Sandbox_Scale_02 | 73 | 9 | 进 S → 缩到 ×½ → 箱子单独穿 S_03（1.1 = 1.1）进 B → 上 0.95 m 台 → 在台上回 ×1 → S_02 → G → B → 箱子推上压板 → G_03 → X | 0 | `scale`、`scale:S`、`scale:S:Half`、`box`、`box-via:S_03` 无解；`scale:S:Double` 有解（×2 是干扰项） |

三个主解都与沙盒设计意图一致，每个机制都被证明是必要的。

**致命路线**：三个沙盒在本模型下都没有（掉坑回岸、缩放可逆、限时桥只通向前方、箱子进 B 后玩家总能绕过去）。死亡前沿的检测用测试里的合成关卡覆盖：限时桥跑到没有出口的远台 → 死状态 1，死亡前沿 = `reveal-cross F_T ->FAR`；把图形改成永久桥后死状态为 0；眼位离桥太远（超出 10 m 预算）时不提供该动作并给出提示。

## 4. C# ↔ Python 交叉验证

- 用例由 `tests/gen_shadow_bridge_cases.py` 生成（期望值来自 Python），Python 测试与 C# EditMode 测试读同一个 `tests/fixtures/shadow_bridge_cases.json`。比较项：反射光向量（1e-4）、网格尺寸、逐格实心、实心格数、合并矩形、整间房网格上的可达平台。`ShadowMask.SolidCells` 同时与 `ShadowBridgeMath.SolidCells` 比较。
- **float32 / float64**：斜的影子边会贴着个别网格角点经过（沙盒大厅里最近的角点离边 2.2e-5 m），这些角点上两边可能判得不一样，而且没法靠挪动遮挡物消掉（斜线总会贴近某个格点）。所以离边 < 1e-4 m 的格子列为 `uncertain` 跳过：大厅 4 档各有 4 / 16 / 16 / 4 个，另外 3 个用例为 0。合并矩形只在没有 uncertain 时比较，可达平台只在 `robust`（uncertain 全实 / 全空结果相同）时比较；目前所有可达结果都是 robust。
- Python 端复现了 C# 运行时测试 `SandboxEachStepOpensExactlyTheIntendedCrossing` 的结论（四档的连通关系，实心格 8312 / 9000 / 9000 / 8083）。

## 5. 与 C# / 契约的差异和待定问题

**差异（都按 C# 做了）**

1. **报错前缀**：C# 的 `LevelLayout.Validate` 会把每条消息再包一层 `Level '<id>': `（房间消息再包 `Room '<id>': `），第 5 章的关卡级消息本身已经以 `Level '<id>'` 开头，所以 C# 的完整文字会出现两遍前缀。Python 每个前缀只打一次，正文与 C# 逐字相同。这是 C# 的显示瑕疵，建议以后在 C# 里去掉重复前缀（不在本阶段范围内）。
2. **只报第一个错误**：同一关同时违反几条规则时，C# 和 Python 先报的可能不同（C# 先校验分区再校验第 5 章，Python 在旧检查之后）。
3. **“某档镜子完全照不到影子面”**：C# 只是 Editor 警告（`Debug.LogWarning`），Python 也只给 warning。
4. **提示与能力开关**：旧 Python 检查只认 scan / rotate / connect，fold / cut 缺省按 true。现在与 C# 一致：fold / cut / scale 缺省 false；报错改为 C# 原文 `Level '<id>' hints <Verb>, which its abilities disable.`。现有关卡的检查结果没有变化（全部关卡跑了一遍，前后输出只差三个第 5 章沙盒从“未知提示”变为 OK）。
5. **掉坑**：C# `PitZone` 把玩家送回最近的稳定平台（离坑沿 0.6 m），没有才用 `returnTo`；求解器把掉坑当成原地不动，不用 `returnTo`。
6. **光与供电**：按 C# `RoomGraph.BlocksLight`，封堵或尺寸锁的连接挡光，未供电不挡光。

契约与 C# 之间没有发现影响模型的矛盾。

**待定问题（需要 lead 决定）**

1. **步数 / par**：`export_pars.py` 只给 rotate / connect / fold / cut 计 1 步。第 5 章关卡进 `Chapters.json` 之前要定 scale / mirror / reveal 是否计数（要和 `PuzzleDirector` 的计数器一致）。现在第 5 章没有关卡在章节表里，所以导出结果不受影响。
2. **跳跃距离**：平跳 / 下跳按 ≤ 2.0 m 算能跳（运动器实际约 3.8 m），2.0–4.5 m 的间隙只给复核提示。正式关卡如果依赖远跳或依赖“跳不过去”，需要机器人确认。
3. **限时门图形**：只建模“揭示后立刻穿过本房间的那扇门”；C# 运行时在玩家靠近门或在门后房间时会保持门打开，更宽松的用法求解器看不到（只会低估可解性）。
4. **箱位附表**：两个沙盒的箱位坐标（例如 B 房的落点 `B_in`、`B_plate`）是按几何推算的，没有在 Unity 里实测。
5. **镜子本体的碰撞体**没有建模（Shadow_01 的镜子悬在近岸上空，不影响站位）。
6. **光束 × 缩放**没有建模：同时有天窗光束和可缩放房的关卡会给出提示，光束按 ×1 的壳计算。

## 6. 测试与验证

- 新增 Python 测试 48 个：`test_ch5_geometry.py` 9、`test_ch5_check.py` 23、`test_ch5_solver.py` 16，共约 10 s。
- 全量 `python3 -m unittest discover -s Tools/LevelSolver/tests`：**282 项全过（跳过 2 项，与基线相同）**，530 s（墙钟 8 分 51 秒）；改动前基线是 234 项 / 527 s。
- 三个沙盒 `check_level_json.py` 全部 OK；全部现有关卡的检查输出与改动前逐行相同。
- `Prototype_01` 等旧关卡 `ch5 is None`，求解结果不变。

**没有验证的**

- `ShadowBridgeCrossValidationTests.cs` **没有编译、没有在 Unity 里运行**（本阶段不能跑 Unity）。是按现有 API（`ShadowBridgeMath.StepLight / ShadowPolygon / SolidCells / MergeRects / ReachablePlatforms`、`ShadowMask.SolidCells`、`ShadowGrid` 构造函数 / `CenterOf` / `CellOf` / `Contains`）和 JsonUtility 的序列化规则写的，`.meta` 的 guid 是新生成的。需要下一次跑 `Tools/verify.sh` 时确认。
- 没有用 Unity 机器人走一遍求解器给出的主解；“复核”标记（缩放携带 / 骑乘、限时窗口、站位与 0.5 s 注视、影子桥行走）都需要机器人确认。
- 图形的“油漆是否被挡住”没有建模（只看站位可达和姿态）。
