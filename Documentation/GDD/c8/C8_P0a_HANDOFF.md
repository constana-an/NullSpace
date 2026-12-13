# NULL SPACE · 第八章《借景》P0a 完成交接

2026-12-13 · 单窗灰盒已完成 · 本地实现提交 `aa9befe2`

**下一步做 P0b 双窗。** 请读 [P0b 开发交接](C8_P0b_HANDOFF.md)，使用 [P0b 启动词](C8_P0b_START.txt)。[原启动文件](C8_P0a_START.txt)也会引导新会话从 P0b 接手。

```sh
cd /Users/shijiean/Dev/NullSpace-c8-m0 && codex "$(cat Documentation/GDD/c8/C8_P0b_START.txt)"
```

## 已验证的单窗路线

在 Unity 6000.3.28f1 选择 **NULL SPACE → Levels → C8 P0a → Generate and Open**。A 窗可以取景、取消、借入、换景、归还和再次借入。真实角色能上错梯、退回换桥、过沟、走回还桥。过沟后原桥仍在。P0a 在对岸站稳即提示到达。

[试玩与验证记录](C8_P0a_RESULTS.md)包含操作、代码入口、复现命令和日志路径。专项测试 8/8 通过。项目自动回归中 EditMode 通过 4,707 项，PlayMode 通过 878 项、跳过 130 项，均无失败。30、60、120 Hz 模拟步长下共做 675 次尝试，未发现空窗或错梯跳关。未测实体手柄、真实渲染帧率和盲玩。

## 留给 P0b 的工作

已有固定石台、横廊和桥檐碰撞。当前场景只有 A 窗，上层还桥通过测试调用验证。P0b 要加对岸 B 窗和三枚回扣，实走上层还桥、对岸提前还桥两条路线。详见[玩法计划 v0.2](C8_Gameplay_Plan_v0.2.md)和[P0 灰盒图](C8_P0_Sequence.svg)。
