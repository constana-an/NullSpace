# 第 5 章道具 A2：镜子 / 曲柄 / 投影体 / 坑沿（影子桥 + 镜子，2026-11-21）

依据：契约 `Architecture/Ch5_Mechanics_Contract.md` §3（影子桥 + 镜子）、§7.1（Blender 优先）；风格同 A1（`Chapter5_Boullee_Direction.md`：浅石灰岩 #D9D1C1、深色楣带 #2A2825、Signal Red #C8322B 只用于可交互的部分）。
**本轮只出资产 + 预览 + 本说明，不接玩法和生成器**（P2a 在另一个 worktree 用灰盒占位，换皮时按 §4 做）。

## 1. 文件

| 文件 | 内容 |
|---|---|
| `Tools/Blender/ch5/props/build_props.py` | 全部道具的 bpy 脚本（几何、UV、顶点色、AO 烘焙、FBX 导出、Cycles 预览） |
| `Tools/Blender/ch5/props/build_all.sh` | 一条命令重建：`Tools/Blender/ch5/props/build_all.sh`（约 1 分钟）；`PREVIEW=1` 同时出预览图（约 5 分钟）；`CASTERS="1.6x1.6x9 1.2x1.2x6 2x1x4"` 指定投影体尺寸（平面 x × 平面 z × 高，米）；`PIT_DEPTH`（默认 8）、`AO_SAMPLES`（默认 256）。走 `BLENDER_LOCK` 锁，和房间编译器排队 |
| `Assets/_Project/Art/Models/Ch5/Props/*.fbx` | 道具（LFS）。导入器 `ModuleImportPostprocessor`（`Art/Models/` 下全部生效）：米 1:1、`bakeAxisConversion`、**不导入材质**、保留作者法线、可读 |
| `Assets/_Project/Art/Models/Ch5/Props/props_manifest.json` | 每个道具的部件、父子关系、枢轴（Unity 坐标）、包围盒、三角形数 |
| `Assets/_Project/Art/Shaders/SHD_Boullee_Prop.shader` | 道具用的手写 HLSL（见 §3） |
| 预览（不入库） | `~/Dev/NullSpace/Screenshots/ch5_art/a2/`：`a2_mirror.png`、`a2_mirror_poses.png`（三种姿态）、`a2_mirror_back.png`、`a2_crank.png`、`a2_casters.png`、`a2_pit_edge.png`、`a2_group_shadow.png` / `a2_group_chasm.png`（方柱的硬影横跨沟槽，影子区按 `ShadowBridgeMath.ShadowPolygon` 同法算出并画成深色实心，亮处只有极淡光雾） |

贴图：复用 A1 的 `Art/Textures/Boullee/TEX_Boullee_Ashlar.png`（_Tex0）、`TEX_Boullee_Smooth.png`（_Tex1），没有新贴图。

## 2. 道具（坐标都是 Unity：+Y 上，+Z 北 / 正面）

三角形数为 Unity 导入后的数（Blender 侧略多，是车削圆心处的退化三角形，导入时被剔除）：

| FBX | 部件（三角形） | 合计 |
|---|---|---|
| `SM_Ch5_Mirror` | Mirror_Base 1958 · Mirror_Yaw 756 · Mirror_Tilt 1416（含镜面 72） | 4130 |
| `SM_Ch5_Crank` | Crank_Post 234 · Crank_Wheel 1004 | 1238 |
| `SM_Ch5_Caster_160x160x900` / `_120x120x600` | Caster | 44 / 44 |
| `SM_Ch5_PitEdge_Straight_200` / `_100` / `_50` | PitEdge | 82 / 54 / 54 |
| `SM_Ch5_PitEdge_CornerOut` / `CornerIn` | PitEdge | 74 / 10 |

### 2.1 镜子 `SM_Ch5_Mirror.fbx`
层级（导入后）：
```
SM_Ch5_Mirror               (FBX 根，原点 = 底座地面中心)
├─ Mirror_Base              静止：两级方台 3.2 m / 2.76 m + 石鼓 + 深色刻度环（每 5° 一刻，每 15° 长刻）+ 固定轴承环
└─ Mirror_Yaw               localPosition (0, 1.16, 0) = 偏航轴（竖直，过原点）；转台 + 深铜 U 形叉 + 两侧轴承座 + 指针（指 +Z）
   └─ Mirror_Tilt           localPosition (0, 1.74, 0) → 世界 (0, 2.90, 0) = 耳轴（局部 X 轴）= 镜心；铜边框 + 背壳 + 耳轴
                            + 镜面圆盘 r = 1.10 m（在镜心前 1.2 cm，法线 = Mirror_Tilt.forward；顶点 UV2.y = 6）
```
- 镜面没有单独成对象：Blender FBX 导出的“烘焙坐标轴转换”在第三层子物体上会算错变换（实测 `Mirror_Face` 导入后位置 / 旋转错乱），不烘焙又会给每个节点留一个 90° X 旋转。所以镜面并入 `Mirror_Tilt`，着色器按表面模式 6 画成抛光镜面。要单独处理镜面（平面反射、闪光）时按 UV2.y = 6 取子网格，或在 Unity 里拆。
- 镜面外径 2.44 m（铜边 r = 1.22），镜心高 2.90 m，总高约 4.1 m，底座占地 3.2 × 3.2 m。
- 静止姿态（所有 localRotation = 0）：镜面竖直、法线 +Z，正对应契约 `MirrorNormal(tilt = 0, yaw = 0)`。
- **姿态公式**（与 `ShadowBridgeMath.MirrorNormal(t, y) = (cos t sin y, sin t, cos t cos y)` 一致，原型 `LookRotation(n, up)` 同义）：
  - `Mirror_Yaw.localRotation = Quaternion.Euler(0, yawSteps[step], 0)`
  - `Mirror_Tilt.localRotation = Quaternion.Euler(-tilt, 0, 0)`（关卡常量，生成时设一次）
  - 镜面世界法线 = `Mirror_Tilt.forward`。已在 Unity 里实测：yaw 30°、tilt 25.7° 时镜面三角形的平均法线 = (0.451, 0.434, 0.780) = `MirrorNormal(25.7, 30)`。
