# 测试分级

从对应工作树根目录运行。判定依据是本轮的执行范围、结果和实际成品。脚本见 [verify.sh](../../Tools/verify.sh)、[影响判定](../../Tools/test_impact.py)和[过滤检查](../../Tools/test_filter.py)。

## 选择验证范围

| 时机 | 命令与通过条件 |
|---|---|
| 修改游戏、提交前、合并后 | `Tools/verify.sh auto`。看判定理由，核对覆盖了本次改动。独立工作树各验自己的改动，集成后再验受影响部分。 |
| 纯文档或交接 | 核对链接、命令、版本和示例。选测输出 `nothing to test` 只说明无需跑 Unity。美术源、求解器等另有专门验收。 |
| 每日全量 | 出现 `DAILY FULL DUE` 表示过去 24 小时无成功记录。游戏工作告一段落后跑 `Tools/verify.sh full`。 |
| 完成一关或一章，交给用户试玩前 | 用目标测试类正则设置 `EXHAUSTIVE` 跑 `Tools/verify.sh auto`。若范围不全或为空，显式补跑，如 `EXHAUSTIVE=LevelC6 Tools/verify.sh play`。对照目标类清单核实慢档确实执行。 |
| 打包或阶段里程碑 | `SOLVER=1 Tools/verify.sh full`，实际构建，在目标设备运行包内 `-autoplay`，另验画面、输入、音效和存档。未测平台单列。 |

`auto` 默认从 `Logs/verify-last-green` 选基线，否则取与 main 的共同祖先，再退到 HEAD。可指定 `BASE`。它会看未跟踪文件。共用工作树中先区分自己的改动和并发改动。已验证的内容没有受影响时不用重复跑。

- `none` 直接退出，不会进入资产检查和求解器阶段。仅改求解器时直接到 `Tools/LevelSolver` 运行 `python3 run_tests.py`，按需加 `-m` 选择模块。只改 Blender 源按[资产流程](../ArtBible/Blender_Asset_Pipeline.md)验证。
- `edit` 生成并跑 EditMode。`scoped` 还跑冒烟集及命中类。共享运行时、生成器、章节表等，或选中耗时超过快档的 60%，升到 `play`。新共享代码要核对 `SHARED`。
- `play` 含每关主解。`full` 加慢档。通常按改动选求解器模块，只有 `SOLVER=1` 才要求包含全部巨型模块，`SOLVER=0` 跳过。用本轮求解器日志核对非零执行数与失败数。
- `SHARDS` 通常全量为 3，自动选中的类计划超过 300 秒也会分片，磁盘不足 15 GB 时降至 1。限定 `FILTER` 用单片，按完整名称锚定正则。下例只补跑相关类，不能代替里程碑验证。

```bash
SHARDS=1 FILTER='^NullSpace\.Tests\.PlayMode\.(InputHygienePlayTests|PlayerMovementTests)\.' Tools/verify.sh play-only
```

## 修复后防止复发

按项目原有测试写一条能抓住旧问题的断言，记录修前失败和修后通过。不能稳定自动复现时，在问题记录中保留输入、版本、路线、预期和复查证据，标注哪些还得靠人判断。

快档用例写进 [regressions.json](../../Tools/regressions.json)。每个问题一个短 ID，填复现步骤、相对 `Assets/_Project/` 的触发路径和 NUnit 叶节点全名（去掉 `NullSpace.Tests.EditMode.` 或 `NullSpace.Tests.PlayMode.`）。参数化用例填实际展开名。慢档、探针和需要实机的检查按原分级另验。用 `python3 Tools/regressions.py list` 查看。

`Tools/verify.sh auto` 会按改动补选用例。触发路径以外的修复也可以用 `REGRESSION=save-recovery Tools/verify.sh auto` 补选，多个 ID 用逗号分开。无过滤的 play 和 full 覆盖全部已登记快档。核对发生在释放锁和写绿色基线之前。漏跑、跳过、同名重复、旧结果或报告不完整都不能通过。单看历史 XML 用 `python3 Tools/regressions.py inspect save-recovery TestResults/EditMode.xml`，不更新基线。

## 核对证据

1. 批处理前确认本工作树的 Editor 已关闭。首次导入先用 `Tools/verify.sh generate`。不要在验证过程中修改正在执行的脚本。`verify.sh` 和 `publish_itch.sh` 自行取锁。直接运行 Unity 批处理先独占 `Logs/.verify.lock`，写入 owner，结束只释放本次取得的锁。锁被占用就查归属，不强删。
2. 看退出码和时间戳。0 仍须核实范围，1 表示编译、生成或前置检查失败，2 为测试失败，3 为锁等待超时，4 为范围不符，64 为参数被拒。核对 `TestResults/` 下本次生成的 EditMode、PlayMode 或各分片 XML。逐类核对实际执行数、失败、跳过和目标断言。旧 XML、空结果、全部忽略、错误范围均不能作为通过证据。
3. 修复先记录原故障的版本、存档和输入，再沿同一路线复测，并覆盖相邻操作、错误路线和恢复。测试应能抓到旧故障。未复现、未执行、执行失败分开记录，不能通过放宽断言消除失败。
4. 构建核对 `totalErrors = 0`，再启动实际产物。保留输出路径、对应版本和独立日志。使用 [Editor 与批处理参考](EditorReference.md)的命令构建 Mac 包。以仓库默认包名为例，选一个未占用的日志名运行。

```bash
"Builds/macOS/NullSpace.app/Contents/MacOS/NULL SPACE" -batchmode -nographics -autoplay -logFile "$PWD/Logs/autoplay-$(date +%Y%m%d-%H%M%S).log"
```

核对退出码 0、逐关 `[Autoplay] PASS` 和末尾 `PASS all` 的关卡与数量。执行计划查 [AutoplaySession](../../Assets/_Project/Scripts/Puzzles/AutoplaySession.cs)。整链从菜单出发，按结构化章节的教学、规定翼数、终章及其余章节执行，最后测原型。覆盖全部翼加 `-allwings`。指定 `-level` 只测该关。普通试玩直接跳关可能改真实存档，使用独立测试存档。自动通关的 `progress-autoplay.json` 不能替代真实续玩和旧档测试。无图形模式不验画质、声音或帧时。

## 维护测试

- 单项达到 20 秒标 `[Exhaustive]` 并记实测时长和日期。已由求解器证明的错误路线、死路和组合矩阵也放慢档。每关保留一条以 `MainSolution` 或 `Autoplay_Main` 开头的快档主解。并发审计的警报线 25 秒不改变 20 秒规则。
- 探针与截图工具在类上标 `[Explicit]` 或用环境变量配合 `Assert.Ignore`，禁用方法级 `[Explicit]`。用 `Core/GameClock` 计时，强制步长后调用 `TestRunClock.Restore()`。绿色运行自动维护 `Tools/test_timings.json`，不手改。
- 下线但仍保留文件的关卡测试降入慢档。移除关卡、清理冻结内容的重复断言时，删除测试前列明清单并取得用户确认。每个里程碑用 `Tools/test_shards.py` 的 `slowest 20` 和 `audit` 核查本次 XML。
- 场景缓存按内容哈希判断，查 `[GenerateCache] miss` 的首个变化。生成器新增外部输入时补进指纹。需要强制重建可用 `NULLSPACE_GENERATE_FORCE=1` 或 `-forceGenerate`。生成、构建和碰撞指纹须核实真生成。
