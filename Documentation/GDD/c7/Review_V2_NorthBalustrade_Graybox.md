# 悖论圣殿 v2 P3：北廊桥栏杆灰盒审阅

**状态：已批准（2026-12-17），正式件制作中。**

## 任务单

- **玩家应看到什么**：走上北廊长桥时，两侧扶栏从“方墩加压顶、中间空着”变成一道完整的古典栏杆：方墩之间排满瓶式栏杆柱，下面有连续的底座。北廊几乎每个机位都能看到这道栏杆，进桥第一眼就能读出这是一座正经的石桥。
- **目标**：`Level_ParadoxSanctuary` 北廊长桥，`NorthBridge`（R 轮 lookdev 资产）两排扶栏：79 根方墩，分布在 z −35.5 和 −31.9，墩高 y 10.48–11.22，上面压着连续扶手。
- **允许路径**：两排扶栏之间的桥面（y 10.5 起，到头顶高度）不进构件。`SanctuaryGrayboxTests` 新增这个通行体积来检查。栏杆柱只放在原扶栏的平面内。
- **不动的部分**：原方墩、扶手、桥面、碰撞、灯杆和浑仪，以及入库场景文件。只加渲染件。
- **为什么只做栏杆，不做墙和灯**：
  - 实测桥两侧（x −30…−13）是敞开的，镜头 31 右侧的大墙其实已经是塔身。塔身正立面在 R6/R7 已经重做过，塔内的暗砖墙（镜头 34）留到下一轮。
  - 两侧灯杆和水庭的灯笼合在同一个网格（`PassageLanterns`）里，要替换就得整件隐藏，会牵连水庭，所以这轮不动。
- **预算（正式件）**：两侧共约 460 根栏杆柱，用实例化或合并网格，合计 ≤ 25k 三角面，1 个材质槽（压顶石的砌体副本）。

## 灰盒构件（`Assets/_Project/Resources/Sanctuary/CourtGraybox.json`，546 件）

- 77 段空档，每段一条底座（高 0.08 m，宽 0.18 m）。
- 栏杆柱 0.07 m 见方，从底座顶到扶手底，柱距约 0.2 m。

## 机位与证据

- 镜头表：`Tools/BuildTour/c7_cine_v2_north.json`（28–31、49、b1、b2）。
- 评审包：`Builds/SanctuaryCineV2/p3-nave1/Sanctuary.app`，加 `-sanctuaryCourtGraybox <json>` 显示灰盒。
- 三联图：`Builds/SanctuaryCineV2/graybox_north/triptych_graybox_north.jpg`，单张在同目录。

## 待定

1. **栏杆柱的式样**：建议做车旋的瓶式（底座、瓶身、颈、柱头），和方墩的线脚呼应；也可以只做方柱，更素。
2. **柱距**：现在约 0.2 m，比较密。可以放宽到 0.25 m，让远景更通透。
3. **桥头和塔门前的开口**：都保持开着，没有加栏杆。

## 批准记录

| 批准人 | 时间 | 对象 | 条件 | 修改意见 |
|---|---|---|---|---|
| 用户（项目负责人） | 2026-12-17，对话中回复“批准，都按你的建议做” | 本文件 546 件灰盒，三联图 `Builds/SanctuaryCineV2/graybox_north/triptych_graybox_north.jpg` | 按资产流程做正式件；只加渲染件，碰撞零差异；栏杆柱只在原扶栏平面内，不进桥面通行体积 | ① 车旋瓶式栏杆柱；② 柱距放宽到约 0.25 m；③ 桥头和塔门开口保持开着 |

## 正式件（2026-12-17）

- **源件**：`Tools/Blender/ch7/SanctuaryV2Court/build_north_balustrade.py`（可重建）。脚本直接从 `NorthBridge.fbx` 读取 79 根方墩的位置，生成 `SanctuaryV2North.blend` 和 `Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2North_Balustrade.fbx`。
- **规模**：77 个物体（每段空档一个）、390 根栏杆柱，共 24,324 个三角面（预算 25k），1 个材质槽。
- **按批准意见**：
  - ① 车旋瓶式栏杆柱：六边形车旋体，从底座、瓶身、颈到柱头，柱身平滑着色。
  - ② 柱距按空档均分，约 0.25 m。
  - ③ 开口保持开着。
- **底座**：两级，下层埋进方墩 1 cm，看不到的端面和底面不导出。
- **接入**：`SanctuaryCourtWall.Pieces` 第四件。评审包日志记为 `renderers=77 … placed=True`，材质用压顶石的 CourtMasonry 副本。只加渲染件，不改入库场景，不加碰撞。
- **四项自检**：
  - **资产 QA**：`AssetQA_North.json`，ERROR 0。第一版 29,928 个三角面，超出预算，后来去掉轮廓的一道环，并删掉看不到的底座面，降到预算内。两条警告：
    - "只有平涂色"：运行时会换成场景材质。
    - "最低点不在地面"：构件坐在桥面上。
  - **引用一致**：`SanctuaryCourtWallTests` 第四个用例检查落位、预算和无碰撞体；`SanctuaryGrayboxTests` 的桥面通行体积仍然保留。
  - **碰撞**：入库场景和碰撞文件都没有改动，碰撞零差异。
  - **实景**：评审包 `Builds/SanctuaryCineV2/p3-north1`。三联图 `Builds/SanctuaryCineV2/graybox_north/triptych_formal_north.jpg`。全章 52 个镜头里，只有北廊的 29、30、31 平均像素差超过 2。
