# 美术任务 C6-E4：POND 夜间灯光层 + 墙面密度（2026-12-07）

按[资产流程](../Blender_Asset_Pipeline.md)核实本轮版本、授权和审阅记录。旧交接仅作对照，沿用仍有效的验收结果。

~~~text
/goal 补齐 POND 夜间灯光层和墙面层次。核对三幕、红门框与倒影，局部改动不能影响其他编译房间。
在指定独立工作树按 AGENTS.md 和审阅记录复核。只提交本轮路径，不切换分支、不合并、不推送。交中文 HANDOFF。
按 Documentation/ArtBible/briefs/C6_E4_PondNight_prompt.md 核对范围、验收和证据位置。只补本轮缺项，验收后停止。
~~~

## 规格与原始对照

原基线 40ceda14 集成 C6-L2 光照、C6-MECH 机关件和 C6-E3 / E3b 的池厅与院落。以下复核当次审阅留下的两处灯光问题。

~~~plain
【0. 位置和背景】
40ceda14 包含：
- 你的 E3 + E3b（POND 暖白灰泥、木护墙、石池沿、门牌；五个院子陈设；两块碰撞 Dressing_E3_* 已进 gen_c6_snowinn.py）；
- C6-L2 光照：光照贴图分 sun / sky / lamp 三层打包在 Light.exr 的 R/G/B，SHD_SnowInn_Compiled 按幕混合；夜里每间房有纸壁灯（compile_inn_room.py 的 wall_lanterns）当主光；SHD_SnowInn_Shaft 光柱；换幕 2.8 s 过渡；
- C6-MECH 机关件（箱子、纸拉门、冰槽、立门）。
先读 Tools/Blender/ch6/inn/briefs/HANDOFF_c6_l2.md（尤其「需要 lead 处理」第 1 条）、HANDOFF_c6_e3.md（含第二轮）、Documentation/Architecture/Engineering.md、Documentation/ArtBible/Chapter6_SnowInn_Direction.md。质量线只和第 5 章 Boullée 比。

【1. 问题】
a) POND 夜里没有暖灯：POND 走 compile_inn_room_options.py 的 pond_bake，没有 lamp 层，夜里整间只是变暗变蓝，和别的房间「暖灯为主光」的夜不一致。
b) POND 墙面仍偏空：E3b 加了护墙和横木，但上部大面灰泥、北侧和东侧墙仍是光板；离第 5 章的材质密度还有距离。

【2. 要做的事】
1) 夜灯：在 pond_bake 里接入 lamp 层，让 POND 夜里有 3–6 处暖色光源（纸壁灯 / 檐下灯笼 / 池边石灯，可以直接调用 compile_inn_room.py 里已有的 wall_lanterns 等函数，**只调用、不修改** compile_inn_room.py）。要求：
   - 夜里暖灯在池面上有倒影，水面不是一片死黑；
   - 黄昏和清晨的观感基本不变（lamp 层在这两幕权重低，自己按 SnowInnActLook 的混合确认）；
   - 第三幕静水倒影机位里 LEDGE_01 的两条红门框不能变弱（重拍静水 / 涟漪对照）；
   - 灯避开门洞、窗、阀门、进水口、浮台和水面活动范围。
2) 墙面密度：上部灰泥加柱间分隔、小窗或格子窗（盲窗也行）、挂饰（暖帘、木牌、竹帘）、檐下椽头；北、东墙至少各有一个视觉焦点。POND 全部新增 ≤ 40000 三角面（E3/E3b 之外另算）。不进机制禁区，不加碰撞（可接触大件写提案 briefs/c6_e4_collision.json）。
3) 只重编 POND：改完 pond_bake / POND 选项 / POND 的 SnowInnDressing 段后，用 compile_level.sh 只重编 Room_POND。其余 49 间编译房间（第 6 章 28 + 沙盒 21）必须保持 FRESH（逐间比 manifest.json 的 hash 和 python3 Tools/Blender/ch6/inn/ihash.py <关卡 JSON> <roomId>）。如果你的改动让别的房间过期，说明改到了共享输入——退回去换做法，不要全量重编。

【3. 自检和交付】
- 机位：沿用 E3 的 POND 6 个机位 + 倒影机位 × 三幕（Tools/ArtShots/ 里你的 c6_e3 机位文件），以 40ceda14 为「前」，三联图到 Screenshots/art_shots/c6_e4/，逐张看。
- 资产 QA、python3 Tools/art_check.py --staged、碰撞指纹只比 Collision/ 行必须一致、50 间编译房间 FRESH。
- 测试：Tools/verify.sh（生成 + EditMode）和 FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only，都要绿。
- 原磁盘预算要求 SHARDS=1，交付前 df -h ~ 可用空间 ≥ 8 GB。
- 写 Tools/Blender/ch6/inn/briefs/HANDOFF_c6_e4.md：每项做了什么、夜间池面亮度取样（改前 / 改后）、POND 新增面数、三幕三联图逐张说明、自检结果、碰撞提案、没做到的和原因。提交后停止。
~~~
