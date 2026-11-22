# 第 5 章美术方向：布雷（Boullée）编译房间（A1：星空穹顶厅，2026-11-21）

依据：概念图 `Screenshots/ch5_concept/ch5_04_dome_night.png`（README 见同目录）、契约 `Architecture/Ch5_Mechanics_Contract.md` §7.1（Blender 优先：建模、UV、贴图、烘焙都在 Blender；Unity 只做玩法、交互和运行时会变的光）。
样板关：`Data/Levels/Sandbox_Boullee_01.json`（大厅 `Room_H` 22.4×4×22.4、无顶 + 前室 `Room_A` 6×4×6），风格 `Boullee_v1`（`Data/Styles/LevelStyles.json`）。

## 1. 管线

```
关卡 JSON + Data/Styles/BoulleeRooms.json（房间形体参数）
  └─ Tools/Blender/ch5/boullee/compile_level.sh <levelId> [roomId …]      # Blender 无界面，Cycles（Metal）
       → Assets/_Project/Art/CompiledBoullee/<levelId>/<roomId>/{Room.fbx, Light.exr, manifest.json}   (LFS)
  └─ LevelSceneGenerator → BoulleeLevelStyle（Editor/BoulleeLevelStyle.cs）
       读 manifest → 校验哈希 → 藏掉灰盒墙 / 地 / 顶和 manifest.hiddenFixtures 里的碰撞块外观
       → 挂 Room.fbx（材质 SHD_Boullee_Compiled，无碰撞体）→ 用 Opening_* 标记对齐门洞（误差 ≤ 5 cm，否则报错）
       → 实时层：光柱、地面回弹点光、Volume
```

- **哈希**：关卡 JSON（LF 归一）+ roomId + `STYLE_VERSION` + 编译脚本全文 + `BoulleeRooms.json`。任何一项变了，该房间在生成时报 `[BoulleeLevelStyle] … STALE` 并**回落到灰盒外观**（玩法不受影响），重跑 `compile_level.sh` 即可。
- **重编**：`Tools/Blender/ch5/boullee/compile_level.sh Sandbox_Boullee_01`（两间房约 2 分钟；`BOULLEE_DENSITY`（默认 16 纹素/米）、`BOULLEE_SAMPLES`（默认 512）可调；预览可 `BOULLEE_SAMPLES=64`）。编译器带锁（`BLENDER_LOCK`），可与其他 Blender 任务排队。
- **贴图**：`Blender -b --factory-startup -P Tools/Blender/ch5/boullee/gen_textures.py`（节点图 → 烘焙 EMIT → PNG，`Art/Textures/Boullee/`）：Ashlar 2048（方块砌，4D 环面噪声保证无缝）、Smooth 1024、HallFloor 2048（同心环嵌线 + 错缝石板 + 深色圆心，不平铺）、Slab 1024。全部归一到线性均值 0.62，着色器除以 `_TexMean`，所以颜色由顶点色（`bpal.py` 的色板 = 概念 README 的色板）决定，贴图只给明暗纹理。
- **离线预览**：`Blender -b -P Tools/Blender/ch5/boullee/preview_room.py -- <房间目录> <输出前缀>`（Eevee 复刻着色器，4 个巡检机位 + 概念机位），不用开 Unity 就能看烘焙结果。
- **巡检**：`Tools/BuildTour/c5_boullee.json`（与原型同 4 个机位），Development 构建里 `-tour shots -level Sandbox_Boullee_01 -tourShots … -tourOut … -frametimes`。

### 脚本分工（`Tools/Blender/ch5/boullee/`）

| 文件 | 内容 |
|---|---|
| `bpal.py` | 色板（顶点色 sRGB）、贴图槽、贴图平铺尺寸、着色模式（0 烘焙 / 1 自发光 / 2 不受光 / 4 顶点光） |
| `bgeom.py` | 网格缓冲、自有 chart 系统 + 货架装箱（不用 smart_project）、车削（lathe：u = θ·r、v = 轮廓长度，每圈按 2πr/平铺取整保证无缝）、平面 / 网格开洞 / 盒子 |
| `bshapes.py` | 房间形体：`domeHall`（圆厅）、`box`（普通方房）；门洞、门侧壁 + 暗"门后小间"遮挡体、灯光布置 |
| `compile_boullee_room.py` | 建场景 → 装箱 → Cycles 烘焙（图集 + 顶点）→ 去萤火点 / 保边平滑 / 外扩 → EXR + FBX + manifest |
| `bhash.py` | 输入哈希（C# 侧 `BoulleeCompiledRoom.HashOf` 镜像实现） |
| `plinth_blocks.py` | 圆形基座的碰撞块（见 §4） |

