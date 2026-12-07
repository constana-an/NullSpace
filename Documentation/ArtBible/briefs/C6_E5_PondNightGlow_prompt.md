# 美术任务 C6-E5：POND 夜景第二轮：灯照亮墙面、檐下暖光、水面暖色倒影（2026-12-07）

C6-E4（`48c54d9d`）已合进 main（`a30ab0f1`）。白天的格窗、竹帘、挂布都收了；清晨静水里两道红门框也仍然清楚。夜景的问题还在：整间房仍是均匀的蓝灰，六盏灯像墙上嵌的小亮框，灯周围的墙几乎没被照亮；池面平均亮度只从 44.8 升到 45.2，水里的灯影只是两个小亮块。

lead 在 dot 的 worktree 从 main `a30ab0f1` 切好 `art/c6-e5`，运行：

```bash
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text C6-E5$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_E5_PondNightGlow_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-e5.log 2>&1
```

## 提示词

~~~text C6-E5
你是 NULL SPACE 的美术代理（dot）。任务 C6-E5：第 6 章「雪宿」POND 池厅夜景第二轮，接着你的 C6-E4。所有文档用中文。中途不用停下等批准：做完、自检通过、提交、写 HANDOFF 后停止。

==================== 0. 位置和边界 ====================
cd ~/Dev/NullSpace-art-c6-bath，分支 art/c6-e5（lead 已从 main 的 a30ab0f1 切好，里面已经有你的 E4）。只在这里读写和提交；不碰 ~/Dev/NullSpace 和其他 worktree；不切分支、不合并、不推送。看状态用 git status --short -uall；提交逐个 git add 明确路径；Unity 自动改写的 .meta 不提交（E4 的做法）。
规则和 E4 一样：只改 POND 专用入口（compile_pond_e4.py，可以改名或新建 compile_pond_e5.py）、POND 的 SnowInnDressing 段、ArtShots 机位；不修改共享的 compile_inn_room.py、compile_inn_room_options.py、SnowInnActLook、着色器（SHD_SnowInn_Compiled、水面着色器等）；不改关卡 JSON、碰撞、机关。其余 49 间编译房间必须保持 FRESH，只重编 Room_POND。
先读你的 HANDOFF_c6_e4.md 和 E4 的三联图（Screenshots/art_shots/c6_e4/final/），质量线只和第 5 章 Boullée 比。

==================== 1. lead 的审图意见（E4 夜景） ====================
- 夜里整间仍是均匀的蓝灰。灯只有灯罩本身亮，灯周围的灰泥、木柱、檐底几乎没有被照到，看不出“纸灯把暖光洒在墙上”。
- 池面：交接里的取样也说明了，主体亮度 44.79 → 45.21 基本没变，暖色只集中在灯边一小块。倒影里只是两个小亮块。
- 这一轮的目标：夜里第一眼就是“暖灯照着的池厅”，冷蓝只留在天空、远处和水面深处。

==================== 2. 要做的事 ====================
1) 灯照亮墙面：
   - 每盏纸壁灯在 lamp 层里要在墙上留下明显的光晕：灯上下各约 1–1.5 m、左右约 1 m 的暖色衰减，近灯的灰泥接近暖白，木柱和檐底有被照亮的侧面。
   - 纸罩本身要更亮、更像透光的和纸（灯罩亮于周围墙面，内部有骨架的暗线），不要像一块发光的平板。
   - 灯的数量可以从 6 盏调到 6–9 盏，但要有主次：北墙和东墙是两个焦点，南、西墙弱一些。
2) 檐下暖光：
   - 沿池厅一圈的檐下（E4 加了连续椽头）加一排连续的暖光：檐下吊灯笼，或者檐底被下方灯照亮的一条暖带，二选一或都做。
   - 这条暖带要在夜间高位 / 俯看机位里勾出池厅的轮廓。
3) 水面暖色倒影：
   - 只靠几何和光图做（不改水面着色器）：灯更亮、墙上光晕更大，倒影自然变大；池沿石和水边木栈道上的 lamp 层要有暖色反光，让水边一圈不是死黑。
   - 夜间同一取样区（E4 的“西窗池面主体”“低窗右侧灯影区域”），亮度均值至少提升 15%，暖色像素至少翻倍；把取样写进 HANDOFF。
4) 不能退步：
   - 黄昏、清晨两幕观感基本不变（lamp 层在这两幕权重低，自己按 SnowInnActLook 的混合确认；对照图要看得出差别很小）。
   - 第三幕静水倒影机位里 LEDGE_01 的两条红门框对比不变弱（E4 的取样方法，左右各自对比）；涟漪状态照旧打散。
   - 所有红门框、门牌、POND-6 等解谜标记在夜里仍是最醒目的东西，暖灯不能盖过它们；灯和光晕避开门洞、窗、阀门、进水口、浮台和水面活动范围。
   - POND 本轮新增 ≤ 20000 三角面（E4 之外另算）；不加碰撞（可接触的大件写提案 briefs/c6_e5_collision.json）。

==================== 3. 自检和交付 ====================
- 机位：E4 的 POND 6 个机位 + 倒影机位 × 三幕，以 a30ab0f1（E4）为「前」，三联图到 Screenshots/art_shots/c6_e5/。第三列参照这次请用第 6 章里夜景最好的一间已编译房间（自己挑，写明是哪间），不要用第 5 章酒吧。逐张看。
- 资产 QA、python3 Tools/art_check.py --staged、碰撞指纹只比 Collision/ 行必须一致、50 间编译房间 FRESH。
- 测试：Tools/verify.sh（生成 + EditMode）和 FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only，都要绿。
- 不要用 pgrep -fl / ps 打印命令行，不要 pkill。Blender 跑不起来就写「Blender 没跑成」，不要绕过或伪造。
- 写 Tools/Blender/ch6/inn/briefs/HANDOFF_c6_e5.md：每项做了什么、夜间池面取样（E4 → E5）、红门框对比取样、POND 新增面数、三幕三联图逐张说明、自检结果、没做到的和原因。提交后停止。
~~~
