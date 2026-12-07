# C6 E3 · SIDE / BFRONT / BYARD / YARD / COURT

五院共 9 个新增纯美术件（25,698 三角面），不替换现有表面或机关。坐标为房间局部的 Unity 米制 XYZ；部件原点落在房间原点，以便使用单位变换放置。没有引入新的第三方资产。

| 房间 | 新增内容与位置 | 保留 |
| --- | --- | --- |
| SIDE | 北侧廊下做方形木框纸灯和积雪杉枝、东端做石组。所有新件的 Z ≥ 4.846 m；灯悬挂、造型与机关底座和石灯区分。 | Z ≤ 4 的脚印带、地面石灯、门、原有通路。 |
| BFRONT | 冬季工具靠北墙挂放，最矮处 Y = 1.537 m，向院内伸到 Z = 5.508 m；没有新增地面件。 | 原脚印面和中央结冰区域（X ±3.5 m，Z ±3 m）。 |
| BYARD | 北侧廊下靠墙摆柴架、木柴和桶，西北角另放小竹篱和石组（实际挂载偏移 X = −9.3 m，以避旧雪脊）；新件 Z ≥ 4.885 m。 | 脚印带 Z ≤ 4 m；X = ±5 m、Z = 2.5 m 两个深色方块是独立压板的接物托盘，必须保留。它们分别驱动不同门，不是装饰污迹。 |
| YARD | 积雪矮枝贴西墙，石组贴北墙，保留原雪地构图。 | #73、Z = 2 m 冰面、现有灯笼和门前通路。 |
| COURT | 小片灌木贴东墙，石组贴东北墙。 | Z = -5 m 处冰带及支路、雪墙和唯一门洞。 |

- 源文件：`C6_E3_Yards.blend`。用 `build_c6_e3_yards.py` 可重建并导出 FBX；`BuildReport.json` 保存逐件三角数及边界。Unity 导入路径：`Assets/_Project/Art/Models/Parts/SnowInnExteriorE3Yards/`，沿用项目现有杉木、火山石和雪材质贴图。
- `ArtParts.fragment.json` 是 9 条新增记录，不是整个 ArtParts 文件；`Cameras.fragment.json` 是五院各两处玩家视角，每处跨三种 Act。同机位用于 before/after，不应随 Act 改变。
- `Collision.fragment.json` 只提议两处小碰撞体：SIDE 灯架、BYARD 柴架。**没有应用提议，也没有新增玩法碰撞**。石组、雪、矮枝以及 BFRONT 的挂件保持纯装饰。
- Blender 5.2.3 项目资产检查：9 FBX 与源文件均通过，0 错误，逐件 < 4,400 三角面。FBX 单独打开时的平面材质由 Unity 映射补齐；重复 UV 用于共用表面材质；贴雪底部或廊下抬高导致的离地警告为房间摆放预期。实际 Unity 三幕审图见 `Screenshots/art_shots/c6_e3/`，最终后院图在 `byard_final/`。
