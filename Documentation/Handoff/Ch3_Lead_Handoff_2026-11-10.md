# 第 3 章 lead 交接（2026-11-10）

你是 NULL SPACE 第 3 章线的 lead。用中文向用户汇报；用户负责拍板、看图、试玩。

## 先读
1. `CLAUDE.md`（全部，尤其末尾"当前状态"快照）和你的 memory（`external-agents-kimi-codex.md`、`feedback-tiered-testing.md`、`feedback-shared-worktree-commits.md`）。
2. 第 3 章：`Documentation/GDD/Levels_C3_v0.1.md`（12 关概念，终章 §F 只有方向）、`Documentation/GDD/c3/Levels_C3_*_v0.2.md`（已做 9 关的细设与求解器证明）、`Documentation/Architecture/Ch3_Mechanics_Contract.md`（机制规则，冻结）、`Documentation/Architecture/Chapters_V2_Design.md`（章节结构 v2.1，`finale` 可为数组）。
3. `Tools/LevelSolver/README.md`（求解器 v2）。

## 硬约束（用户原话）
"不改系统设置（不静音、不 pmset、不 caffeinate）；下载资产先问我；不推送远端；单工作区加 verify.sh 锁；评价画面用逐项差异，不用百分比自评。"
另：用户说"暂停测试"就立即停掉所有 Unity 运行，直到用户说继续。推送只在用户明确说"push"时做。

## 现状
- 第 3 章 = 教学 T1–T3（FOLD）→ 翼 A 双轴 / B 光束 / C 剪（各 2 关）→ 终章 F1–F3（顺序）；任意 2 翼解锁终章。
- 已完成 9 关（`Data/Levels/Level_C3_*`），求解器证明 + 机器人测试 + 构建内 autoplay 都过，用户已试玩，反馈"不错"。试玩：`Tools/playtest_c3.sh <1-9>`。**还没接入 `Resources/Chapters.json`**。
- 刚做完（`a75168a`）：门牌（每扇门上方 `<房间>-<序号>` + "→ 连接的门"，实时更新；扫描器 / 提示 / toast 同名，不再泄露 socketId）；旋转轴红点不再画在门洞上；灰盒压板不再和地板 z-fight。
- 验证：EditMode 3191/3191；PlayMode 全量 420/423（#34 偶发；#36：C3C2 / C3T2 两条机器人路线在固定步长时钟 `NULLSPACE_TEST_FPS=60` 下确定性失败，构建内 autoplay 通过，独立副本二分证明与门牌无关）。

## 并行与提交规则（同一工作区里还有第 2 章、美术、测试基础设施等会话）
- 只 `git add <自己的文件路径>`；不要 `git add -A` / `commit -a` / `stash` / `reset --hard` / `checkout .`；不删别人的 worktree / 分支（`NullSpace-art`、`-exh`、`-par`、`-trav`、`-undo` 都不是你的）。
- Unity 一次只能一个进程：测试走 `Tools/verify.sh`（自带锁）；构建 / 截图探针自己拿锁：`until mkdir Logs/.verify.lock 2>/dev/null; do sleep 20; done; echo "$$ c3" > Logs/.verify.lock/owner` …… `rm -rf Logs/.verify.lock`。放进 `Assets/` 的临时探针脚本用完立刻删。
- 分级测试：只加关卡 = `PLAY=LevelC3 Tools/verify.sh smoke`；改共享运行时 = `Tools/verify.sh play`（3 分片约 8 分钟）；里程碑 = 全量 + 构建 + 构建内 `-autoplay`（`<app>/Contents/MacOS/* -batchmode -nographics -autoplay -level <id> -logFile <绝对路径>`）。

## 外部代理
- **codex 额度已用完**，不要派。
- **Antigravity CLI 可用**：`agy -p "$(cat prompt.md)" --mode accept-edits`（非交互；还有 `--effort`、`--model`、`--sandbox`）。按 codex 的流程用：`git worktree add -q -b <分支> ../NullSpace-c3-<x> HEAD`，在 worktree 里跑 agy；完成后 lead 在 worktree `git add -A && git diff --cached --binary > patch`，主工作区 `git apply --index patch`，再 `git worktree remove --force` + `git branch -D`。先用一个小任务试它的质量和能否跑 python / Unity 的 csc 编译检查。
- Claude subagent：难题、机器人诊断、改测试（不让它跑 Unity，lead 跑）。kimi：小任务。

## 下一步（建议顺序，先问用户确认）
1. **把 9 关接入 `Chapters.json` 的 `ch3`**（teaching 3、wings A/B/C、`wingsRequired: 2`、`finale` 先留空或待定——先看 Chapters v2.1 校验是否允许没有终章；不允许就等终章）。改完跑 `ChaptersV2Tests` + smoke。
2. **终章 F1–F3 概念稿**（四种机制串联；没玩过的那条翼的机制在终章里要有一个不会失败的温和引入）→ 用户确认 → agy / subagent 出细设 + 求解器证明 → 入库 → 机器人 → 构建 → 用户试玩。
3. **#36**：在 1/60 步长下看 C3C2 箱子过两层剪口、C3T2 8 m/s 出舱口的真实行为，判断是机器人时序还是 60 fps 真机也会失败。
4. 之后：第 3 章机制的折纸外观（美术线）。
