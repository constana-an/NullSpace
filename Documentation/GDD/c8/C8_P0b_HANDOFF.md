# NULL SPACE · 第八章《借景》P0b 双窗完成交接

2026-12-13 · [新会话启动词](C8_P0b_START.txt) · [P0a 试玩与验证](C8_P0a_RESULTS.md)

**P0b 已在本地 `main` 提交，提交号为 `b431613c`。** P0a 实现为 `aa9befe2`，原美术分支已通过 `95dcc026` 合入。交接时尚未推送。下一阶段是 P0c，本次停在 P0b。

用 Unity 6000.3.28f1 打开项目，选择 **NULL SPACE → Levels → C8 P0b → Generate and Open**，再点 Play。场景生成到 `Assets/_Project/Scenes/C8_P0b.unity`。操作和验证详情见[双窗试玩与验证](C8_P0b_RESULTS.md)。

玩家在近岸借桥过沟，从对岸借梯登上固定石台。桥檐挡住了上层横廊。玩家可以站在石台上还桥，也可以过沟后就在对岸还桥。两条路线都要能走到出口。

## 1　选择工作树和分支

由接手模型根据本地改动和并行开发情况自行选择工作位置。可以在 `main` 上继续，使用已有分支，或新建分支、工作树。无需回到原美术分支。不要在 iCloud 旧目录开发。

先用 `git worktree list` 查看各工作树。选择包含 `b431613c` 和本次交接文档的版本。若另建分支或工作树，可从包含这两次提交的本地 `main` 创建。若当前版本缺少 P0b，先核对本地提交历史，避免重复开发。保留已有改动和未跟踪文件，不批量暂存、不推送。

从含有最新启动词的仓库根目录启动会话。

```sh
codex "$(cat Documentation/GDD/c8/C8_P0b_START.txt)"
```

在选定的工作树核对环境。

```sh
pwd
git branch --show-current
git log -1 --oneline
git status --short
git merge-base --is-ancestor b431613c HEAD
cat ProjectSettings/ProjectVersion.txt
```

`git merge-base` 返回 0 表示当前版本包含 P0b。M1–M9 美术和脚本已入库，大型资产由 Git LFS 管理。Unity 生成的灰盒、M9 试玩包和本机日志不随 Git 同步。使用 Unity 6000.3.28f1。P0b 用 Unity 灰盒即可，若确需 Blender，按 AGENTS.md 在沙箱外运行。

## 2　先复现单窗

1. 阅读[玩法计划 v0.2 第 02、04 节](C8_Gameplay_Plan_v0.2.md)，对照[阅读版](C8_Gameplay_Plan_v0.2.html)和[平面、纵剖、横剖图](C8_P0_Sequence.svg)。检查 B 窗和三枚回扣的站位。
2. 按[项目说明](../../../CLAUDE.md)核对开发约定、测试分级、[总 GDD](../NULL_SPACE_GDD_v1.0.pdf) 第 3、7、8、9 章和 [v1.1 修订](../GDD_v1.1_amendments.md)。遵守当前 AGENTS.md，中文文案和文档使用 shuorenhua。[M9 交接](../../../Tools/Blender/ch8/garden/M9/HANDOFF.md)仅供查看已有美术，不接入 M9 快捷键或旧版合窗流程。
3. 在 Unity 选择 **NULL SPACE → Levels → C8 P0a → Generate and Open**。按 E 取景，A / D 选景，左键确认，右键取消。先走上错梯，再退回换桥。过沟后回望原桥，走回 A 窗还桥。P0a 在对岸站稳即提示到达，P0b 在上层出口站稳才算到达。

P0a 专项 8/8 通过。30、60、120 Hz 模拟步长下共尝试 675 次，空窗和错梯都没能跳到对岸或横廊。石台撤桥用测试调用验证，另一落窗由临时对象模拟。P0b 已用真实角色走通两条路线，专项 12/12 通过。详见[单窗记录](C8_P0a_RESULTS.md)和[双窗记录](C8_P0b_RESULTS.md)。

## 3　双窗复核要点

| 站位 | 玩家能做什么 | 验收要点 |
|---|---|---|
| 近岸 | A 花窗取景、借入、换景、还景 | 保留单窗操作和原物。借桥前能从侧面看到上层出口 |
| 对岸 | B 花窗借同一座桥或同一架梯。旁边的 A 回扣控制 A 窗 | B 借梯时 A 桥继续承重。可以先还 A 桥，也可以重借后过桥返回 |
| 固定石台 | A、B 各有一枚回扣 | 还 A 桥后横廊可通行。还 B 梯后能重借下楼。操作一窗不改变另一窗 |
| 横廊尽头 | 走到出口并站稳 | 按实际落脚判定完成。提前还桥也能通关，不要求按固定顺序触发机关 |

**回扣只执行一个动作。** 对应窗有景就还景，空窗有记录就按上次确认的来源、比例、朝向和状态重借。空窗没有记录时不提供操作。回扣不能选景、换景或刷新来源。取消和拒绝都不改记录。同源双借时，实体、支撑、预览和记录归各自的落窗。

**先检查，再替换。** 玩家胶囊被侵入、脚下支撑会被抽走、与另一窗借景有体积穿插时拒绝整次操作并提示原因。检查实际形状，允许表面接触。允许与固定建筑相交，双方碰撞都保留。还桥当次撤去桥面和檐梁，固定横廊仍在。

### 几何与视线

