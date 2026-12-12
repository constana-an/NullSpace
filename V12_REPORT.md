# V12 第 04 步 · 夜街街角灰盒 + 五机位（G1，接手：Claude takeover）

分支 `v12/04-street`。按要求没有启动 Unity / Blender / verify.sh；C# 用 Unity 自带 csc 做了编译检查，规则部分用离线程序跑过。**场景没有重新生成，也没有截图**，下面「主 agent 要跑的」列了需要在 Unity 里做的事。

## 1. 夜街的几何、陈设和碰撞从哪里来

| 项 | 来源 |
|---|---|
| 几何 | Blender 源 `Tools/Blender/ParadoxSanctuary/V10_3/Paradox_Sanctuary_V10_3.blend`（不在 `Tools/Blender/ch7/`）→ `export_paradox.py` / `export_lookdev.py` 导出 `Art/ParadoxSanctuary/V10_3/Lookdev/ParadoxV103_Lookdev.fbx`。街道相关网格有 `SM_PS_Street_Brick_And_Dressed_Arch`、`SM_PS_Street_Bronze_Lamps_And_Windows`、`SM_PS_Street_Paving_And_Stairs`、`SM_PS_V10_3_Street_Corner_Basalt_Base / Rock_Key`、`SM_PS_V3_Opera_Portal_Archivolt_And_Street_Trim`。坐标换算：Unity = (−bx, bz, −by)。 |
| 材质 | `SceneData.json` 的 finishes + `Lookdev/SurfaceStyles.json` → `ParadoxWalkLookdev.Stone/Water`。正式场景运行时由 `OperaStreetLight.Apply`（`ParadoxStreetArrival` 调用）把街和水庭的石材换成 `SHD_OperaMasonry` 的副本，并调整路灯、补光、Bloom。 |
| 灯 | `SceneData.json` lights → `ParadoxWalkTestBuilder.AddLighting`（路灯 `Street_Lamp_0/1`、`Street_East_Lamp_0/1`，都是 Baked）。正式场景的光照数据由 `ParadoxCampaignScene.Build` 重新绑定到 `OperaStreetLighting.asset`（烘焙来自试玩场景 `Sandbox_ParadoxSanctuary_V103`）。 |
| 陈设 | 都在编辑器生成代码里：`ParadoxWalkFinish.Apply`（试玩场景）、`ParadoxArcadeLamp.Place`、`ParadoxHeadgateWheel.Place`（正式场景）。夜街不经过 ArtParts。 |
| 碰撞 | `ParadoxV103_Collision.fbx`（`export_paradox.py` 的 `solid_names`，街道部分是 Paving_And_Stairs、Brick_And_Dressed_Arch、Opera_Portal_Archivolt）→ `ParadoxWalkTestBuilder` 生成 MeshCollider。 |
| 生成链 | `ParadoxWalkTestBuilder.Build` → `Scenes/Sandbox_ParadoxSanctuary_V103.unity`（烘焙源）→ `ParadoxCampaignScene.Build` 复制成 `Art/ParadoxSanctuary/Level_ParadoxSanctuary.unity`（正式场景，入库），并加菜单、到达逻辑和陈设。 |

## 2. 五个机位 `Tools/BuildTour/v12_street_views.json`

在 `Level_ParadoxSanctuary` 里跑（`-tour shots -level Level_ParadoxSanctuary -tourShots Tools/BuildTour/v12_street_views.json -tourOut <dir>`）。除出生点外，全部用 `walkto` 沿正式路线走过去（BuildTour 走到超时会判 FAIL），所以能走到就证明正式游玩可达，不靠传送。