顶点格式：COLOR = 色调（sRGB）；UV0 = 贴图重复；UV1 = 光照图坐标，或顶点光的 (r,g)；UV2 = (贴图号, 模式)；UV3.x = 顶点光的 b。

## 2. 烘焙 vs 实时

| 内容 | 方式 | 说明 |
|---|---|---|
| 地面、基座、门龛、石阶踏面 / 立面、鼓座墙、檐部 | **烘焙图集**（Cycles DIFFUSE 直接 + 间接，不含反照率） | 阳光经圆眼落地的光斑和它的反弹、石阶的接触阴影都在图里 |
| 40 根柱子、穹顶凹格 | **顶点烘焙**（每个角一份光） | 面积大、频率低，省图集；穹顶单独一遍，只在这一遍打开一盏向上的面光（Cycles 烘焙不认 light linking，所以按对象开关灯） |
| 星孔 | 自发光（`_Emissive` 40）+ Volume Bloom | 不参与烘焙：烘焙时藏起来，但每个孔放一块只在烘焙里存在的堵头（`occ`）——开着的孔是针孔相机，会把天空投成地面 / 石阶上的一圈圆斑（r4 的教训） |
| 圆眼里的天空圆盘 | 不受光（`_UnlitLight` 2.2） | 烘焙时藏起来，否则会把圆眼堵死 |
| 光柱 | **实时**：`SHD_Boullee_Shaft`，解析式光线–圆柱求交 + 14 步步进，软边、随深度衰减、浮尘与细纹，深度裁剪（被地面 / 人挡住） | 加法混合、正面剔除、ZTest Always + 自己按深度裁 |
| 光斑回弹 | 实时点光 `BoulleeBounce`（range 9、强度 2.2） | 让走进光斑的玩家 / 箱子被照亮（烘焙光不照动态物体） |
| 动态物体主光 | 无阴影方向光 0.25 + 暗三色环境光 | 只给门框、膜、玩家等非编译物体一个方向感 |
| 后期 | 全局 Volume `MAT_Art_Boullee_Volume`：ACES、Bloom 0.8（阈值 1.2）、对比 +8、暗角 0.2 | 星孔辉光、光斑高光 |

曝光：编译材质 `_Exposure` 1.2；颜色 = 色调 × 贴图 / 0.62 × 光 × 曝光（HDR，交给 ACES）。

## 3. 纹素密度与图集

| 房间 | 图集 | 纹素密度 | chart 数 | 烘焙面积 | 顶点光面积 | 三角面 | 烘焙时间（M3，512 采样） |
|---|---|---|---|---|---|---|---|
| Room_H（穹顶厅） | 2048² | 16 / m | 304 | 5792 m² | 1469 m² | 约 3.7 万 | 约 60 s（图集）+ 3 s（顶点） |
| Room_A（前室） | 256² | 16 / m | 9 | 165 m² | 0 | 42 | 数秒 |

导入：Light.exr 线性、**不生成 mipmap**（mip 会把光斑亮度渗进相邻 chart，石阶上出现白点）、Clamp、BC6H；贴图 sRGB、三线性、各向异性 8、BC1；HallFloor Clamp。

## 4. 圆形基座的碰撞

玩法碰撞只来自关卡 JSON。4 m 高的圆形基座（半径 10 m，北侧 10 m 宽门龛敞开）用 **96 个轴对齐 `Block` 固定物**（`Plinth_000…`）拼成内接阶梯形：

