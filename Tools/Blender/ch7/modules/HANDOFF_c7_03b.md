# C7-03b 返工交接

before 使用上一轮交付件，after 使用本轮交付件。号牌托盘的 before 使用剧院源场景中的原托盘。

## 1. 壁龛缪斯

用卡诺瓦的《Terpsichore Lyran》扫描替换原石雕。减面时保留发束、手指和肩腰处的垂褶，补刻眼睑和唇线，按壁龛深度收窄底座。石雕琴框有粗细变化，补了七根直径约 1.76 mm 的黄铜弦。LOD0 / LOD1 为 **7,892 / 2,332** 个三角面，上限 8,000。FBX 名、ROOT、轴向和槽名沿用。

前厅 `02` 区四个位置沿用 [placements.json](placements.json)，替换 `NicheHeroSculpture`、`NicheSculptedHeads`、`NicheNeck`、`NicheSculptedDrapery`、`NicheSleeves` 和 `NicheHands`。保留 `NicheFigurePlinth` 和壁龛外框。

- 原机位 [改前](review/c7m_statue_before_03b.jpg) · [改后](review/c7m_statue_after_03b.jpg)
- 眼高 1.60 m、距对焦点 0.80 m 的斜光近景 [改前](review/c7m_statue_raking_before_03b.jpg) · [改后](review/c7m_statue_raking_after_03b.jpg)
- 头部特写 [改前](review/c7m_statue_head_before_03b.jpg) · [改后](review/c7m_statue_head_after_03b.jpg)

## 2. 池座椅

椅面和椅背软包使用原场景 `Red` / `Crimson` 色值及 `T_Opera_Velvet` 的纤维纹理，接缝压暗，起绒反光用 Sheen 表现。背壳、扶手和翻座底板为胡桃木，支撑件为铸铁。椅背软包下沿向后收，给翻起的木底板让出空间。单座 **878 / 224** 面，双座 **1,188 / 300** 面，和前版相同。铜牌、FBX 名、ROOT、材质槽和翻座节点名称及轴心沿用。红绒贴图见 [Materials.json](Materials.json) 的「单件材质覆盖」。

- 池座原机位 [改前](review/c7m_stalls_before_03b.jpg) · [改后](review/c7m_stalls_after_03b.jpg)
- 近排特写 [改前](review/c7m_stalls_close_before_03b.jpg) · [改后](review/c7m_stalls_close_after_03b.jpg)
- 第 50 帧翻起 [改前](review/c7m_stalls_folded_before_03b.jpg) · [改后](review/c7m_stalls_folded_after_03b.jpg)

## 3. 衣帽间挂衣

大衣、披风和礼服各做 A / B 两款，衣长、领口或驳头和下摆褶各有区别。大衣和礼服有独立垂袖，披风从衣架肩部垂下，衣摆和领口折回到内侧。主面用新增的 `Fabric` 槽，原槽用于里衬、衣架和五金。每款保留原名 FBX，网格与 A 相同，两套 LOD 沿用原 ROOT 轴心。

| 款式 | A 的 LOD0 / LOD1 | B 的 LOD0 / LOD1 |
|---|---:|---:|
| 大衣 | 1,258 / 480 | 1,258 / 480 |
| 披风 | 1,008 / 410 | 1,008 / 490 |
| 礼服 | 1,468 / 514 | 1,468 / 514 |

LOD0 上限均为 1,500 面。逐文件面数见 [MeshQA.json](MeshQA.json)。

[placements.json](placements.json) 的 10 个挂点各有 `模块`、`变体`、`sRGB` 和本地 `绕Y弧度`。按 `模块` 选 FBX，将 `sRGB` 乘到 `Fabric` 基础色贴图。歪斜在 ±3° 内，相邻件没有相同的变体和颜色组合，酒红一件。每个隔间的两个挂点沿横杆各外移 4.4 cm，原坐标存为 `原挂点`。衣帽间 `08` 区替换 `CloakroomCoats` 和 `CoatHangers`，保留横杆。

- 衣帽间原机位 [改前](review/c7m_cloak_before_03b.jpg) · [改后](review/c7m_cloak_after_03b.jpg)
- 六件并排 [改前](review/c7m_coat_variants_before_03b.jpg) · [改后](review/c7m_coat_variants_after_03b.jpg)

## 4. 威尼斯面具

重做带杏仁眼洞的半脸壳，鼻托集中在眼间，鼻梁下方敞开，两侧贴颧骨。上沿有金边和卷草浅浮雕，象牙底漆有细金线和旧痕，右侧垂两条缎带。**1,348 / 1,500** 面，FBX 名、ROOT、槽名和 CarryLooks 沿用。

- 手持 [改前](../props2/review/c7p_hand_mask_held_before_03b.jpg) · [改后](../props2/review/c7p_hand_mask_held_after_03b.jpg)
- 查看 [改前](../props2/review/c7p_hand_mask_inspect_before_03b.jpg) · [改后](../props2/review/c7p_hand_mask_inspect_after_03b.jpg)

## 5. 服务铃和号牌托盘

服务铃用 36 段旋压黄铜罩，圆周平滑，木底座保留锐边和倒角。**584 / 600** 面，FBX 名、ROOT、槽名和 `Button_Move` 轴心沿用，第 50 帧下压 4 mm。

托盘新件为 `SM_C7_CloakroomCheckTray.fbx`，**700 / 800** 面。圆角框沿截面平滑，盘内保留木纹。在 `08` 区衣帽间柜台 `(-13.06, 7.35, 1.076)` m 摆放，替换 `CloakroomCheckTray` 和 `CloakroomCheckTrayRim`。`CloakroomClaimChecks`、`CloakroomClaimStrings`、`CloakroomClaimMarks` 留在原位。

