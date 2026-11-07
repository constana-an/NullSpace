# S11 整合 — 范围、分工与验收（lead 草案，等 S8C / S10A 合入后冻结）

输入：S8C 音频、S10A 外部美术、S7 / S9B / S10B 已合入。计划 §5 的 S11 一行：六关上美术、关卡间节奏（C.10 "避免每个房间同一构图"）、音乐层与 06 结尾停止、全部 Issue 复查、性能。验收：01 → 06 → 结尾在构建里连续通关；每关 S2–S4 截图检查；全程 ≥ 60 fps；无新增 error。

## 0. 前置（S11 开工条件）
1. S8C 音频崩溃已修，`Tools/verify.sh play` + 构建 + `-autoplay` 在共享工作区全绿（kimi / 美术线各自的结果都要在**合并后的树**上重跑一次）。
2. S10A K3 终点构图：用户 2026-11-06 拍板——选吊臂镜头（方案 A，已改 `EndingDirector` 相机位姿）并**接受俯瞰现状**（天空基本不入画），不再调俯角。
3. codex 的 S8C / S10A 测试已加入并全绿。

## 1. 工作包

| # | 包 | 内容 | 谁 | 备注 |
|---|---|---|---|---|
| W1 | 关卡间节奏（美术） | 给 01–06 各一个"情绪档"：阳光角度 / 色温、环境光、窗外远景密度、天窗大小、描边强度等**只在外观层**的参数，写进 `Data/Styles/**` / `SO_LevelStyle_*`（不进关卡 JSON、不动玩法）。原则：每关主房间的第一眼构图不同（C.10）；06 的暖天空是全程高点，04 / 05（重力、递归）更冷更暗以强调失重。对照 Issue #26（窗都正对别的房间）：01–03 至少各有一个房间的窗能看到街景 / 天空，**只能通过外观层 / 关卡数据冻结许可内的方式**解决，若必须改关卡几何则回报 lead | Claude subagent（美术线） | 只读玩法代码、关卡 JSON；改 JSON 要 lead 批 |
| W2 | 音频整合 | 每关 `AmbientDirector` 的环境层参数（滤波、音量）与 W1 情绪档对应（同一份 per-level 数据表）；06 结尾音乐停止已在 S8C 实现，这里只验证全流程；响度平衡（脚步 / 旋转 / 连接 / 风声相对关系），读 `[Audio] play` 日志检查有无漏响、重复响 | kimi | 只改音频相关文件 |
| W3 | Issue 复查 | 逐条过 `Documentation/Issues.md`：关闭已解决项（#7 结尾已做、#8 物体已做、#10 双语已做、#19 文案已入表等）；仍开着的给出结论或排期：**#23 旋转起始单帧卡顿、#27 偶发长帧、#28 箱子 0.9 m 间隙、#29 贴框走不动、#11 Reset 无确认、#17 01/02 通关不显统计、#25 真机鼠标灵敏度（需用户）、#9 Windows（S12）**。每条要么修复 + 测试，要么写明"接受并为什么" | lead 分派；玩法修复归 kimi，测试归 codex | #23 / #27 先用 `FrameTimeProbe` + `[Playtest]` 取证再动手 |
| W4 | 性能 | 构建内 1080p：06 全程、各关 CONNECT / ROTATE 瞬间。目标：平均 ≥ 60 fps，1% low ≥ 30，无 > 100 ms 单帧（S10A 记录里 06 有约 1.17 s 的偶发单帧，需查：是资源首次加载、`AudioClip.Create` 合成、还是 GC，按证据处理）。关注 S8C 新增的合成音频（启动时一次性生成的 clip 大小与耗时）是否造成启动 / 切关卡卡顿 | Claude subagent（性能取证）→ 修复交 kimi / 美术线 | 用 `FrameTimeProbe`，不要只看平均值 |
| W5 | 全流程验收 | 构建内 `-autoplay` 01 → 06 + Prototype_01 全 PASS；Player.log 无 error / 异常；每关 S2–S4 截图（明暗跨度、色板、轮廓）；中英文各走一遍 UI 截图无缺字；`ThirdPartyLicenses` 与 `ThirdPartyNotices.txt` 一致 | lead | 用户最后试玩确认 |

## 2. 依赖与顺序
W1 与 W2 共用"每关情绪档"数据表：**先由 lead 冻结表结构**（关卡 id → {sunAngle, sunColor, ambient, vistaDensity, skylightScale, ambientFilterHz, ambientGain}），美术填外观列、kimi 填音频列，避免互相改对方文件。W3 / W4 可与 W1 / W2 并行，但共享同一把 Unity 锁。W5 最后。

## 3. 不做
FOLD、实时 Portal、新关卡、新机制、新素材来源（音频只用已登记 CC0）。Windows 实测与外部试玩属 S12。

