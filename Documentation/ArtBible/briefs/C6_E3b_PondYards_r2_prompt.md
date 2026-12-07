# 美术任务 C6-E3b：POND / 院子第二轮（lead 验收 C6-E3 后退回，2026-12-06）

C6-E3（art/c6-e3 3d6256e7）技术自检全部通过（碰撞指纹一致、29 间 FRESH、EditMode / PlayMode 绿）。lead 看了 49 张三联图后的结论：**院子陈设通过**（BYARD 柴架 / 竹篱 / 雪石、SIDE 挂灯廊在夜里尤其好），**POND 退回一轮**，另有一个旧问题必须这次修掉。仍在 dot 的 worktree、同一分支 art/c6-e3 上继续提交：

```bash
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_E3b_PondYards_r2_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-e3b.log 2>&1
```

## 提示词

~~~text
你是 NULL SPACE 的美术代理（dot）。任务 C6-E3b：C6-E3 的第二轮。cd ~/Dev/NullSpace-art-c6-bath，继续在分支 art/c6-e3 上提交（当前 3d6256e7）。C6-E3 提示词（~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_E3_PondYards_prompt.md）里的公共规则、文件分工、自检和交付要求全部继续有效，先重读一遍。中途不用停下等批准。

lead 验收结论：
- 院子（SIDE / BFRONT / BYARD / YARD / COURT）通过，不要再动，除非下面第 2 项需要。
- POND 退回。
- 碰撞提案 c6_e3_collision.json 由 lead 在合并时同步，你不用管。

==================== 1. POND 必须改 ====================
a) 灰泥墙变色了，这是回退：改前三幕都是白墙，改后黄昏读成土黄 / 褐色（e3_pond_s_dusk、e3_pond_overlook_dawn 右栏），夜里读成深灰几乎和木柱同色（e3_pond_w_night）。本章方向和 C6-E2 都要求「灰泥墙在三幕里都读成白墙」。把新灰泥贴图的反照率调回暖白（参照本章其他编译房间的灰泥，比如 HALL / GUESTC 的墙；可以在截图里取样对比），保留更细的颗粒。三幕都要验证：黄昏是被暖光染色的白墙，夜里是冷灰蓝的白墙（比木柱明显亮），清晨是白墙。
b) 还不像温泉池厅，仍然空、平：大面墙仍是光板，池子只有一圈细边，看不到石砌池沿的厚度。要求（参照第 5 章的材质密度，以及本章 BATH）：
   - 池沿：有厚度的石砌边（宽 0.3–0.5 m，顶面略高于甲板，石块分缝），不进水面和浮台活动范围；
   - 墙面：腰板（下部木板墙，高约 0.9 m）+ 上部白灰泥 + 柱间横木，打破大面光板；
   - 至少两处「温泉」要素：竹筒 / 石口出水、木桶和小凳、晾巾架、石灯、挂着的暖帘中任选，放在机关和路线之外；
   - 开口边的雪：屋檐和墙顶的积雪要连续可见。
   面数线：POND 全部新增合计 ≤ 60000 三角面。
c) 门牌：e3_pond_s 里门牌仍是很小的牌子，远处读不出。按 C6-E3 要求做成本章的小木牌，从 POND-1 入口机位能读出每块牌子上的门号。
d) 保持不变的好东西：通透木栅取代黑色台子；倒影机位里两条红门框（e3_pond_reflection_states 左栏）；涟漪时打散。改完必须重拍这张静水 / 涟漪对照，红门框不能变弱。

==================== 2. BYARD 东侧穿檐的雪脊（这次修） ====================
e3_byard_wood_dusk 里一条灰色大斜面从右上角穿过屋檐一直插到地面（GATE / E2 的远景雪脊）。这是玩家在支线里会正面看到的穿帮，比陈设重要。修法你定（例如给 GATE 远景雪脊裁切 / 加遮罩，或把这段雪脊在 BYARD 视角下降低 / 后移），要求：
- GATE 主机位 ext_gate_1 和 E2 的四向图构图不变（前后对比证明）；
- BYARD 全部机位看不到穿檐；
- 不改碰撞，不改脚印雪地。

==================== 3. 自检和交付 ====================
- 重拍 c6_e3.json 全部机位（三幕）+ BYARD 的六张，以 3d6256e7 的 final 为「前」，生成新的三联图到 Screenshots/art_shots/c6_e3b/。
- 自检照 C6-E3：资产 QA、art_check --staged、碰撞指纹只比 Collision/、29 间 FRESH（POND 若重编要 FRESH）、verify.sh + FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only。
- 在 HANDOFF_c6_e3.md 末尾加「第二轮」一节：每项做了什么、灰泥三幕取样亮度（墙 vs 木柱）、POND 面数、雪脊修法和 GATE 前后对照、截图路径。
- 提交后停止。
~~~
