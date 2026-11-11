# 第二步（第 1 章美术质感）lead 交接与计划（2026-11-11）

你是 NULL SPACE "对得起 Steam 9.99 美元"这条质量线的 lead，接着做五步计划里的第二步。用中文向用户汇报；用户负责拍板、看图、试玩，**美术只凭图判断，不凭描述**。

## 先读

1. `CLAUDE.md`（全部，尤其末尾"当前状态"快照）和 memory（`external-agents-kimi-codex.md`、`feedback-tiered-testing.md`、`feedback-shared-worktree-commits.md`）。
2. `Documentation/ArtBible/ArtBible_v0.2.md`：§10（Art_v2 现状）、§16（Paper_v1 与烘焙 M1 / M2）、§17（第一步做了什么、§17.5 还不够好的地方）。
3. `Documentation/ArtBible/Chapter3_Paper_Direction.md`、`Hero_H2_H3_Report.md`（第 3 章房间编译器：Blender Cycles 烘焙 → Unity，结论是"只有 Blender 烘焙才够"）。
4. 代码入口：`Scripts/Editor/ArtLevelStyle.cs`、`ArtPartRenderer.cs`、`ArtArchitecture.cs`、`ArtVista.cs`、`ArtExteriorBuilding.cs`（Art_v2）；`CompiledPaperStyle.cs`、`PaperBake.cs`、`Tools/Blender/hero/compile_room.py`（烘焙管线）。

## 五步计划与现状

| 步 | 内容 | 状态 |
|---|---|---|
| 1 | 快速修补：抗锯齿、阴影边、主菜单、无缝穿门、撤销、步数 / 用时 | **完成**（`ecce088`，已推送）。EditMode 3191/3191，PlayMode 426/426，构建 0 错误，构建内 autoplay 9 关 PASS。用户尚未给出美术四项的看图意见 |
| 2 | Art_v2 烘焙光照、可旋转立方体内部重做、06 结尾外景 | **本文件** |
| 3 | 音频（先列素材和配乐方案清单给用户确认） | 未开始；配乐路线（CC0 / 购买授权 / 委托）等用户决定 |
| 4 | 第 1 章 A、C 翼 | 未开始 |
| 5 | Windows / Steam Deck 实测，补齐设置项（改键、分辨率、全屏、垂直同步、帧率上限） | 未开始 |

等用户决定、不挡第二步的事：第 1 章是否加隐藏内容 / 环境叙事；配乐路线。

## 第二步要解决的问题（研究结论，按影响排序）

1. **光影太平**：Art_v2 是平涂加描边，没有间接光和接触阴影，大面墙是一块纯色；和第 3 章折纸线放在一起像上一代产品。
2. **招牌机制所在的房间最朴素**：可旋转立方体只有 2 cm 浮雕，旋转中的画面是几块大色块，转完看不出朝向。
3. **结尾镜头是全游戏最弱的一张图**：平涂紫色地面加盒子楼，而它是预告片和商店页最该用的画面。
4. 每关长得一样、房间是空的（没有带体积的东西，没有会动的东西）。这两条放在 2D，做完前三项再看。

## 工作包

每个工作包都是"先出一张对比图 → 用户点头 → 再铺开"。没有用户点头不铺开。

### 2A 烘焙光照（收益最大，先做）

目标：建筑语言不变，只加柔和的间接光和遮蔽（墙角变暗、门框和窗框下有接触阴影、阳光打到地面后把附近的墙染暖）。

**第 0 步，量基线**：9 关 Art_v2 出生点画面 + 构建内 `-autoplay -frametimes` 的帧时（720p 和原生 2880×1864）。之后每张对比图都和这组基线同机位。

**第 1 步，单房间验证**（只做一间不可旋转的房，建议 `Level_03_Connection` 的 H 房：有窗、有门、有阳光）。两条路线各出一张图，和基线三联对比：

| 路线 | 做法 | 好处 | 风险 |
|---|---|---|---|
| a. 顶点烘焙 | 把 `PaperBake`（生成时逐顶点一次反弹，Unity 内完成，确定性）接到 Art_v2 的网格和着色器上 | 不依赖 Blender，生成器里就能跑，可旋转房也能用，包体不涨 | 平涂大墙顶点少，要细分；柔和度有限 |
| b. Blender 编译房间 | 按 `compile_room.py` 的流程给 Art_v2 房间出 Cycles 光照贴图 | 质量上限高，第 3 章已证明 | 编译器目前不支持可旋转房和天花板舱口；资产进库占空间；改关卡要重烘（有 manifest 哈希，过期会回落） |

把两张图和各自的代价给用户选。lead 的预判：先上 a（便宜、全覆盖），b 留给商店页要用的那几个房间；但以图为准。

**可旋转房间**：v1.1 §1.3.4 禁止开窗，灯固定在壳上，所以室内光只来自壳自己的灯，**烘焙结果跟着壳转仍然正确**。烘在壳的局部空间里即可，不需要每个姿态烘一次。门洞透进来的光忽略。

**第 2 步，铺开**（用户选定路线后）：9 关全部房间；每关一张前后对比。

验收：
- 逐项差异对比，不用百分比自评。
- `LevelSceneFingerprint` 前后 diff，`Collision/` 行逐字节不变。
- `PresentationContractTests` 通过（外观层不加碰撞体，零件同名带 Renderer）。
- 帧时不退步到原生分辨率 16.6 ms 以上；超了先报数再谈。
- 玩法可读性不降：已连接的膜、红框门、安全带、EXIT 垫在烘暗的角落里仍然一眼可辨（每关截一张最暗处的门）。