- `python3 Tools/Blender/ch5/boullee/plinth_blocks.py Assets/_Project/Data/Levels/Sandbox_Boullee_01.json Room_H [--radius 10] [--bay 10] [--dev 0.25]` 重写这些块（离墙 / 顶 1 mm，尺寸向下取到 0.1 mm，避免"必须完全在房间内"的舍入报错），自带抽样检查：圆外 0 个漏点，块伸进圆内最多 0.245 m（玩家在圆厅边缘最多早 25 cm 被挡住，看不出来）。
- 四个角各补一块，补上对角方向的缝。
- 块的灰盒外观由编译器列进 `manifest.hiddenFixtures`，风格层藏掉；碰撞体保留。
- 石阶（1.0 m 一级）目前只是外观：样板关里人走不上去（基座 4 m 高、无台阶碰撞）。真关卡要上石阶时，同样用每级一圈的块近似，或改走 v2（契约里的"圆形碰撞"如有需要再提）。

## 5. 构建体积与帧时

- 新增资源（构建报告，未压缩）：Light.exr 4.0 MB、Room.fbx 3.3 MB、HallFloor 2.7 MB、Ashlar 2.7 MB、Smooth 0.7 MB、Slab 0.7 MB，前室约 0.07 MB，合计约 **14.1 MB**。Release 构建不含 `Sandbox_*` 场景，所以只有进了章节表的关卡才会带上这些资源。
- Development 构建（OSXUniversal，不压缩）629.8 MB、0 错误。
- 帧时：见 §7。

## 6. 和概念图的差距（诚实清单）

- **门龛**：概念里 H-2 是石板 + 圆形浮雕的密封门，这里仍是通用的深蓝框 + 灰膜；门牌是灰盒 TextMesh 牌，不是概念里的黑石刻字。
- **地面**：概念是抛光、能映出光斑的地面；这里只有一点掠射提亮（`_Sheen`），没有反射。中心的红圈感光板没做（样板关没有传感器）。
- **石阶**：踏面 / 立面的明暗差比概念弱，远处几级读起来像一片斜面；接缝是贴图里的，不是几何倒角。
- **穹顶**：凹格层次来自顶点光，近看凹格内角没有接触阴影；星孔是规则方点，概念里更大小不一。
- **光柱**：解析圆柱，没有真正的体积阴影（玩家挡光时光柱本身不变，只是落点被深度裁掉）。
- **比例人影**、浮尘粒子（概念里看得到光柱中的尘）：光柱里只有着色器噪声，没有粒子。
- **整体偏亮、偏暖**：对比表里概念图的基座和石阶是暗灰，这里是亮米色，夜的感觉弱一档。一个旋钮就能压（`BoulleeLevelStyle.Exposure` 1.2 → 约 0.85，不用重烘），但会降低地面 / 墙的可读性，留给试玩时定。
- **帧时尖峰**：关垂直同步时有 25–35 ms 的周期性尖峰（与第 3 章 / C2 T1 的"双峰帧间隔"现象一致，开垂直同步时未测），未查。
- 石阶无碰撞（见 §4）。

## 7. A1 验证记录

5 轮巡检（`Screenshots/ch5_art/a1_r1…r5`，定稿 r5，复制到主工作区 `Screenshots/ch5_art/a1/`，对比表 `compare_concept_proto_a1.jpg`：概念 | 原型 | A1）。

| 轮 | 改动 |
|---|---|
| r1–r2 | 首版；地面极坐标扇形在圆心烘出热点 → 方格地面；光照图 mip 把光斑渗到石阶 → 关 mip |
| r3 | 穹顶太暗 → 单独的 vault 顶点烘焙 + 只照它的向上面光；石阶踏面萤火点 → `sample_clamp_indirect` 1.5；曝光 1.2 |
| r4 | 门牌被门龛顶切掉（门牌块 2.7–3.6 m，龛顶 3.4 m）→ 龛顶 3.75 m + 编译器校验；去萤火点（≤ 5 texel 的亮簇） |
| r5 | 地面 / 石阶上一圈圆斑 = 星孔针孔投影 → 烘焙堵头 |

帧时（r5，M3，1920×1080 窗口，关垂直同步，Development 构建，`[Tour] frames`）：

| 机位 | 帧数 | 中位 | p95 |
|---|---|---|---|
| bay_up | 1431 | 3.06 ms | 14.4 ms |
| dome | 2158 | 2.72 ms | 12.7 ms |
| doors | 1599 | 2.93 ms | 16.7 ms |
| tiers_south | 1617 | 2.86 ms | 16.7 ms |

