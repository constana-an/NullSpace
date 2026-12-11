# 第七章正式美术 · 编译房间接口契约（Opera_v1，v0.1 · 2026-12-10）

计划见 `Documentation/GDD/c7/C7_Art_Plan_v0.1.md`。本文冻结 Blender 编译端（Codex）与 Unity 风格端（lead）之间的接口。改动本文要 lead 同意，并同时改两端。

## 1. 分工与文件归属

| 端 | 负责 | 可写 |
|---|---|---|
| Blender（Codex） | 从 `Tools/Blender/ch7/OperaReference/C7_OperaReference.blend` 按房间切出几何、开门窗洞、补新房间、加陈设、Cycles 烘焙、导出 | `Tools/Blender/ch7/opera/**`、`Assets/_Project/Art/CompiledOpera/**`、`Assets/_Project/Art/Chapter7/OperaKit/**`（新增贴图 / 材质源）、`Tools/ArtShots/c7_*.json`、`Documentation/ThirdPartyLicenses/README.md`（只追加行） |
| Unity（lead） | `Opera_v1` 风格、着色器、导入设置、过期检查、外观层装配、测试 | `Scripts/Editor/OperaLevelStyle*.cs`、`Scripts/Editor/OperaCompiled*.cs`、`Art/Shaders/SHD_C7_Compiled*`、`Data/Styles/LevelStyles.json`、`Resources/Chapters.json` 的 style 字段、`Tests/**` |
| 都只读 | 关卡 JSON（`Data/Levels/Level_C7_Opera.json`，由 `gen_c7_opera.py` 生成）、玩法代码、碰撞 | — |

`C7_OperaReference.blend` 冻结为只读源。需要改参考地图时，在 `Tools/Blender/ch7/opera/` 里写补丁脚本，在编译时应用，不改 .blend 本身。

## 2. 编译命令

```
Tools/Blender/ch7/opera/compile_level.sh <levelId> [roomId ...]
```

- 不给房间时编译关卡里的全部房间。哈希没变的跳过（打印 `FRESH <room>`），设 `FORCE=1` 强制重编。
- 每个房间单独启动一个 Blender 进程（`-b --factory-startup`），用 `lockf` 共用 `${TMPDIR}/nullspace-blender.lock`。成功时打印一行 `COMPILED <room> tris=<n> materials=<n> atlas=<w>x<h>`。
- 编译参数放在每个房间的配置文件 `Tools/Blender/ch7/opera/rooms/<roomId>.json` 里：取参考地图的哪些集合或对象、补丁、陈设、灯、烘焙密度和采样。一个房间一个文件，改它只会让这一间过期。

## 3. 每间房的产物

目录：`Assets/_Project/Art/CompiledOpera/<levelId>/<roomId>/`

| 文件 | 内容 |
|---|---|
| `Room.fbx` | 必须有：`Shell`（一个多材质网格）、`Axis_X`、`Axis_Z`（对齐标记，规则同第 6 章：小立方体，中心在房间局部 (1, 0.5, 0) 和 (0, 0.5, 1)）。可选：`Glass`（透明件）、`Emissive`（自发光的灯泡、灯罩，不参与烘焙）、`Vista`（房外只供透过窗看的远景，例如包厢窗外的池座穹顶）。 |
| `Light.exr` | 光照图集，存在 UV 第 2 通道（Unity 的 uv1）。内容是**只算漫反射的入射光**（irradiance，线性 HDR，不乘反照率）。Unity 端计算：反照率 × 图集 × 曝光 + 镜面（反射探针）+ 实时附加光。 |
| `manifest.json` | 字段见下表 |

manifest 字段：

```json
{
  "hash": "<ohash.py 的结果>",
  "room": "Room_LOGE13",
  "tris": 123456,
  "texelsPerMetre": 40,
  "exposure": 1.0,
  "materials": [ {"slot": "M_C7R_Gold", "baseMap": "...png", "normalMap": "...png", "maskMap": "...png",
                  "smoothness": 0.6, "metallic": 1.0, "tint": "#FFFFFF"} ],
  "hide": ["Fixture_RowW_00"],
  "lights": [ {"name": "...", "kind": "point|spot", "position": [x,y,z], "target": [x,y,z], "color": "#FFD9A8",
               "intensity": 1.2, "range": 4.0, "angle": 60, "realtime": true} ],
  "probes": [ {"center": [x,y,z], "size": [x,y,z]} ]
}
```

- 坐标一律用**房间局部**坐标，即 Unity 轴：原点在地板顶面中心，+Z 为 North，+X 为 East，单位米。
- `materials`：每个材质槽一行，贴图路径相对 `Assets/`。可以沿用 OperaReference 的贴图（`Art/Chapter7/OperaReference/Textures/**`），新做的放 `Art/Chapter7/OperaKit/**`。maskMap 按 URP 约定：R 金属度、G AO（可空）、A 光滑度。
- `hide`：编译外观已经画出的灰盒 fixture 渲染器名，例如座椅排的 Block。只关渲染器，碰撞照旧。
- `lights`：`realtime: true` 的灯在 Unity 里做成实时附加光，只用来照亮玩法物件（道具、门框、箱子），并且已经烘进图集，Unity 不会给墙面再加一遍。`realtime: false` 的灯只用于烘焙，写进来是给 Unity 端放灯具的位置参考。