### 2B 可旋转立方体内部重做

目标：六个面各有可辨认的图案，旋转后一眼看出朝向；旋转过程中的画面有东西可看。这同时是可读性改动，不只是装饰。

1. 概念稿 2–3 个方向（Blender 渲染或引擎内都行），同一机位：静止 / 旋转 45° / 转完。给用户选。
2. 实现后在 `Level_02_Rotation` 里出旋转序列图（±90° 各 5 帧）。

硬约束：
- 不加碰撞体；舱口框与板齐平；立方体外包围盒不变（有测试）。
- 安全带涂装、轴心圆盘、门框颜色是玩法标识，位置和颜色不动；新图案不能和 Signal Red / 安全带抢读。
- 第 3 章的双轴房（24 姿态）以后也会用到同一套思路，图案要在任意姿态下都能区分六个面，不要只针对单轴。

### 2C 06 结尾外景

目标：`EndingDirector` 的后拉镜头成为能直接放商店页的一张图。雾、大气透视、地面细节、建筑不再是盒子。

1. 先出一张目标画面的概念帧（后拉终点机位），给用户看方向。
2. 实现后出后拉全程 5 帧 + 原生分辨率帧时。

注意 `Level06PlayTests` 和构建内 autoplay 的 06 段（约 53 s）覆盖结尾流程，镜头路径和时长不要改；只改看到的东西。

### 2D（前三项做完再评估）每关一个专属空间特征 + 会动的东西

靠房间形状和带体积的构件区分关卡，加少量动态（灰尘、膜的流动、供电时线缆脉动）。带碰撞的构件等于改关卡，要走关卡 JSON + 求解器重证，和关卡线协调；只做不进可玩空间的装饰则不需要。

### 顺手收掉的第一步尾巴（都属美术线）

- 无缝穿门：对面房间里的箱子在刷新之间是静止的；CONNECT 后约 6 帧显示普通膜。
- 主菜单背景那面墙偏素。
- 选关界面第二行（步数 / 用时）还没人亲眼看过：用一个有记录的存档截一张。
- `GDD_v1.1_amendments.md` §2.4 第 4 步还写着淡黑，同步成无缝穿越的描述。
- 第 2 章关卡没登记风格（`Data/Styles/LevelStyles.json`）：第 2 章归另一个会话，登记前先和它对一下，烘焙铺开时把它算进去。

## 顺序与关口

1. 基线图 + 帧时 → 2A 单房间两条路线的对比图 → **关口 G1：用户选路线**。
2. G1 之后并行：2A 铺开；2B 概念稿；2C 概念帧 → **关口 G2：用户选立方体方向、确认外景方向**。
3. 实现 2B、2C → 里程碑：全量测试 + 构建 + 构建内 autoplay + 帧时 + 每关前后对比图 → 用户试玩。
4. 再评估 2D，然后进第三步（音频）。

## 分工

- **lead**：写契约和验收、跑 Unity（生成、截图、测试、构建）、审图、合并。
- **Claude Opus 子代理**：美术实现（着色器、Blender 脚本、风格类），各用一个 git worktree + APFS 克隆的 Library；在自己的工作树里可以跑 Unity，但必须 `SHARDS=1`，不碰 `~/Dev/NullSpace` 的 Unity。
- **Antigravity `agy`**（用户说额度充足）：`agy -p "$(cat prompt.md)" --model <id> --mode accept-edits </dev/null`。可用模型：`claude-opus-4-6-thinking`（难活）、`gemini-3.8-flash-*`（量大的简单活）、`claude-sonnet-4-6`、`gpt-oss-120b-medium`；Gemini 4 Argon 在这个账号的 CLI 里不可用。还没拿它做过项目里的活，也没验证能否跑 Unity：第一个任务挑小的、不需要 Unity 的（比如 2B 的图案生成脚本或文档同步）试质量。
- **codex**：用户手动切账号后才可用，先当没有。**kimi**：额度少，只做小任务。

## 硬约束

- 不改系统设置（不静音、不 pmset、不 caffeinate）；下载资产先列清单给用户确认；推送只在用户明确说时做。
- 同一工作区有多个会话：只 `git add <自己的路径>`，不 `add -A` / `stash` / `reset --hard`；Unity 一次一个进程，测试走 `Tools/verify.sh`（自带锁），构建和截图探针自己拿 `Logs/.verify.lock`。
- 文件归属按 `CLAUDE.md` 的 A 美术线：`Art/**`、`Scripts/Rendering/**`、`Editor/LevelPresentationBuilder.cs` 和风格类、`Tools/Blender/**`、`Data/Styles/**`。关卡 JSON 和玩法代码只读。
- 不手改 `.unity` / `.prefab`；着色器手写 HLSL，不用 Shader Graph。
- 磁盘只剩约 17 GB：`../NullSpace-shard2`、`-shard3` 各 2.3 GB（并行测试的副本，删了下次会重建）；`../NullSpace-exh` 是停放的分支 `test-tiers`，别删。烘焙资产进库前先报体积。
- 测试：只动外观 = `Tools/verify.sh`（生成 + EditMode）+ 相关 PlayMode 类；铺开和里程碑 = `Tools/verify.sh play`（约 5 分钟）+ 构建 + 构建内 autoplay（`Builds/macOS/NullSpace.app/Contents/MacOS/* -batchmode -nographics -autoplay -logFile <绝对路径>`）。