## 4. 风险
- 单工作区并行已出现过"某线半成品破坏另一线编译"：每个 agent 的改动必须随时可编译；合并后的验证必须在**合并后的树**上做。
- W1 的情绪档可能拉低 S2（明暗跨度）：每关都要重跑 S2–S4 检查。
- #23 / #27 可能是引擎首次加载 / 着色器编译造成，修不干净时接受并记录，不要用 workaround 掩盖。

## 5. 需要用户参与
S11 末的整体观感试玩；#25 真机鼠标灵敏度。

## 6. 每关情绪档（冻结契约，lead，2026-11-06）

**目的**：C.10"避免每个房间同一构图"。同一关卡的外观与环境声用一个 `levelId` 对应；**视觉列归美术线，音频列归音频线，两张表分文件，互不改对方文件**。只影响外观 / 声音，不碰关卡 JSON、碰撞和玩法。

### 6.1 数据文件
| 文件 | 归属 | 读取者 |
|---|---|---|
| `Assets/_Project/Data/Styles/LevelMoods.json`（视觉） | 美术线 | `ArtLevelStyle` / `ArtVista`（生成时，Editor） |
| `Assets/_Project/Resources/LevelAudioMoods.json`（音频，入 Resources） | 音频线 | `AmbientDirector`（运行时，按 `LevelInfo.LevelId`） |
缺省：JSON 里没有的关卡 / 字段 = 现有行为（基线）。`Prototype_01` 与沙盒不写，保持不变。

### 6.2 视觉列（`LevelMoods.json`：`{"levels":[{"levelId":..., 字段...}]}`，字段都可省略 = 用 `SO_LevelStyle_Art_v2` 的值）
`sunElevation`、`sunAzimuthFromEast`、`sunIntensity`、`warmMid`、`warmHigh`、`roomLampIntensity`、`skylightIntensity`、`vistaDensity`（ArtVista 块数倍率，0.3–1.2）、`skylightScale`（天窗面积倍率，0.8–1.5，仅装饰孔洞 / 玻璃，不得改碰撞）、`outlineWidth`、`ambientUp`。只允许这些键（未知键 = 生成器报错）。

### 6.3 音频列（`LevelAudioMoods.json`：`{"levels":[{"levelId":..., 字段...}]}`）
`droneGain`（0..1，相对默认 0.5）、`droneHz`（基频 40–70）、`windGain`（0..1，相对 0.22）、`windCutoffHz`（400–2400）、`fadeInSeconds`（≥ 1）。仍遵守 S8C：无旋律、无节奏、循环精确 8 s 无缝、06 结尾仍停音乐层。切关 / 重开同一关不得重复叠加环境层（S8C 已有测试）。

### 6.4 情绪意图（起点值，可调，但要保持这个排序感）
| 关 | 感觉 | 视觉 | 音频 |
|---|---|---|---|
| 01 Entry | 清晨、安静 | 基线（sun 47° / 38°） | 基线 |
| 02 Rotation | 更中性、更亮 | sun 高 55° / 方位 20°，vista 1.0 | 基线略亮（windCutoff ↑） |
| 03 Connection | 午后长影 | sun 低 35° / 方位 60°，暖色 ↑ | drone 略低沉 |
| 04 Gravity | 冷、暗、失重 | sunIntensity ↓（≈ 3.5）、暖 ↓、房灯 ↑、vistaDensity 0.7 | droneHz ≈ 45、droneGain ↑ |
| 05 Recursion | 对比强、压抑 | sun 低 25° / 方位 90°、vistaDensity 0.6、outline 略粗 | droneHz ≈ 42、windGain ↑（下落感） |
| 06 Outside | 全程高点：暖、开阔 | sunIntensity ↑（≈ 6）、暖 ↑、vistaDensity 1.0–1.2 | windGain ↑、drone 渐弱（结尾停） |

### 6.5 验收
- **美术**：`LevelMoods.json` 经 EditMode 校验（未知键 / 越界报错）；每关主房间第一眼关键帧截图（至少 01–06 各一张主房间，固定机位，放 `Documentation/ArtBible/img/s11/`），**两两平均亮度与主色相差有可测的阈值**（脚本给数；不得为区分而破坏 S2 明暗跨度、S3 色板、S4 轮廓）；每关 S2–S4 重跑，06 的 S2–S4 含结尾终点帧。`LevelSceneFingerprint` 对 01–06 只允许外观行变化，**0 条 Collision 变化**；Prototype / 沙盒逐字节不变。
- **音频**：`LevelAudioMoods.json` EditMode 校验（范围）；PlayMode：进入各关 `AmbientDirector` 取到该关参数（`CurrentMoodLevelId` / 参数可读，接口自定，写进汇报）；`Drone`/`Wind` 循环仍精确 8 s；切关不叠加。
- **Issue #26**：01–03 各至少一个房间的窗能看到街景 / 天空——在外观层 / 窗外远景范围内解决，若需要改关卡 JSON（窗的位置 / 朝向）先回报 lead，不得擅自改。