## 4. 哈希（ohash.py 是唯一实现）

```
python3 Tools/Blender/ch7/opera/ohash.py <level.json> --all     # 每行一个：<roomId> <hash>
python3 Tools/Blender/ch7/opera/ohash.py <level.json> <roomId>
```

哈希 = sha256 依次喂入以下各行（UTF-8，`\n` 分隔）：
1. `style=opera-compiled-1`
2. `room=` + 该房间对象的 `json.dumps(room, sort_keys=True, separators=(',', ':'), ensure_ascii=True)`，即关卡 JSON 里整个房间对象，包括 doors、windows、fixtures、platforms、itemSlots 等全部字段。
3. `config=` + `rooms/<roomId>.json` 文件字节的 sha256；文件不存在时写 `config=none`。
4. 编译器脚本：`ohash.py` 里的固定列表，每个写一行 `script=<相对路径>:<sha256>`。
5. `source=` + `C7_OperaReference.blend` 的 sha256。
6. 配置里引用到的每个额外源文件（陈设 .blend、贴图），每个写一行 `extra=<相对路径>:<sha256>`。

Unity 端生成关卡时**调用同一个 ohash.py**（`python3`），不另写一份 C# 版本。这样哈希只有一处实现。哈希不一致时，这间房退回灰盒并报警告 `[OperaLevelStyle] <room>: stale compiled asset …`。

## 5. 几何规则（Unity 端会检查，违反就拒绝装配）

1. **碰撞不变。** 编译件不带碰撞体。所有能站的表面（地板、台阶、座椅排顶面、楼梯、平台）的视觉高度与关卡碰撞相差 ≤ 0.03 m；不能站的地方不得画成看起来能站。参考地图和关卡碰撞不一致时，**以关卡为准**改视觉，并写进对齐报告。
2. **门洞和窗洞**按关卡 JSON 开在精确位置：门是 2.2 m 见方，门槛在 Socket 原点。洞口周边 0.10 m 内不放任何几何，留给运行时的门框、门膜和门牌。窗洞同理，窗玻璃和窗框由运行时生成。
3. **运行时按名字查找的对象**（门膜、门框、`SensorEmblem_*`、提示本、吊杆、追光、道具插槽、`C7_Foyer_*`、`OperaStageCueLook` 的件、支线机关）不能被遮挡，也不能重做一份。编译件只做房间壳和固定陈设。
4. **可旋转房间（`Room_CUBE`）**：外包围盒 ≤ 房间壳外包围盒，不开窗。光照里不能出现依赖世界朝向的单向投影（例如顶上的天光），因为房间会被转到侧面。
5. **墙外**：`Shell` 不超出房间外表面 0.25 m（墙厚）。房外要看到的东西放进 `Vista`，`Vista` 不投影、不受烘焙，Unity 用 unlit 加雾显示。
6. 网格里不放文字。门牌、节目单上的字由运行时绘制，几何只做空白牌底。
7. 三角形预算：A 档房间（FOYER、STALLS、STAGE）每间 ≤ 600k；其余每间 ≤ 250k；整关同屏目标 ≤ 3M（房间剔除打开后）。超出要写理由。
8. 红色（Signal Red 系）只给可重连门。剧院的红丝绒用深酒红（oxblood），饱和度和亮度都低于门框红，Unity 端会做色差检查。

## 6. Unity 端（lead）实现要点（Codex 只读）

- `OperaLevelStyle : ILevelStyle` 包住 Greybox：先让 Greybox 装饰，然后对每间有新鲜产物的房间：在 `Geometry` 下放 `Shell`、`Glass`、`Emissive`、`Vista`，关掉被替换的灰盒渲染器（同第 6 章的 `Replaced` 规则，加上 manifest 里的 `hide`），放实时灯、盒体反射探针。其余第七章外观（`C7GreyboxDressing` 的月牙标志、`OperaStageCueLook`、`OperaFinaleLook`、`OperaBackstage`、`OperaFoyerFirstLook`）照旧运行；它们和编译壳重复的部分逐个关掉，并在代码里注明是被哪间房的编译件替换的。
- 着色器 `SHD_C7_Compiled`（手写 HLSL）：baseMap / normalMap / maskMap、uv1 采样 Light.exr、反射探针镜面、URP 附加光、雾。
- 关卡级：`Level_C7_Opera` 在 `LevelStyles.json` 里改用 `Opera_v1`，没有编译产物的房间仍然是灰盒，所以可以先切。打开 `"culling": true` 要改关卡 JSON，由关卡线（lead）去改 `gen_c7_opera.py`。
- 检查：碰撞指纹前后一致；能站的表面做高度检查（从碰撞顶面向下打射线，测到编译壳的距离）；红色检查；三角形预算。
