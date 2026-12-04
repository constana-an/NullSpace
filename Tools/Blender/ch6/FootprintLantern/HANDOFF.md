# 雪宿 · 石灯之铃

带铃石灯共用一套灯体、铜铃和拉绳。可用于第一幕侧院的 FP_SIDE_1、第三幕后院的 FP_BYARD_1 和 FP_BYARD_2，也可先在 Sandbox_SnowInn_Footprints_01 的 FP_Y_1 核验。铜铃保留原模型的空心铃身和铃舌，灯体新增固定挂座，浅色拉绳末端用靛蓝拉环让玩家看见手该拉哪里。

## FBX 与挂载

按第五、六章的现有 FBX 轴向和单位导入。比例为 1，导入法线，关闭 Generate Colliders。Blender 的 X、Y、Z 对应 Unity 的 X、Z、Y。

| 分件 | 原点及挂载 |
| --- | --- |
| SM_SnowInn_FootprintLantern_Body.fbx | 石灯地面中心，正面是 Unity +Z。挂到下文的 VisualFacing，局部位置和旋转为零 |
| SM_SnowInn_FootprintLantern_BellPull.fbx | 铃顶原点。挂到既有 Lantern_<id>_BellPivot，局部位置和旋转为零。铃、铃舌、拉绳和拉环整体随原摆动轴转动 |
| SM_SnowInn_FootprintLantern_StartCircle.fbx（可选） | 地面中心，石片标在现有 1.50 米半径上。挂到 VisualFacing，局部位置和旋转为零，使用时隐藏旧 StartCircle 的渲染器 |

保留 InteractionPoints 下的 Lantern_<id>、原尺寸 BoxCollider、FootprintBell、铃轴和脚印记录与重放。灯体约 0.64 米宽、1.31 米高，沿用原 0.60 × 1.30 × 0.60 米碰撞。檐口和铃略向外伸，保持为纯美术。起步圈石片顶面约 4 毫米，脚印表现仍由游戏绘制。

### 摆动轴朝向

现有 FootprintBell.Update 直接将铃轴局部旋转写为 Euler(0, 0, angle)。把原来的水平朝向放到静态子节点 VisualFacing，保留脚本引用的原铃轴。VisualFacing 位于原灯体根下，局部位置为零，旋转沿用生成器朝向房间中心的 LookRotation。把既有铃轴挂在其下，局部位置设为 (0, 1.04, 0.30) 米，局部旋转设为单位旋转。这样灯体挂座和铃同向，响铃后拉环也继续朝院内。FBX 中的铃轴原点与这处锚点对齐。

### 替换旧渲染

隐藏旧 Base、Post、Fire、Cap、Bell 渲染器。已经编译过的脚印庭院还会由 compile_inn_room.py 的 yard_lantern 把旧石灯烘进房壳 relief，请在接入这套模型时把该处旧灯几何从房壳编译排除。沿用原附近暖光或保留一盏合适的暖色局部光，避免叠一盏。已有碰撞、铃的交互和起步圈判定保留。

材质槽和参数写在 UnityHandoff.json。石材与浅色织物带两张 sRGB 平铺贴图，点亮部位用 AmberPaper 与 LampKernel。铃体保留原材质槽。网格检查、FBX 回读及摆动净空数据分别在 MeshQA.json、FBXRoundtrip.json 和 SwingQA.json。起步圈的石片按设计分开，UV0 有意平铺，灯体接缝保留隐藏面。

先在沙盒从约五米处确认铜铃、浅色绳和拉环的轮廓。从入口走进起步圈，录完走一圈再拉铃，检查正反摆动时没有碰到灯体，并确认脚印照常重放。渲染预览在 Screenshots/ch6_art/footprint_lantern/。
