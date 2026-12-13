# NULL SPACE · 第八章《借景》P0a 开发交接

2026-12-13　·　接手点为 P0a 单窗灰盒　·　[新会话启动词](C8_P0a_START.txt)

**本轮要让玩家自己做一次选择。** 在 A 窗看见隔院的桥和梯，先借梯，走上去发现够不到对岸，再退回窗前换成桥、走过水沟。过桥后回头，还能看见原桥。玩家能从两处相同的缺栏认出借景的来源。

## 1　从现有工作树启动

```sh
cd /Users/shijiean/Dev/NullSpace-c8-m0 && codex "$(cat Documentation/GDD/c8/C8_P0a_START.txt)"
```

使用现有分支 `art/c8-v5-m0`。C8 设计文档、GardenM1–M9 美术、Garden 系列脚本与 Blender 源文件随本次交接一同入库。大型二进制文件由 Git LFS 管理。若换机器，先用 `git lfs pull` 取回实际内容。M9 试玩包和 Unity 缓存只留在本机。不要在主工作树或 iCloud 旧目录开发。

先用以下命令核对现场。若有后续改动，保留它们，再确认已完成的部分。

```sh
pwd
git branch --show-current
git log -1 --oneline
git status --short
cat ProjectSettings/ProjectVersion.txt
```

不要清理未跟踪文件、整体还原目录或批量暂存。按项目约定只处理本轮明确改动的路径，不推送。交接时没有发现 P0a 实现，本轮尚未跑 P0 的 Unity 测试。

## 2　先读什么

1. [玩法计划 v0.2 · P0 搭建修订 1](C8_Gameplay_Plan_v0.2.md) 的第 02、04 节决定本次规则与验收。[阅读版](C8_Gameplay_Plan_v0.2.html) 和 [P0 平面、纵剖、横剖](C8_P0_Sequence.svg) 便于对照。图中画的是完整 P0，B 窗和回扣到 P0b 再做。
2. 按[项目说明](../../../CLAUDE.md)核对开发约定、测试分级、[总 GDD](../NULL_SPACE_GDD_v1.0.pdf) 第 3、7、8、9 章和 [v1.1 修订](../GDD_v1.1_amendments.md)。遵守当前会话的 AGENTS.md。中文文案和文档使用 shuorenhua。
3. [M9 交接](../../../Tools/Blender/ch8/garden/M9/HANDOFF.md)只用于查看场景与已有成果。V5 美术已定，M9 有独立试玩包。已有跨窗相机只做远近景混合，不能代替新技能。旧版 v0.1、两路合窗流程和 G0–G5 均已停用。

## 3　P0a 做到哪里

| 本轮交付 | 留到下一轮 |
|---|---|
| 一个可重复生成的独立庭院、一扇 A 花窗、两件来源、近岸与对岸，保留横廊、石台及桥檐碰撞供测量 | P0b 开 B 窗和三枚回扣，测双窗并存、远端重借和上层还桥通关 |
| FRAME 取景、取消预览、BORROW 借入及替换、RETURN 在本窗还景 | P0c 做局部重试、独立存读档、Mac 试玩包、录像与无提示试玩 |
| 倍率 1，朝向 +x。验证几何、碰撞、输入和跳跃 | P1 之后再做变焦、夜园、月门转向、整园借景和战役接入 |

**P0a 终点是双脚踏上对岸。** 桥保留，玩家可以走回来，在 A 窗还桥。还桥后也要能在 A 窗重新取景借桥。当前只有近岸能操作，脚下撤路等无法从正常站位触发的情况用测试调用验证，不给玩家加远程操作键。

### 规则与几何

- **来源**只选预设实体组。缺栏和缺角要在原物与借景上都看得见。原物保留。选择来源时能对照落点，预览不承重、不阻挡、不改变已经借入的道路。
- **落窗**由有方向的落脚边和缩放基准组成，借来的构件能伸出窗框。每窗同时一景。实例归属按落窗记录，给后续同源双借留空间。只有花窗能换景。
- **确认**前先检查碰撞和脚下支撑。允许嵌入固定建筑，保留双方碰撞。侵入玩家、抽走脚下支撑、穿入另一窗借景时拒绝整次操作。替换成功才撤旧景，不残留一帧可踩的旧碰撞。
- **首轮尺寸**以米计。A 锚点 (0, 0, 0)，对岸从 x = 13 开始。桥长 13，梯顶 (4.8, 3.6, 0)，18 级，总高 3.6。上层横廊从 x = 10.6 开始，在桥侧 z = 1.6…3.2。侧檐在 x = 11.4…12.6 处封路。不得在近岸上方铺连续楼板。落水回安全岸。
- **跳距仍待实测。** 错梯顶到出口侧水平差 5.8，到对岸差 8.2。设计估算分别可跳 4.93、6.95，已计离地宽限和胶囊余量。第六章曾实测跳上 1.40 m 台沿，不能用跳高 1.1 m 判定绝对不可达。若出现捷径，先改布局并回写尺寸，不改全局手感。