- 柜台 [改前](../props2/review/c7p2_bell_before_03b.jpg) · [改后](../props2/review/c7p2_bell_after_03b.jpg)
- 铃罩近景 [改前](../props2/review/c7p2_bell_close_before_03b.jpg) · [改后](../props2/review/c7p2_bell_close_after_03b.jpg)
- 第 50 帧 [改前](../props2/review/c7p2_bell_frame50_before_03b.jpg) · [改后](../props2/review/c7p2_bell_frame50_after_03b.jpg)
- 托盘近景 [改前](../props2/review/c7p2_tray_before_03b.jpg) · [改后](../props2/review/c7p2_tray_after_03b.jpg)

## 6. 寄存号牌

牌身改成有卷边的冲压黄铜件，孔眼有凸起的铜圈，牌面略氧化，边缘磨亮并带细划痕。编号区留空，保留 `text_area_m = [0.039, 0.024]` m 和 `ANCHOR_RuntimeCopy_V004`。**552 / 600** 面，`SM_C7_Item_Tag_Patina.fbx`、ROOT、槽名和 CarryLooks 沿用。

- 查看 [改前](../props2/review/c7p_hand_tag_inspect_before_03b.jpg) · [改后](../props2/review/c7p_hand_tag_inspect_after_03b.jpg)

## 7. 舞台色片

金属框拆成前后两片，加四枚铆钉和开孔提耳。色片有浅起伏，压边带细褶，四角用贴图做出受热变色。**336 / 400** 面，`SM_C7_Item_Gel_Patina.fbx`、ROOT、`Gel` 槽名和 CarryLooks 沿用。`Gel` 换色时保留基础贴图里的热变色。

- 查看 [改前](../props2/review/c7p_hand_gel_inspect_before_03b.jpg) · [改后](../props2/review/c7p_hand_gel_inspect_after_03b.jpg)

## 名称和轴心

既有 FBX 名、ROOT、翻座与铃钮的节点名和轴心沿用。挂衣新增 `_A`、`_B` 文件，并在原槽之外新增 `Fabric`。托盘是新增文件。池座红绒和部分道具在源 `.blend` 中有独立材质，导出时沿用原槽名，贴图按各包 `Materials.json` 的「单件材质覆盖」接入。

面具的静态壳体和缎带并入 `Colombina_ContouredCheek`，号牌的卷边和孔圈并入 `Tag_BrassBody`，色片的前后压框、铆钉和提耳并入 `Gel_FrameRail`。

## 自检

- Blender 5.2.3 导出和回读 29 个 FBX。模块 24 个，道具 5 个。资产 QA 错误为 0，全部在面数上限内。[模块 QA](AssetQA.json) · [道具 QA](../props2/AssetQA.json) · [模块面数](MeshQA.json) · [道具面数](../props2/Budget.json)
- 回读尺寸最大误差小于 0.001 mm。逐网格检查 40 个网格的 UV2，重叠、越界和退化面均为 0，AO 顶点色均存在。[模块回读](FBX_RoundTrip.json) · [道具回读](../props2/FBX_RoundTrip.json) · [模块 UV2 / AO](UV2_AO_QA.json) · [道具 UV2 / AO](../props2/UV2_AO_QA.json)
- 既有交互节点名称、父子关系、本地矩阵、号牌文字锚点和材质槽与上一轮 FBX 核对通过。清单之外的 52 个 FBX 逐文件 SHA-256 核对一致。共享工作区中的 `SM_C7_MainCurtain.fbx` 在道具包第一次复核后发生哈希变化，保留现场版本和此前的质检记录。[模块接口](Interfaces_03b.json) · [道具接口](../props2/Interfaces_03b.json)
- QA 的 UV 重叠警告来自 UV1 的图集、正反面和织纹复用，UV2 已单独检查。缪斯和托盘留有毫米级底部偏移以落在现有台面，挂衣的 ROOT 在挂钩，面具缎带会垂到手持轴心以下。池座 LOD1 的 40 mm 底部偏移沿用前版。
- 背对背面警告涉及缪斯 LOD1、面具、黄铜罩与底座、色片与压框，均为内侧相接的面。保留这些接面以封住零件或夹住薄膜。完成 16 组同机位审图、随机色和线框检查。第 50 帧按六个翻座网格正面采样，未发现软包遮住木底板。铃钮也有第 50 帧对照。
- Unity 接入由 lead 在原流程完成。此轮验证在 Blender 内完成。

## 外部素材

本轮下载了《Terpsichore Lyran》扫描。安东尼奥·卡诺瓦原作，克利夫兰艺术博物馆发布，馆藏号 1968.212，许可 CC0 1.0。Blender 内减面、适配壁龛比例、重设石材并添加琴弦，用于第 7 章前厅。GLB 的 SHA-256 为 `50600124a76a9f05c987a838569b250e27c9de6de8e5e6eee170716e147856ac`。本地保留 [下载原件](../../third_party/terpsichore_lyran/Terpsichore_Lyran.glb) 与 [许可原文](../../third_party/terpsichore_lyran/CC0-1.0.txt)。[馆藏页](https://www.clevelandart.org/art/1968.212) · [博物馆扫描发布页](https://sketchfab.com/3d-models/1968212-terpsichore-lyran-6827af1276ab407ebbfa1e7d0a4b9a19) · [第三方素材登记](../../../../Documentation/ThirdPartyLicenses/README.md)
