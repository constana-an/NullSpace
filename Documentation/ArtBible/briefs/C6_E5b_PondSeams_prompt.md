# 美术任务 C6-E5b：POND 夜景返修：灰泥板边的蓝线、清晨上部墙带变色（2026-12-07）

C6-E5（`2b82d4e8`，art/c6-e5）夜景方向对了：墙面、檐底、池面都有暖光，取样达标，红门框不受影响。但 lead 放大原图看到两处会被玩家看到的问题，修好之后再合 main。

| 问题 | 在哪里看 |
|---|---|
| 夜里每块灰泥板的四边都有一条细的浅蓝线，整面墙像画了蓝色网格 | `after/e3_pond_s_night.png` 左侧近墙；`e3_pond_reflection_night` 水里的墙 |
| 清晨（白天也是）高处那条原本是深棕木色的墙带，变成了土黄 / 橄榄色 | `after/e3_pond_e_dawn.png` 上部一圈，和 E4 同机位对比 |

dot 在原 worktree、原分支上继续：

```bash
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text C6-E5b$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_E5b_PondSeams_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-e5b.log 2>&1
```

## 提示词

~~~text C6-E5b
你是 NULL SPACE 的美术代理（dot）。任务 C6-E5b：返修你的 C6-E5（POND 夜景）里的两处可见问题。所有文档用中文。中途不用停下等批准：做完、自检通过、提交、写 HANDOFF 后停止。

==================== 0. 位置和边界 ====================
cd ~/Dev/NullSpace-art-c6-bath，继续在分支 art/c6-e5（当前 2b82d4e8）上提交一个新提交。边界和 E5 完全一样：只改 POND 专用入口、POND 的 SnowInnDressing 段和 ArtShots 机位；不改共享编译器、SnowInnActLook、着色器、关卡 JSON、碰撞、机关；只重编 Room_POND，其余 49 间保持 FRESH；不切分支、不合并、不推送；Unity 自动改写的 .meta 不提交。

==================== 1. 问题 ====================
lead 放大 Screenshots/art_shots/c6_e5/final/after/ 的原图看到：
A) 夜里灰泥板四边有一条细的浅蓝线（e3_pond_s_night.png 左侧近墙最明显，e3_pond_reflection_night.png 水里倒映的墙也有）。整面墙像画了蓝色网格，E4 没有。怀疑是你从 E3 FBX 取出、偏移 3–5 mm 的受光面没有盖住板边（或者光图 UV 岛边缘渗色 / 采样到 sky 层），露出了下面冷色的原墙；E5 的光图密度也从 E4 的 63.3 texels/m 降到 21.7 texels/m，岛边留白可能不够。先查清是哪一个，写进 HANDOFF。
B) 清晨（黄昏也查）高处那条原本深棕木色的墙带变成了土黄 / 橄榄色（e3_pond_e_dawn.png 上部一圈，对比 c6_e4 同机位）。这一圈不该在白天变色，看看是受光面的材质 / 底色错了，还是 lamp 层在白天的权重下仍然把它染了色。

==================== 2. 要做的事 ====================
1) 修掉 A：灰泥板边在三幕里都不能出现冷色细线。受光面要完整盖住原面（或改成不需要偏移面的做法），光图岛之间留足边距；光图密度回到不低于 E4（63 texels/m 左右），面数和光图尺寸按需调整，但 POND 总三角面仍 ≤ E5 + 5000。
2) 修掉 B：高处木带在黄昏 / 清晨恢复 E4 的深棕木色；夜里可以被檐下灯照暖，但仍要读成木头，不是土黄灰泥。
3) 顺手（可选，不影响验收）：夜景现在整面墙几乎均匀地亮，像被泛光照着。如果改 A 时方便，让光晕在灯周围更集中、墙角和柱间暗一档（参照 Room_BATHG 夜景的衰减），但取样数字不能退回 E4 水平：西窗池面主体亮度均值 ≥ 70，低窗右外 ≥ 85。
4) 不能退步：红门框取样（静水 31 行、对比不低于 E5）、涟漪打散、门牌和红框在夜里仍最醒目；黄昏 / 清晨除修 B 之外不变。

==================== 3. 自检和交付 ====================
- 机位同 E5，以 2b82d4e8 为「前」，三联图到 Screenshots/art_shots/c6_e5b/。另外各出一张 1:1 的放大裁剪：s_night 左侧近墙、reflection_night 水中墙面、e_dawn 上部木带（前 / 后并排），确认 A、B 都没了。
- 资产 QA、python3 Tools/art_check.py --staged、碰撞指纹只比 Collision/ 行一致、50 间编译房间 FRESH。
- 测试：Tools/verify.sh（生成 + EditMode）和 FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only，都要绿。
- 不要用 pgrep -fl / ps 打印命令行，不要 pkill。Blender 跑不起来就写「Blender 没跑成」，不要绕过或伪造。
- 写 Tools/Blender/ch6/inn/briefs/HANDOFF_c6_e5b.md：A、B 的原因和修法、光图密度、面数、取样（E5 → E5b）、放大裁剪的链接、自检结果。提交后停止。
~~~