- 间隙：0 ≤ tilt ≤ 90 全范围内镜框不碰叉架（tilt = 0 时镜框下缘离横梁 0.12 m）。
- 关卡 JSON `mirrors[].position`：建议定为**镜心**（原型就是这样摆的）；那么 FBX 根放在 `position − (0, 2.90, 0)`。若 P2a 定成底座地面点，直接放根。

### 2.2 曲柄 `SM_Ch5_Crank.fbx`
```
SM_Ch5_Crank                (原点 = 石柱地面中心，正面 +Z：玩家站在 +Z 一侧)
├─ Crank_Post               静止：方座 0.84 + 方柱 0.6 × 1.24 + 楣带 + 方帽 0.76；+Z 面上青铜轴套
└─ Crank_Wheel              localPosition (0, 0.98, 0.30) = 轮轴（局部 Z 轴 = 轴线）；Signal Red 手轮 r = 0.35（6 辐）+ 铜毂 + 顶部红色手柄（铜球头）
```
- 交互：`Crank_Wheel.localRotation = Quaternion.Euler(0, 0, angle)`。建议每档转 **−90°**（从玩家看顺时针），0.45 s 动画与镜子同步（契约 §3.1.5），用 `SmoothStep`；拒绝（站在桥上）时轮子来回抖 ±8° 两次 + 契约要求的“曲柄闪红”。手柄在顶部 = 静止姿态，转动一眼可读。
- 交互碰撞体由玩法层加（建议 `BoxCollider` 0.76 × 1.36 × 0.76 盖住石柱 + 轮子前伸到 z = 0.67），模型不带碰撞体。
- 准星高度：轮心 0.98 m，眼高 1.6 m 的玩家在 1.5 m 外自然对得到。

### 2.3 投影体 `SM_Ch5_Caster_<W>x<D>x<H>.fbx`（厘米）
- 默认出 `160x160x900`、`120x120x600`；关卡用到别的尺寸就加 `CASTERS="… 2x1x4"` 重建（任何长方体都行，名字自动按尺寸命名）。
- 单个对象 `Caster`，**原点 = 盒子中心**（关卡 JSON `casters[].center + size` 直接对应：`transform.position = center`，不缩放）。
- **轮廓严格等于盒子**：底座、柱身、帽都是同一截面、共面分段（只换颜色 / 贴图），没有收分、出挑、尖顶 —— 影子逻辑只认长方体（原型报告问题 6）。柱身方块砌（1.6 × 0.8 m 块），底座 / 帽是整石，两道深色楣带（#2A2825）。
- 也可以用 `localScale` 套到其他尺寸，但贴图会被拉伸；正式关卡请按尺寸重建（每个只有 44 个三角形）。

### 2.4 坑沿 `SM_Ch5_PitEdge_*.fbx`
约定：沟沿线沿局部 X，**坑在 +Z**，平台在 −Z，原点 = 沟沿线上、平台地面高度（y = 0）。
| 件 | 范围 |
|---|---|
| `Straight_200` / `_100` / `_50` | x ∈ [−L/2, L/2]；压顶石 0.6 m 宽（z ∈ [−0.6, 0]）+ 向坑里挑出 6 cm 的唇口 + 0.24 m 厚；每米一道 6 mm 深缝；下面是深色坑壁（PIT_DEPTH，默认 8 m） |
| `CornerOut` | 平台凸角（平台 = x ≤ 0 且 z ≤ 0，坑绕在 +X、+Z 两侧）：压顶石方块 [−0.6, 0]² + 两面唇口 + 两面坑壁 0.6 m 宽 + 45° 斜缝。两条直边的直段从离角点 0.6 m 处开始 |
| `CornerIn` | 平台凹角（坑 = x > 0 且 z > 0 的象限）：只补压顶石方块 [−0.6, 0]²，两条直段从角点开始 |
- 拼法：直段首尾相接（缝在两端各留半宽，拼起来正好一道缝）；转向用绕 Y 旋转 90° 的倍数。沟边长不是 0.5 m 的倍数时，最后一段用 `localScale.x` 拉伸（≤ 20% 看不出）或加一个尺寸再跑一次脚本。
- 坑壁：深色石（#4F4941）+ 每 1.2 m 一道更深的水平缝，烘焙的 AO 随深度变暗到 12%（`pit_dark`），坑底建议在 Unity 里放一片近黑面 + 雾（契约 §3.4“坑要真的深、有雾”）。压顶石顶面与地面齐平（y = 0）：放的时候抬 2–5 mm 防 z-fighting，或在编译房间里把地面在沟边让出 0.6 m。
- 影子面（沟上的那层面）不在本包里：它是运行时着色器（读 CPU 遮罩，契约 §3.3），坑沿只负责边缘和深度感。