| # | 镜头名 | 位置（脚底，Unity 世界坐标） | 朝向 | 说明 |
|---|---|---|---|---|
| 1 | `01_door113` | 歌剧院 STAGE 北墙前 4 m | `face Socket_STAGE_Paint 4` | **在另一个关卡里跑**：`-level Level_C7_Opera -tourShots Builds/Visual12/Evidence/04-street/v12_street_door113.json`。113 门的标签在 `Socket_STAGE_Paint`（Stage 门，`concealed`）。门后背景只在第二次换景时出现，要用拍 `c7_backing_round2` 时的那个状态。工单只允许新建一个 JSON，所以这份放在 Evidence 里。 |
| 2 | `02_threshold` | 出生点 (3.3, 0, 26.15)，刚跨过 113 门 | 偏航 180，俯 6° | 新街角 A/B 在画面左墙。 |
| 3 | `03_lamps` | (3.3, 0, 16.3)，台阶下两盏矮灯之间 | 偏航 180，仰 4° | 看拱门和拱门里的圆顶。 |
| 3b | `03b_lamps_back` | 同上 | 偏航 20，俯 3° | 补充镜头：回看来路（113 门）和右侧的新街角，比较 A/B 时用。 |
| 4 | `04_bridge_front` | 水庭入口 Court turn (3.23, 1.5, 8.24) | lookat (−12, 3, 3.5) | 下桥前的高处全景：桥、双层拱廊、瀑布、圆顶（与 V11 Court.png 同一点，略抬高）。 |
| 5 | `05_look_back` | Lower gallery (−18.88, −4.5, 8.24) | lookat 夜街拱门 (3.3, 3.2, 11.96) | **等效回望点**：没有核实左侧桥廊桥面的碰撞，所以用正式路线上水庭对岸的点回望夜街拱门。概念机位是在左侧桥廊上回望，确认可走后可以替换。 |

两份 JSON 都用编译出来的 `BuildTour.ValidateSteps` 检查过：valid。

## 3. 街角灰盒 `Scripts/Editor/V12StreetCorner.cs`

- **挂点**：`ParadoxCampaignScene.Build` 在 `ParadoxArcadeLamp.Place(campaign)` 之后调用 `V12StreetCorner.Build(campaign)`。只进正式场景，不碰试玩场景和它的烘焙，也不用重烘。代价是灰盒不进 lightmap，靠光照探针和环境光着色。选定版本后如果要进烘焙，把这次调用移到 `ParadoxWalkTestBuilder`，再重烘。
- **切换**：常量 `V12StreetCorner.Current = Variant.A`；环境变量 `NULLSPACE_V12_STREET=A|B|None` 优先（`None` = 不加）。
- **A 剧院侧门**：石门套、小雨棚和托架、凹进去的深色门扇、两道横档、一根横向锁杠（不画门把手，不亮灯），远端一块空白铭牌。
- **B 关闭的票窗**：矮柜台、窄台面、卷帘（四道横肋）、窗楣、空白招牌和宽雨棚。
- **两版共有**：两侧墙脚各一条路缘石；暗侧（−X）只加一根深色落水管（含雨斗和管脚），大面积暗面保持不动。
- **位置**：亮侧（+X）墙，两盏壁灯（z 19.54、25.09）之间，中心 z 22.9。这个位置是用 V11 的 Street.png 反推的：拟合出相机 (3.3, 1.75, 26.2)、俯 11°，对上两盏壁灯的像素位置，误差约 2 px。那里原来是一个不透光的窗框。
- **几何测量**：生成时用场景里的碰撞做射线测量，得到地面、两侧墙面、台阶起点和门廊端点，不写死。还会临时给街道附近的美术网格加 MeshCollider，检查每个零件身后的墙是否平整（±4 cm）、前面有没有窗框或灯挡着；用完立刻删掉临时碰撞体。候选中心 22.9 / 22.5 / 23.3 / 22.1 依次试；都放不下时打 Warning 并跳过，不会让正式场景生成失败。
- **规则**（`Check`，生成前执行）：
  - 头高 2.4 m 以下伸出墙面不超过 0.33 m，比玩家胶囊半径大约 7 cm。这是贴墙的薄件，玩家只是贴墙走的位置稍有变化，碰撞和可走区域不变。
  - 没有悬空件。
  - 不碰台阶、门廊和壁灯。
  - 没有共面的可见面；埋进墙里和地面以下的面不算。
  - 离线测试：A、B 各在 3 组墙距 / 端点假设下跑过，主位置都通过；B 的 23.3 候选会因为碰到壁灯被拒，规则按预期生效。
