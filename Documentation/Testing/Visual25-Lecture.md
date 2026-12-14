# 学校 · 把阶梯教室的座席做进地面

2026-12-13，基于 `1ef0b852`。本文记录 Blender 空间样板。后续已做成 [Unity 可玩版](Visual25-Lecture-Unity.md)，可以[从二楼门口开始试玩](../../Builds/Visual25/v25.0-r9/阶梯教室.command)。

## 从讲台回望

[V14 侧面实机](../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/r1-school-seats.png)里，三排桌椅靠北墙，横向只占 7.7 米中的 1.7 米。玩家看得最清楚的是一块阶梯状的木挡板，旁边还有大片平地。单独把这组桌椅搬走，房间几乎没有变化。

建议把后半间教室做成整片抬高的水磨石地面。中间留 1.6 米宽的走道，左右各有四排固定长桌，每侧每排四席，共 32 席。绿色墙裙沿座席升高，末排背后接木格栅和扶手。即使拿掉桌椅，靠地面、过道和墙裙也能看出这是一间阶梯教室。

![从讲台看向四排座席](../../Builds/Visual25/Evidence/lecture-1ef0b852/r6/rake.png)

## 从二楼进门

[V25 初始姿态](../../Builds/Visual25/Evidence/pass-8cb01e5e/School/shots/control/before.png)里，玩家脚下是教室转正后的后墙。这个角度尤其需要看清每排桌椅怎么固定。样板把桌腿和椅座都固定在台阶上，每排靠过道的一端装一块铜牌。转正以后，中央走道对着黑板，讲台偏在一侧，给玩家留出向一楼出口走的空间。

[从二楼门口往里看](../../Builds/Visual25/Evidence/lecture-1ef0b852/r6/entry.png) · [侧转时回看入口](../../Builds/Visual25/Evidence/lecture-1ef0b852/r6/turned.png) · [侧面看排距](../../Builds/Visual25/Evidence/lecture-1ef0b852/r6/across.png) · [后排回看讲台](../../Builds/Visual25/Evidence/lecture-1ef0b852/r6/front.png)

光影用来判断空间层次。南墙高处的亮带在样板里用外光模拟。进游戏时保留原实墙，把亮带和斜影烘焙在墙面和桌面上，不在相邻房间开孔。从二楼进门看，橙色 Z 标记和亮窗重叠，白字容易看不清。接入时要给标记留出一块实色衬底，仍由游戏按姿态更新轴向提示。

## 哪些地方已经检查过

[本机证据](../../Builds/Visual25/Evidence/lecture-1ef0b852/)按版本保留。r1 重复生成了北墙护墙板，侧面出现黑块。r2 去重后，沿原关卡光线检查，发现[顶灯挡光](../../Builds/Visual25/Evidence/lecture-1ef0b852/r2-check.log)。r3 移开顶灯，又查到[东孔上沿挡光](../../Builds/Visual25/Evidence/lecture-1ef0b852/r3-check.log)。r4 把孔框嵌回墙内，光线通过，但转正后站在中心，玩家包围盒离台阶只剩 0.1895 米。r5 把首级后移 0.35 米，检查末级时[测到了扶手](../../Builds/Visual25/Evidence/lecture-1ef0b852/r5-check.log)。r6 把扶手收在两侧，走道尽头留出 0.90 米深的平台。

[最终几何检查](../../Builds/Visual25/Evidence/lecture-1ef0b852/r6/section.json)使用 Blender 重开保存的模型。

- 在两扇门的开口内各取九点，短射线都能通过。沿 C 区设计文档给出的光束中心线，从顶孔穿到东孔，没有碰到模型。
- 每级横向测四点。八级每级高 0.15 米，最高处 1.20 米。两侧座席每排抬高 0.30 米。
- 在房间中心，用高 1.80 米、宽深各 0.70 米的包围盒近似玩家。只检查新座席和台阶，分别量出两个包围盒在三个轴上的间距，每件物体取最大的轴向间距，再从中取最小值。初始、转过一次、转正三个姿态分别为 1.385、1.85、0.45 米。该值只描述三个静止位置。

## 样板阶段列出的实机检查项

先在隔离关卡里做可走的中央台阶和两侧座席碰撞。旧版的第一排碰撞高 1.23 米，直接沿用会让玩家在空地上撞墙。同步调整 [C 区生成器](../../Tools/LevelSolver/c4_school/zone_c.py)、求解器和 [SchoolStudy](../../Assets/_Project/Scripts/Editor/SchoolStudy.cs) 的桌面细节、光斑及接触阴影。按排合并静态网格，保留近处椅背和排号的轮廓。

按 [C 区设计](../GDD/c4/zones/Zone_C_v0.2.md) 复核 24 个姿态的光路和可达性。要从二楼进门，连续转两次，从一楼离开。另测走偏后旋转、沿墙跳上末排、重置和原路返回，确认没有新增死角或借座椅跳回 4.1 米高门槛的捷径。实机重点看上下台阶时的视角起伏、侧转时的穿插和后墙落脚处。沿用 [V25 的首次选轴对照](Visual25-School.md)，另加进门到后排的自由行走，画面记录和三次计时分开。实测结果见 [r9 报告](Visual25-Lecture-Unity.md)。

## 本机复现

在工程根目录、沙箱外运行。每次使用新目录，保留原图和失败记录。只复查模型时，第一条 Blender 命令末尾加 `--model-only`。

```sh
set -eu
B=/Applications/Blender.app/Contents/MacOS/Blender
P="$PWD/Tools/Blender/school/lt_rework"
D="$PWD/Builds/Visual25/Evidence/lecture-$(date +%Y%m%d-%H%M%S)"
"$B" -b --factory-startup --python-exit-code 1 -P "$P/study_rake.py" -- "$D"
"$B" -b --factory-startup "$D/Lecture.blend" --python-exit-code 1 -P "$P/check_rake.py"
```