## 3. 顶点格式与着色器

与 `SHD_Boullee_Compiled` 同一套顶点布局（`Tools/Blender/ch5/boullee/bgeom.py`），所以既能用新着色器，也能（退一步）直接用房间着色器：

| 通道 | 内容 |
|---|---|
| `COLOR` | 色调（sRGB 字节）；石材 = 概念色板，青铜 #8C7554 / 深铜 #4B4135，镜面 #D9DDE0，信号红 #C8322B |
| `UV0` | 贴图坐标（以平铺次数计） |
| `UV1` | (ao, ao)：Blender 里按角点射线算的环境遮蔽（道具自身 + 地面），**不烘方向光**（道具会转、会被摆到任何地方） |
| `UV2` | (贴图 id, 表面模式)：贴图 0 Ashlar / 1 Smooth / 7 无；模式 **4 石材、5 青铜（金属）、6 镜面（抛光金属）** |
| `UV3` | (ao, 0)（房间着色器模式 4 的蓝通道） |

**`NullSpace/SHD_Boullee_Prop`**（新，`Art/Shaders/`）：石材 = 贴图 × 色调 /`_TexMean` ×（SH 环境光 × ao + 主光 × 阴影）；金属 = 色调当 F0 的反射（`GlossyEnvironmentReflection`，用场景反射探针）+ 主光高光 + 少量铜锈漫反射；接收并投射主光阴影；SRP Batcher 兼容。材质参数：`_Tex0` = Ashlar、`_Tex1` = Smooth、`_TexMean` 0.62、`_Ambient`、`_Sun`、`_Exposure`（与房间的 `_Exposure` 对齐）、`_MetalSmoothness` 0.55、`_MirrorSmoothness` 0.96。
- 镜面要“像镜子”需要该房间有反射探针（建议在镜子处放一个 Realtime / OnAwake 的探针，或用整厅的烘焙探针）；没有探针时镜面只反射天空 SH，读成磨亮的银盘。
- 若暂不建新材质：用 `SHD_Boullee_Compiled` 也能画（模式 ≥ 4 读顶点光 = ao），但不受太阳光、没有金属反射，只作临时。

## 4. Unity 换皮步骤（P2a 之后，玩法线或美术线做）

1. 新风格代码（`BoulleeLevelStyle` 或其后继）在生成时为每个 `mirrors[]` 实例化 `SM_Ch5_Mirror.fbx`，按 §2.1 放根、设 `Mirror_Tilt` 的 tilt，把 `Mirror_Yaw` 交给 `MirrorController` 作为转动对象（替换灰盒的 `MirrorPlate`），`TryTurn` 动画只插值 `Mirror_Yaw.localRotation`（0.45 s，契约 §3.1.5）。
2. 每个 `cranks[]` 实例化 `SM_Ch5_Crank.fbx`，朝向让 +Z 对着玩家来的方向；`Crank_Wheel` 交给曲柄的 `IInteractable` 表现（转 / 抖 / 闪红，闪红可以给 `Crank_Wheel` 的渲染器换 `_Exposure` 或叠色）。
3. 每个 `casters[]` 实例化对应尺寸的 `SM_Ch5_Caster_*`（缺尺寸 → 报错并提示 `CASTERS=` 重建，或回落灰盒）。
4. 影子面的四周按 §2.4 拼坑沿（直段 / 凸角 / 凹角），坑深 = 影子面 y 到坑底。
5. 全部道具用一份 `MAT_Boullee_Prop`（`SHD_Boullee_Prop`），**不加碰撞体**（外观层契约；碰撞由 `LevelGameplayBuilder` 给）。
6. 生成器重构后用 `LevelSceneFingerprint` 比对 `Collision/` 行不变。

## 5. 已知限制 / 待定

- 镜子 / 曲柄的 AO 是在静止姿态下算的（转起来以后叉架与底座之间的遮蔽略有偏差，看不出）。
- 坑壁的水平缝按 1.2 m 从压顶下沿算起：不同深度的沟可以直接拼，但 `PIT_DEPTH` 要和关卡一致才不会穿出坑底。
- 镜面没有做“光柱从镜面出发”的体积光：那是运行时光柱（契约 §3.4 复用 `SHD_LightBeam`），起点用 `Mirror_Tilt` 的世界位置（= 镜心）。
- 预览里的影子桥 / 光雾是 Blender 示意，正式外观是运行时的影子面着色器。