p95 高是关垂直同步时的周期性 25–35 ms 尖峰（每秒 1–3 次），开垂直同步 / Release 未测。

## 8. A3 美术样板路线 `Sandbox_Boullee_02`（2026-11-22）

一条短路线给美术验收：**前室 A → 穹顶厅 H → 影桥厅 B（转镜子）→ 走影桥 → 出口 E**。新关卡文件，已有关卡 JSON 一字未改；风格 `Boullee_v1`（`LevelStyles.json` + `BoulleeRooms.json`）；P2a 数据结构不变。

- 打开：`open -n Builds/Ch5ArtSample/NullSpace.app --args -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -level Sandbox_Boullee_02`（Development 构建；Release 不含沙盒）。
- 走法：出前室北门 A-1 → 穹顶厅北墙 H-1 进、H-2 出（两门在同一门龛壁上，太阳池在两门之间的地面）→ 影桥厅近岸（8 m 高的石台，门在南墙 8 m 处）→ 镜座左前方的红色手轮按一次 E（按住 E = 预览下一步的影子，虚线轮廓）→ 石柱的影子横跨深坑成桥 → 沿桥走到远岸 → B-2 → 出口房 EXIT 垫。掉进坑 = 回近岸。
- 房间坐标都在出生点 60 m 内（`PlayerRespawn.respawnDistance`），否则传送 / 远处房间会被当成"掉出关卡"。

### 编译器（Blender，`Tools/Blender/ch5/boullee/`）

| 项 | 做法 |
|---|---|
| a 门龛 | `bshapes.door_niche`：门洞外 0.25 m 宽、0.20 m 深的石门套 + 0.06 m 帽檐（出挑 0.08 m），门牌板周围一圈深色石板（`tablet`）+ 小檐口；壁带避让门龛顶。抬高的门（`elevation`）门槛面、门套从门槛起。Unity 侧门牌板改成深色无光材质、浅暖字（`BoulleeShadowHallStyle.RestyleNameplates`）。 |
| b 石阶 | 踏面 #E2DACA / 立面 #C8BFAF；每级前缘 6 cm 出挑、8 cm 厚的鼻线（底面朝下，烘出一道接触阴影），远处的级也分得开。 |
| c 太阳池 | 太阳 `sunAngle` 1.4°（软边）、`sunStrength` 14、暖色 (1.0, 0.88, 0.70)；曝光不变。原来的白色硬斑变成暖色软边光斑 + 墙面反光。 |
| d 影桥厅 | 新形式 `pitHall`：深坑（坑壁石 `pit`、坑底 `pit_floor`）、两岸石台（顶面 slab、坑侧面只参与烘焙）、镜座、门龛、壁带、天花板方形天窗（在镜子正上方，太阳从这里进）+ 天窗喉部 + 天空；镜子 / 手轮 / 石柱用只参与烘焙的遮挡体，烘焙光和实时影子位置一致。`manifest.realtimeSun = true`。 |

### Unity（只做实时与交互，`Scripts/Editor/BoulleeShadowHallStyle.cs`）

- 道具换成 A2 的 FBX（`SM_Ch5_Mirror` / `SM_Ch5_Crank` / `SM_Ch5_Caster_*` / 坑沿套件），**不加碰撞体**（`Place` 发现碰撞体就抛异常；生成器前后碰撞签名比对仍生效）。新增 `SM_Ch5_Caster_200x200x600`（Blender 道具脚本加一个尺寸）。
- 影子表面 `SHD_Boullee_ShadowSurface`：影子 = 冷色深石片（0.5 m 细格提示"能走"），光 = 坑上方一层暖雾 + 浮尘，交界 = 实心侧一条暖亮边（屏幕上 ≥ 1.6 px），预览 = 移动的虚线轮廓 + 增 / 减格的条纹；仍不读阴影图（画面 = 碰撞体）。坑里两层深度雾。
- 实时光：`BoulleeMirrorLight` 在相机进入影桥厅时把主光转到镜子的反射方向（强度 × `LightFactor`，软阴影），出厅恢复；房间壳 `SHD_Boullee_Compiled._RealtimeSun = 1` 只在 pitHall 房间接收主光阴影，其余房间仍只用烘焙光。天窗光柱用 `AddShaft`（位置来自 manifest `report.shaft`），镜面反射光柱用 `SHD_LightBeam`，镜面有实时反射探针（OnAwake 一次，128）。
- `BoulleeMirrorArt`：镜头偏航跟随 `MirrorController`，手轮每次转 90°（0.45 s 缓动），被拒绝时手轮抖动 + `_Flash` 红闪。