- 尺寸以米计。倍率 1，朝向 +x。A 锚点 (0, 0, 0)，对岸从 x = 13 开始。B 锚点 (15, 0, 0)，梯顶 (19.8, 3.6, 0)。保留 P0a 的末级平接，避免胶囊卡在末级立面。
- 石台 x = 19.8…22，z = −1…3.2，顶面 y = 3.6。B 借桥延伸到 x = 28，盲巷能原路返回，不能靠桥顶上楼。检查桥与石台实际相交处。
- 横廊 x = 10.6…19.8，z = 1.6…3.2，地面 y = 3.6，顶棚下沿 y = 6.2。A 桥侧檐在 x = 11.4…12.6 处封路。检查贴栏、踩檐、侧跳、落水回岸和接缝。发现捷径先改布局并记录尺寸，不改全局手感。
- B 窗靠近 x = 14，对岸 A 回扣与 B 窗分列两侧。回扣离地 1.3，操作站位距面板约 1.2，上层两扣间距 1.4。花窗用方框，回扣用菱形，同组共用缺口纹。两窗都能看清隔院的缺栏和缺角，取景时能对照自己的落点。面板嵌墙，不留可踩窗台。

## 4　从哪些代码接手

- [单窗数据](../../../Assets/_Project/Data/Prototypes/C8/P0a.json)和[双窗数据](../../../Assets/_Project/Data/Prototypes/C8/P0b.json)共用[场景生成器](../../../Assets/_Project/Scripts/Editor/C8P0aBuilder.cs)。保留 P0a 的生成入口与回归用例。P0b 继续独立生成，不手改场景或预制体，不写入正式关卡目录、构建列表、章节表或战役存档。
- [C8Window](../../../Assets/_Project/Scripts/Playtests/C8Window.cs)已有 Current、LastBorrowed 和 TryCommit。来源是静态的，LastBorrowed 当前只记桥或梯。核对空窗历史、同源实例和拒绝路径。[回扣](../../../Assets/_Project/Scripts/Playtests/C8ReturnPanel.cs)和花窗共用提交检查。
- [C8Courtyard](../../../Assets/_Project/Scripts/Playtests/C8Courtyard.cs)管理两扇窗的提示、取景镜头、落水恢复和出口判定。提示跟随准星当前目标，取景锁定发起窗口。沿用 UI Toolkit 和[中英字符串表](../../../Assets/_Project/Resources/UiStrings.json)，只提示可执行的动作。
- 复用 [PF_Player](../../../Assets/_Project/Prefabs/Player/PF_Player.prefab)、[默认手感](../../../Assets/_Project/ScriptableObjects/SO_Player_Default.asset)、[PlayerMotor](../../../Assets/_Project/Scripts/Player/PlayerMotor.cs) 和 [LevelInfo](../../../Assets/_Project/Scripts/Core/LevelInfo.cs)。scan、rotate、connect、fold、cut、scale 显式为 false，检查玩家实际读取值。
- 沿用[动作表](../../../Assets/Settings/NullSpaceControls.inputactions)、[InteractionController](../../../Assets/_Project/Scripts/Player/InteractionController.cs) 的 2.5 米中心射线和 [PlayerInputController](../../../Assets/_Project/Scripts/Player/PlayerInputController.cs) 的 IFrameSession。回扣用普通 IInteractable 和非触发碰撞，不加第二条射线。一次按下只操作一个目标，取景当帧不提交，暂停或失焦时取消预览。

## 5　测试与交付

`b431613c` 对应的验证结果为 EditMode 4,701 项通过，PlayMode 891 项通过、129 项跳过，均无失败。C8 专项 20/20 通过，含 P0a 8 项、P0b 12 项。本机记录在 `/Users/shijiean/Dev/NullSpace/Logs/C8P0b/`。未测实体手柄、正常显示时的渲染帧率和无提示试玩。

1. 运行 [P0a 测试](../../../Assets/_Project/Tests/PlayMode/C8P0aPlayTests.cs)和 [P0b 测试](../../../Assets/_Project/Tests/PlayMode/C8P0bPlayTests.cs)，用 InputTestFixture 驱动真实角色。分别走完石台还桥、对岸提前还桥两条路线。验证重借返回、错借恢复、空窗无记录、落水回岸。禁止撤桥和一切能移走桥顶的替换，再检查能否绕行通关。
2. 覆盖 A、B 各为空、桥、梯的九种占用组合。空窗再分无记录、上次还桥、上次还梯。区分正常可达状态与测试构造状态，记录安全退路、拒绝原因及另一窗是否保持原状。
3. 检查桥面、梯级、交接缝和石台边缘的支撑。远处无法手动触发的危险操作用测试调用。测墙后、共线、按住、同帧按键、取消后立即交互、键鼠和手柄。变更共享输入时回归旧场景。以 30、60、120 Hz 复测跳跃，分别报告模拟步长和实测帧率。
4. 连续生成两次，核对对象数量、正式场景列表、六项能力、M9 和默认参数。串行运行[验证脚本](../../../Tools/verify.sh)，检查 XML 中确有两阶段用例。

```sh
SHARDS=1 Tools/verify.sh auto
SHARDS=1 FILTER='^NullSpace\.Tests\.PlayMode\.(C8P0aPlayTests|C8P0bPlayTests)\.' Tools/verify.sh play-only
```

记录场景路径、生成菜单、两条走法、实际测试数、日志路径、改动、已知问题和未测项。同一工作树不要并发启动两个 Unity 进程。复核完成后停在 P0c 前。局部重试、独立存读档、Mac 试玩包、录像和无提示试玩留到 P0c。
