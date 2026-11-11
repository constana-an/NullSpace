# 第 3 章机制的折纸外观：契约与基线（2026-11-11）

范围：FOLD（折痕板）、折叠动画、光束 + 感光板、剪口、双轴房标识，在 `Paper_v1` 风格下的外观。只动外观层，玩法代码和关卡 JSON 只读。每个包"先出对比图 → 用户点头 → 再铺开"。

## 0. 基线（P0）

图：`Screenshots/c3_paper/p0/sheet_{Fold,DualAxis,Beam,Cut}_{greybox,paper}.jpg`（四个机制沙盒，每间房四个朝向；`paper` 是把沙盒临时登记成 `Paper_v1` 生成的，未做 Blender 房间编译）。

逐项差距（折纸版）：

| 项 | 现状 |
|---|---|
| 房间本身 | 未编译的 Paper_v1：整体灰蓝、偏暗，不是已认可的编译版外观（那个只有 `Sandbox_Paper_01` 有） |
| 折痕板 | `PaperPartRenderer` 不认识 `FoldPanel` / `FoldFrame`，落到灰盒回退：一块饱和纯蓝的方板，折痕虚线看不见，折开后的框也是回退材质 |
| 已连接的膜 | 饱和纯蓝方块（没有对面房间画面时的回退色），和折痕板长得一样，分不出来 |
| 可旋转房（双轴 / 光束） | 安全带是大片饱和蓝；轴心是橙色花饰；双轴的第二根轴没有区别表达 |
| 光束 | 半透明粉色光板，能读；开口是一个白洞，没有边框 |
| 感光板 | 回退材质，受光 / 未受光看不出差别 |
| 剪口 | 白色虚线框 + 剪刀符号，能读但很细；剪开后的边是回退材质 |

## 1. 所有包共同遵守

1. 只改：`Assets/_Project/Scripts/Editor/PaperLevelStyle.cs`、`Assets/_Project/Art/Shaders/**`（新着色器手写 HLSL，URP，SRP Batcher 兼容，不用 Shader Graph）、`Assets/_Project/Scripts/Rendering/**`（新的纯表现组件）。其余文件只读。
2. 零件渲染器契约（`Rooms/IRoomPartRenderer.cs`）：每个 `BoxSpec` 建**一个**同名 GameObject（`box.Name`），位姿 = 盒子的中心和旋转，**Renderer 挂在它自己身上**，不加任何碰撞体。
3. 玩法在运行时做两件事，外观必须配合：
   - 用 `Renderer.enabled` 开关零件（折痕板折开 = 板隐藏、框显示）。所以**可见的东西必须都在这一个 Renderer 上**，不能放子物体。
   - 用 `MaterialPropertyBlock` 写 `_BaseColor` 做闪烁高亮（Navy = 选中，SignalRed = 拒绝）。所以材质必须有 `_BaseColor`，且它要明显改变外观。
4. 颜色只用 `PaperLevelStyle` 里已有的纸色常量（`PaperWhite`、`Orange`、`Charcoal`、`VellumGlow`、`ExitBlue` 等）或它们之间的插值；玩法标识色：可操作 = Orange，固定 = Charcoal。
5. 材质用 `Facet(role, color, …)` 建（`MAT_Paper_*`，生成物）；网格用 `PartMeshBuilder`。
6. 可见面最多比碰撞面凸出 3 cm。
7. 交付：一个提交，说明改了什么、每个决定的理由、**没有验证的地方**（代理不跑 Unity，编译和截图由 lead 做）。

## 2. P1 折痕板

零件（`GreyboxRoomSolver.AddFoldParts`）：
- `FoldPanel_<socket>`：整块板，门洞大小 × 墙厚。
- `FoldPanel_<socket>_Crease_<face>_<i>`：两面各 7 段竖向虚线（3.5 cm × 16 cm × 4 mm），part 也是 `FoldPanel`。
- `FoldFrame_<socket>_*`（part `FoldFrame`）：折开后留在门洞四周的 8 cm 边条。

目标：
- 板读作"一张可以折的纸"：比墙面略亮 / 略暖的纸色，和墙是两张纸（靠明度差和板四周一圈细的暗缝，不靠饱和色）。不能和已连接的膜混淆。
- 折痕读作谷折线：Orange 虚线（可操作标识），在白纸上一眼可见。
- 折开后的边条：Orange，和红框门（可重连门）的橙色门框同一族，但更细。
- 高亮：`_BaseColor` 被写成 Navy / SignalRed 时整块板明显变色。

验收（lead 做）：`Sandbox_Fold_01` 同机位前后对比图；`FoldPlayTests`、`FoldGeometryTests`、`PresentationContractTests` 通过；`Collision/` 指纹不变。