- **不加碰撞、不加灯**：一个 MeshRenderer，不挂 Collider，不新增 Light 或反射相机。
- **预算**（A、B 相同）：18 个盒子，**216 个三角形**，432 个顶点，**1 个渲染器**，**2 个材质槽，都是已有材质**（`M_PS_LimestonePale` 石、`M_PS_V10_3_Street_Dark_Bed` 暗部），**新材质 0**。工单说的是尽量一个材质槽；我用了两个，因为只有一个槽就做不出「门明显关着」的暗门扇。石材槽在运行时会和街面一起换成 `SHD_OperaMasonry` 的共享副本，不增加批次种类。网格有米制 UV 和切线，石材贴图比例与墙一致。
- **网格资产**：生成时写到 `Assets/_Project/Art/Chapter7/V12StreetCorner/V12_StreetCorner_<A|B>.asset`。
- **立面示意**：`Builds/Visual12/Evidence/04-street/elevation_A.png`、`elevation_B.png`（按假设墙距画，不是引擎截图）。

## 4. 只调间接光和粗糙度的版本

`OperaStreetLight.cs` 加了开关，缺省关；构建启动时带 `-v12StreetIndirect` 打开。打开后环境反射强度 ×1.35，街道和水庭石材副本的 `_Smoothness` ×0.78，日志里有 `[V12 Street] indirect trial …`。烘焙的 lightmap 里有大部分反弹光，运行时动不了；要改反弹本身得重烘，这里没做。同一个构建带不带这个参数各跑一次 tour，就能 A/B 对比。

## 5. 验证

- `NullSpace.Editor`（本分支全部 Editor 源码）：csc 0 错误。
- `NullSpace.Runtime`：编辑器宏和播放器宏下各编一次，都是 0 错误。
- 离线程序：从 `V12StreetCorner.cs` 原样抽出 `Plan` / `Check`，链接真实的 UnityEngine.CoreModule 运行，结果见上。
- 没有在 Unity 里生成，也没有截图。墙面的真实位置以 Unity 里测量为准；如果测出来和反推的差太多，生成器会报 `unexpected street`。

## 主 agent 要跑的（需要 Unity）

1. 在本 worktree 打开 Editor（或批处理），执行 `NullSpace.EditorTools.ParadoxCampaignScene.Build()`（菜单 NULL SPACE/Levels/Update Paradox Sanctuary campaign scene）。看日志里的 `[V12 Street] variant A: … floor …, left wall x …`，确认测量值合理、没有 `moved along the wall` / `corner skipped`。
2. 构建后跑 tour 截 A 版：`v12_street_views.json`（夜街），以及 Evidence 里的 `v12_street_door113.json`（歌剧院）。然后设 `NULLSPACE_V12_STREET=B`，重跑第 1 步和 tour，得到同机位的 B 版。再带 `-v12StreetIndirect` 跑一次，看间接光版本。
3. 夜街、水庭各测一次 P95（目标 ≤ 18 ms）；碰撞指纹应该不变（灰盒没有碰撞体）。
4. 选定版本后提交重新生成的 `Level_ParadoxSanctuary.unity` 和 `Art/Chapter7/V12StreetCorner/*.asset`。

## 撤销

`git revert <本提交>`，或者在 `ParadoxCampaignScene.cs` 删掉 `V12StreetCorner.Build(campaign);` 这一行，然后重新生成正式场景；临时关掉用 `NULLSPACE_V12_STREET=None`。间接光开关缺省就是关的，不带参数没有任何影响。