## 4　工程入口与隔离

交接时安装的编辑器为 `/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity`。用 Unity 灰盒即可，P0a 不需要 Blender。若后续确需 Blender，按 AGENTS.md 在沙箱外运行。

- **独立生成。** [LevelSceneGenerator](../../../Assets/_Project/Scripts/Editor/LevelSceneGenerator.cs) 会扫描 `Assets/_Project/Data/Levels/*.json` 并更新构建场景。建议把原型数据放在 `Assets/_Project/Data/Prototypes/C8/P0a.json`，由独立 Editor 入口生成。该路径是建议，尚未创建。可参考 [GardenM2Builder](../../../Assets/_Project/Scripts/Editor/GardenM2Builder.cs) 装配玩家的部分。不要手改 .unity 或 .prefab，不把原型写进正式场景列表、章节表或存档。
- **角色与能力。** 复用 [PF_Player](../../../Assets/_Project/Prefabs/Player/PF_Player.prefab)、[默认手感](../../../Assets/_Project/ScriptableObjects/SO_Player_Default.asset) 和 [PlayerMotor](../../../Assets/_Project/Scripts/Player/PlayerMotor.cs)。照计划第 04 节填写 abilities，将 scan、rotate、connect、fold、cut、scale 全部显式设为 false。检查场景 [LevelInfo](../../../Assets/_Project/Scripts/Core/LevelInfo.cs) 和玩家实际读取值，缺省配置会放开部分旧能力。
- **输入。** 使用 [Input System 动作表](../../../Assets/Settings/NullSpaceControls.inputactions)、[InteractionController](../../../Assets/_Project/Scripts/Player/InteractionController.cs) 的 2.5 m 射线和 [PlayerInputController](../../../Assets/_Project/Scripts/Player/PlayerInputController.cs)。花窗使用普通 IInteractable。Interact 当帧只进入，左右选景，Confirm 提交，Cancel 取消。已借入时提供换景和还景。取景中独占输入，退出后释放，不叠加第二条射线或 M9 按键监听。若改共享输入，未装配取景功能的场景保持原行为。
- **界面。** 使用 UI Toolkit 和[中英字符串表](../../../Assets/_Project/Resources/UiStrings.json)。提示跟随键位绑定，只说可执行的动作，避免直接给出答案。

## 5　验收与交付

| 要测什么 | 通过条件 |
|---|---|
| 真实主路径 | 借梯登高、退回，预览桥后取消，梯仍可走。换桥后梯消失，转身再回来桥仍在。过沟、走回、还桥，确认桥面和檐梁一同消失 |
| 操作失败 | 取消、连续输入、玩家占位冲突和抽走支撑均不破坏原状态。墙后面板无效。键鼠与手柄一次输入最多提交一次 |
| 必要性 | 不借桥时验证空窗和错梯都不能过沟或摸到上层。分别测 30、60、120 帧条件下助跑、斜跳、延迟跳、连跳、贴栏和各级起跳。记录实际帧率或模拟步长，区分两类证据 |
| 独立性 | 重复生成不叠加对象。正式章节列表、M9、默认手感和战役存档保持原状。六项能力实际关闭。共享输入改动须检验旧场景 |

参照 [PlayerMovementTests](../../../Assets/_Project/Tests/PlayMode/PlayerMovementTests.cs) 通过 InputTestFixture 驱动真实角色。按[项目验证脚本](../../../Tools/verify.sh)运行 `Tools/verify.sh auto`。它不会替你生成自定义原型，须另行验证独立生成入口，并检查测试结果中确有本轮用例。若测试类取名 C8P0aPlayTests，可从项目根目录补跑以下命令，类名不同就相应替换。

```sh
FILTER='^NullSpace\.Tests\.PlayMode\.C8P0aPlayTests\.' Tools/verify.sh play-only
```

同一工作树不要并发启动两个 Unity 进程。交付时写明生成命令或菜单、场景路径、操作步骤、实际测试数与日志路径、改动清单、已知问题和未测项。能跑通的部分继续实测，无法运行的项目写清阻塞原因。保留下一轮从 P0b 接手所需的状态与证据。

