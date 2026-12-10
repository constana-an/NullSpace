# Early-R1 返修三件交接（2026-12-07，分支 `art/early-details-r1-rework`）

接手 dot 停下的 R1 返修：第 3 章果盘、第 4 章军绿书包、第 4 章扫帚 + 簸箕。三件全部从头重做（不沿用 `EarlyChapterDetails{2,3}` 的旧几何），源在 `Tools/Blender/EarlyChapterDetailsR1Rework/`：

- `build.py`：bpy 无界面生成（`blender -b -P build.py -- [--only C3_CitrusDish|C4_ArmySatchel|C4_BroomAndPan]`），产出 `EarlyR1R_<件>.blend`、`export/SM_EarlyR1R_<件>.fbx`（`embed_textures=False`，export/ 不入库）、`Textures/T_EarlyR1R_<件>_Color.png`（1024²）、`Budget.json`、`Materials.json`。
- `install.py`：把 FBX / PNG 拷进 `Assets/_Project/Art/Models/Parts/EarlyDetailsR1/`，缺 .meta 时从同包已验收件克隆（新 GUID），把 `M_EarlyR1R_*` 配方并进包的 `Materials.json`。
- 摆位、参照、尺寸、判断：`Documentation/ArtBible/briefs/Early_Details_R1_Rework_brief.md`。
- 机位：`Tools/ArtShots/early_r1_rework.json`（眼高 1.6 m，每件近景 1–2 m + 远景 ≥ 5 m；参照 = 第 3 章 T1 Room_H 仙人掌陶鸟、第 4 章 301 讲桌暖水瓶）。`Tools/art_shots.py` 加了可选 `refLabel`（向后兼容，缺省仍是 "REFERENCE (ch5 bar)"）。

## 三件

| 件 | 摆位（ArtParts.json） | 做法 | 三角面 / 预算 |
|---|---|---|---|
| 陶盘和橘子 | `Level_C3_T1_FirstCrease` / Room_P 北窗窗台 (−1.55, 0.8, 4.045) | 33×13×4.4 cm 长盘（奶白 + navy 描边），三颗 9.5 cm 橘子（#D9733F = cpalette `pot`/`mesa`，色板最橙一格），深绿萼片小点 + 墨色果梗，中间一颗两片叶 #6FAE4E（暗面 #588B49）。平滑法线（50° 分硬边），无贴图无 UV2 | 3326 / 3600 |
| 军绿书包 | `Level_C4_School` / Room_304，`SchoolDesk_304_W02` 北侧方凳凳面 (−0.945, 0.45, 0.3)，翻盖朝东过道 | 30×24×9.5 cm 军挎包：大翻盖、正中一根扣带 + 钢扣、暗红五角星绣片（无文字）、两侧环、无顶提手；背带平放在凳面，绕过凳沿垂下一个松弛扭转的环（最低到凳面下 24 cm），不悬空 | 4118 / 4200 |
| 扫帚和簸箕 | `Level_C4_School` / Room_503 东墙讲台南侧，组心 (4.0, 0, −2.9)，y 90 | 扫帚 1.25 m：扇形头宽 0.30 m、三道缝线、颈部缠绳；长柄簸箕 0.90 m：斗 28×23 cm、后挡 10 cm、侧帮 10→3 cm、卷边、蓝漆掉漆。都向墙倾 10°，柄顶贴墙（<1 mm），落地点离墙 19–22 cm | 2894 / 3200 |

第 4 章两件：每件一张唯一 UV 颜色图（程序化反照率 × Cycles AO），每槽一个常数光滑度（书包 Canvas 0.10 / Star 0.12 / Webbing 0.14 / Steel 0.42 metallic 0.55；扫帚 Fibre 0.08 / Cord 0.18 / Wood 0.30 / Paint 0.38），不交粗糙度图、不交 UV2。只加渲染件，无碰撞体。

## QA（`nullspace_asset_qa.py --max-tris`，结果在 `AssetQA_*.json`）

三件全部 PASS、无 ERROR。剩下的 WARN 及原因：
- 果盘：flat colour（第 3 章本意如此）；3 组背靠背面 = 橘子与盘内壁接触处。
- 书包：flat colour（FBX 不带贴图，贴图由配方挂）；重复顶点 = UV 接缝；17 组背靠背 = 扣带贴在翻盖上；lowest_z −0.243 = 背带环垂到凳面以下（原点在凳面）。
- 扫帚簸箕：flat colour（同上）；重复顶点 = UV 接缝。

## 引擎三联图

`~/Dev/NullSpace-art-r1-rework/Screenshots/art_shots/early_r1_rework/*_compare.jpg`（before / after / 本章参照；gitignore，不入库，重拍：`Tools/art_shots.sh Tools/ArtShots/early_r1_rework.json`）。

## 碰撞与测试

- 碰撞指纹：`LevelSceneFingerprint.GenerateAndDumpBatch`，before = `NULLSPACE_ARTPARTS_SKIP='^EarlyDetailsR1/SM_EarlyR1R_'`，after = 不跳过；91 个场景的 `Collision/` 行完全一致。整份 diff 只有 4 个文件（T1_FirstCrease、C4_School、MenuBackdrop_ch3/ch4），内容只是新增的 `ArtPart_SM_EarlyR1R_*` 渲染行（MeshFilter + MeshRenderer），没有 Collider。
- `Tools/verify.sh auto`：绿（b9502b04 上：生成 ok；EditMode 4512/4512；PlayMode 冒烟 + 7 个受影响类 137 项，134 过 / 3 跳过 / 0 失败；art_check ok）。

## 未决 / 请 lead 判断

1. **书包摆位是取舍**：课桌没有挂钩、方凳没有靠背，spec 的「挂桌侧 / 挂椅背」做不了，改为放在中间课桌（W02，不是靠窗 W01）的方凳凳面、背带从凳沿垂下。可否。
2. **果盘远景可读性有限**：5.3 m 远景里只剩约 20 px 的一抹橙色；近景清楚。柜顶（1.6 m = 眼高）实测更差，所以选了窗台。
3. 扫帚在墙角一侧、簸箕在讲台一侧（簸箕蓝色和绿墙裙对比更好）。
