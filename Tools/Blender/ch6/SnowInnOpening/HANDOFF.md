# 第六章雪宿 · 山门正面到雪院孤门

场景按 `Act1_Dusk_v0.1.md` 和 `Tools/LevelSolver/c6_snowinn/act1_dusk.py` 的房间与门位组装。山门正面沿用第三幕山门背面的木梁、雪檐和山纹匾，入口门框用靛蓝。雪院的孤门沿冰道东西向穿过。南侧进来先看见孤门的剪影，绕到东面看到暖色木构大堂，绕到西面看到冷色冰槽回廊。

## FBX 挂载

导入沿用雪宿现有 FBX 轴向与单位，导入法线。八件 FBX 都用房间局部坐标。挂到各自房间的美术节点，局部位置设为零，Y 轴旋转设为 180°，比例设为 1，关闭 Generate Colliders。

| FBX | 房间 | 内容 |
| --- | --- | --- |
| `SM_YD_GateApproach.fbx` | `Room_GATE` | 雪地踏石、山门两侧岩壁和石灯 |
| `SM_YD_GateFront.fbx` | `Room_GATE` | 山门正面、匾和积雪 |
| `SM_YD_GateVista.fbx` | `Room_GATE` | 松树与入口远山 |
| `SM_YD_YardGround.fbx` | `Room_YARD` | 雪地、石质冰道路沿和灯笼 |
| `SM_YD_YardWalls.fbx` | `Room_YARD` | 围墙、檐口和五个预留墙门洞 |
| `SM_YD_YardDoor.fbx` | `Room_YARD` | 双面孤门和雪檐 |
| `SM_YD_YardInn.fbx` | `Room_YARD` | 北侧雪宿外立面和障子窗 |
| `SM_YD_YardVista.fbx` | `Room_YARD` | 院外雪地和远山 |

所有坐标以 Unity XYZ、米为单位。`Room_GATE` 原点为 `(0, 0, -40)`，房间尺寸 12 × 6 × 12，北侧门槛局部 `(0, 0, 6.125)`。`Room_YARD` 原点为 `(0, 0, 0)`，房间尺寸 20 × 6 × 20。孤门中心 `(0, 0, 2)`，净开口 2.20 × 2.20，东西两侧各留 1.50 米。四段冰道路沿沿用原草案的盒体位置。院外岩壁、远山与雪宿外立面在既有房间范围外参与构图。

用 `UnityHandoff.json` 里的槽名、色值和贴图配方设置材质。雪、木纹和石材用现有包的 sRGB 平铺图。烘焙光照时生成 UV2。

## Unity 验收

保留原有门膜、碰撞、门牌、冰面与传送。使用新门框时隐藏旧门框 Renderer，替换石路沿外观时隐藏对应 `Fixture_Curb_YARD_*` Renderer。雪地对应原有地板渲染，冰带仍由 Unity 的雪宿冰面表现绘制。围墙和崖壁是美术，行走边界仍按关卡配置。注意当前 Exterior 构建会生成 `Gatehouse_*`，接入时检查它与新岩壁和门位的配合。

从山门正面穿入雪院后，看见中央孤门。到东面复核 `Socket_YARD_TFF → Socket_HALL_01` 和暖帘的 PlayerOnly 规则，到西面复核 `Socket_YARD_TFB → Socket_LANE_01`。预览中的门内画面是 Blender 场景透视合成，冰面和内景占位都在预览集合。

七处开口的测试见 `ClearanceQA.json`。网格和 FBX 回读见 `MeshQA.json`、`FBXRoundtrip.json`。UV0 有意平铺，建筑接合处有隐藏面，平面的松树端盖在 FBX 导出时三角化。渲染预览放在 `Screenshots/ch6_art/snow_inn_opening/`。