### 证据

- 截图：`Screenshots/ch5_art/sample_before/`（原资产）、`sample_after/`（关垂直同步那次）、`sample_after_vsync/`；对比表 `Screenshots/ch5_art/sample_compare.jpg`（每行 BEFORE | AFTER，10 个机位）；巡检脚本 `Tools/BuildTour/c5_boullee_sample.json`。
- 编译资产：`Art/CompiledBoullee/Sandbox_Boullee_02/` 8.8 MB（Room_H 2048 图集 111 s、Room_B 1024 图集 23 s，512 采样）；`Sandbox_Boullee_01` 因编译脚本哈希变化同步重编（7.3 MB）。
- 帧时（M3，1920×1080 窗口，Development 构建，中位 / p95 ms；后台窗口偶发 5–16 分钟的停顿，该段剔除并标注）：

| 机位 | 前·关垂直同步 | 后·关垂直同步 | 前·开 | 后·开 |
|---|---|---|---|---|
| 01 前室门 | 2.49 / 4.04 | 2.52 / 3.60 | 16.68 / 18.53 | 16.66 / 18.69 |
| 02 进厅 | 5.86 / 35.7 ¹ | 6.36 / 42.2 ¹ | 16.67 / 18.65 | 停顿，剔除 |
| 03 门龛 | 2.83 / 10.3 | 2.80 / 11.3 | 16.66 / 18.66 | 16.68 / 18.66 |
| 04 石阶 | 2.64 / 10.8 | 2.75 / 10.6 | 16.66 / 18.67 | 16.66 / 18.65 |
| 05 太阳池 | 3.14 / 21.2 | 3.19 / 20.7 | 停顿，剔除 | 16.68 / 18.66 |
| 06 镜子 + 手轮 | 2.94 / 15.0 | 3.30 / 15.5 | 16.66 / 18.67 | 16.67 / 18.66 |
| 07 坑前 | 3.00 / 15.8 | 2.98 / 15.4 | 16.67 / 18.66 | 16.67 / 18.66 |
| 08 按住预览 | 3.15 / 15.2 | 3.19 / 15.9 | 16.67 / 18.67 | 16.67 / 18.66 |
| 09 成桥 | 3.05 / 16.0 | 3.15 / 15.8 | 16.67 / 18.65 | 16.67 / 18.60 |
| 10 桥中 | 3.12 / 16.3 | 3.14 / 15.8 | 16.67 / 18.67 | 16.67 / 18.64 |

¹ 02 段紧跟在后台停顿之后恢复（前后两次都是），不代表稳态。"后"取第二次运行（第一次运行时机器负载 ~10，p95 偏高到 40 ms，已重跑）；"后·开 02"两次都撞上停顿。p95 的 10–20 ms 是关垂直同步时既有的周期性尖峰（§6），与本次改动无关。

### 和概念的差距（A3 之后）

- 影桥厅的坑壁 / 坑底在近处读起来偏"褐色水面"（雾层 + 深色石），不像概念里的深渊；坑沿套件只在桥两侧的平台边。
- 按住预览时手轮挡住视线下半部（站位离手轮近），预览条纹在镜头里只露出两侧。
- 门洞的膜仍是通用粉灰色；门龛石门套已做，但门本身还是"膜"，不是概念里的石门。
- 影子交界的亮边是着色器画的，不是真实光照的半影；实时主光的阴影与它位置一致，但实时阴影本身是硬边 + 软阴影过滤，没有烘焙那样的大半影。
- 穹顶厅的地面仍无反射；石阶鼻线是几何的，但踏面接缝仍是贴图。
