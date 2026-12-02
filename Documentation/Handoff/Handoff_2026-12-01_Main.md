# 交接 2026-12-01（主线 lead，晚）

新会话先读这份，再读 `CLAUDE.md`。这份交接替代 `Archive/Handoff/Handoff_2026-11-29_Main.md` 里所有关于「待合并」的内容。

## 1. main 现状（`bb77b69e`，未推送）

| 提交 | 内容 |
|---|---|
| `53bab70e`、`bb77b69e` | itch 试玩发布（另一会话；`Tools/publish_itch.sh`、`Core/UpdateCheck`、存档备份） |
| `197e89af` | 第 4 章第二批（Antigravity 写，subagent 审过 + lead 修 5 处：讲堂立方体提示刷新、铃拒绝音高、`ResaveCurrentIfAny` 只更新星标 / 铃、星标存档延到 Start 之后、东侧光孔框高度） |
| `94ae9cc7` | 合并 `ch6-p2-water`：③ 水位与倒影、④ 雪修复（台沿 2.0 m、升降台停靠 0–1.8 m）、平台修复（半程 Undo 恢复偏移 + 目标、长帧防夹扫掠）、回廊 Navy 边线（挂在 `InteractionPoints/` 下，lead 同意） |
| `4ed9e91d` | 第 6 章概念 `Documentation/GDD/c6/Level_C6_Concept_v0.1.md`（用户已回复 §8 五个问题） |

**验证（`bb77b69e`）**：EditMode 4155/4155；PlayMode 全量 779 通过 / 3 跳过（C5 截图测试）/ 0 失败（SHARDS=1，37 分钟）；求解器全套没跑（里程碑再跑）。
**审阅构建**：`Builds/macOS-review-1201/NullSpace.app`（Development，846 MB，0 错误）；构建内 autoplay Water_01、Snow_01 PASS。机器人录屏截图 `Screenshots/review1201/picks/`，**用户看过，③ ④ 灰盒通过**。

两个未跟踪文件 `Tools/Blender/c3_school_concept.py`、`Tools/Blender/school/shots/doors.json` 不是本线的，别提交也别删。

## 2. 第 6 章：下一步（用户已同意方向，还没开工）

7 个机制全部灰盒完成（P1 ①②⑤、P2 ⑥⑦④③，契约 `Architecture/Ch6_Mechanics_Contract.md`、`Ch6_P2_Mechanics_Contract.md`）。现在做整章大关，三条线并行：

1. **三幕细设（lead 写，用户确认）**：每幕一份，格式照 `GDD/c4/zones/`：房间尺寸、门位、主解、错误路线、求解器证明。顺带定：三个彩蛋具体是什么、第三幕脚印题路线。这是唯一需要用户拍板的一步。
2. **大关小系统（agent，worktree `~/Dev/NullSpace-ch6-p2`，从 main 开新分支）**：
   - 换时段：走出本幕出口门自动切换（傍晚 → 深夜 → 清晨），按上一幕结果设下一幕初始状态（如满雪斗数 → B 池初始水位）。
   - 彩蛋存档 id（`c6.egg.shoji` 这类稳定 id，写存档，不计入通关统计，暂不做成就界面）。
   - 章末「走下山」：新的章末方式，不能改坏其他章的俯瞰章末镜头；减少运动时直接淡出。
   - 每个系统自带沙盒 + 测试，不依赖幕的细设。
3. **美术（agent，worktree `~/Dev/NullSpace-ch6-art`，分支 `ch6-art` 在 `40cfd489`，要先 rebase / 合 main）**：③ 水、④ 雪沙盒的雪宿外观；三个时段的光照样板。质量基准只比第 5 章 Boullée。

用户已定的第 6 章规则全在概念文档 §8 和 memory `project-ch6-p2-plan`。

## 3. 其他待办（不挡第 6 章）

- **第 5 章试玩**：用户用 `~/Dev/NullSpace-ch6/Builds/macOS-c5p0/NullSpace.app`（worktree `NullSpace-ch6` 别删）。`Testing/Playtest_Ch5_v0.1.md` 的时段规则过时：首次入夜后从 W / E 门回大厅保持夜晚，N 门回白天，没改。
- **第 4 章评审剩余建议（没修）**：ShaftHub 每帧分配委托；`Ch5FlowTests` 用 `Level_01_Intro`；学校章末镜头路径无碰撞检查；几处测试断言偏弱；区域重置时铃和星标行为不一致；没有星标 / 铃「存档 → 重启 → 读档」的 PlayMode 测试；记忆收集与星标的设计重叠要问用户。
- **平台**：被挡后小幅蠕动（约 2 cm、0.5 s 停）没修；`Sandbox_Platform_01` 有同样 0.2 → 1.6 结构没改。用户决定不排查其他关卡的 1.0–1.45 m 高差。
- Issue #68（融冰后约 1 s 一帧尖峰）：静态分析报告 `Documentation/Reports/Issue68_Melt_Spike_2026-12-01.md`，没加 marker。

## 4. 规矩（本会话新增 / 确认）

- **少重复测试**：每个分支合 main 后跑一次全量 PlayMode；单纯 rebase 不跑；磁盘 > 15 GB 才 `SHARDS=3`，否则 `SHARDS=1`（约 37 分钟）；求解器全套只在里程碑跑。
- **main 工作区和 itch 会话共用**：它会跑 `verify.sh` 和 `publish_itch.sh`（同一把锁 `Logs/.verify.lock`）。`unity build` / `unity run` 不走锁，先自己 `mkdir Logs/.verify.lock` 拿锁再跑，跑完删。提交只 `git add` 明确路径，暂存后立刻提交。
- 磁盘：2026-12-01 清理后约 29 GB 空闲（用户批准删了 shard 目录、旧日志、截图归档、uv / puppeteer / playwright / gradle 缓存；**保留 `~/.codex/sessions`**）。
- 只在用户要求时开 subagent；codex 可用（`codex exec -m gpt-6.2-sol -s workspace-write`，沙箱写不了 git 索引，改动留在工作区由 lead 提交）。
- 不推送远端，除非用户点头。
