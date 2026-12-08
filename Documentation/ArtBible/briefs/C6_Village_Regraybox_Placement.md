# 第 6 章雪宿：四件小陈设重做灰盒（摆位表）

2026-12-07，接手 dot（已停）的雪宿 R1 / R2 / R4 里被判「要修」的四件。**只是灰盒**，没有正式件。
依据：lead 意见 `Early_Details_R2to5_Review_prompt.md` §7（蜜柑、竹筛、柴墩手套），lead 本轮 brief（擂钵），
`Blender_Asset_Pipeline.md` §7.2b。

- 分支 `art/c6-village-regraybox`（worktree `~/Dev/NullSpace-art-c6-regray`）。
- 代理源：`Tools/Blender/C6VillageRegraybox/build_proxy.py`（Blender 无界面重建全部四件，`Proxies/*.blend` 是产物）；
  机位 `Tools/ArtShots/c6_village_regraybox.json`；QA 结果 `Tools/Blender/C6VillageRegraybox/QA/*.json`。
- **不提交**：`Assets/_Project/Art/Models/Parts/C6RegrayProxy/*.fbx` 和 `ArtParts.json` 里四行代理（note 以「[灰盒代理，不提交]」开头），只在 worktree 里用来截图。
- 正式件按 lead 意见走 `Data/Styles/SnowInnDressing.json` + 房间编译，不走 ArtParts。GUESTC 是已编译房间。
- 截图：`Screenshots/art_shots/c6_regray_v3/`（未入库，before | after | 参照）。参照栏是第 6 章本房间的旧截图（dot 的 refs），工具标签仍印「REFERENCE (ch5 bar)」，这是 `art_shots.py` 的标签问题，图本身是本章。
- 幕：按房间所在区的幕截图（GUESTC = A2S7 夜，SIDE = A1S 黄昏，BYARD = A3S6 清晨，STOREK = A3S1 清晨）。dot 截 STOREK 用的是黄昏，不对。
- 距离都是水平距离，从件的外缘量到压板托盘外缘（托盘 inner 1.6 + rim 0.1，即半边 0.9 m）或拾取物区外缘。

## 批准记录

- **用户 2026-12-07 批准四件灰盒做正式件，附带意见：不加矮桌；擂钵放锅盖；竹筛挪到缘侧东段；柴墩斧柄压低、手套搭着。**
- 正式件见文末「正式件（2026-12-07）」和 `Tools/Blender/ch6/inn/HANDOFF_village_regray_finals.md`。下面的摆位表是灰盒当时的记录，SIDE 晒筛和 BYARD 斧柄 / 手套以正式件一节为准。

## 摆位表

| 件 | 房间 / 位置（房间局部） | 谁在这里做过什么 | 离最近压板 / 拾取物 | 相对 dot 灰盒改了什么 |
|---|---|---|---|---|
| 客房蜜柑茶盘 `MikanTeaTray` | GUESTC 西北矮柜柜面（`Dressing_NorthwestCabinet` 顶面 y 0.671），中心 (−3.46, 0.671, 2.40)，yaw −90；蜜柑一端朝南（朝房间和坐垫） | 客人坐在柜前的坐垫上喝茶，剥了一个蜜柑没吃完：深色托盘上，染付浅碟里四个蜜柑（三个垫底一个叠上，顶上那个带叶），急须、两只汤吞（茶还在），旁边一张摊开的皮和剥好的果肉 | 本房间**没有**压板、拾取物、箱子。最近的玩法件是西墙固定门 GUESTC_02 的门洞边，约 1.3 m（件在 0.67 m 高的柜面上）；红框门 GUESTC_01 约 7.3 m | 颜色从低饱和赭色改成深橙 `#E8781E`，每个加绿色蒂，顶上一个加叶；从「盘里两个团子」改成**茶盘成组**（碟 + 茶具 + 剥开的一个），尺寸按实物（蜜柑约 7.4 cm）。位置还是 dot 选的柜面（房间里没有被炉或矮桌，柜面是唯一合适的高台面） |
| 侧院晒筛 `DryingSieve` | SIDE 缘侧（`Veranda_SIDE` 顶面 y 0.102）**西端**，中心 (−5.7, 0.102, 5.42)，yaw 0；在灯笼架 `Dressing_E3_SideLanternGalleryStand`（x −4.62…0.30）以西，靠北墙 | 有人把萝卜切片、柿饼摊在竹筛上，架在倒扣的木桶上，筛子朝院子斜 9° 晒；另一只空筛靠墙立着等着用 | 压板 Plate_SIDE：约 **9.9 m**（中心距 11.0 m）；足迹灯笼 (−5,−4)：约 9.4 m；西门：约 4.5 m | 从「矮桌 + 白块」改成**宽而浅的编织圆筛**（Ø 0.66 m，筛面有辐条和同心编圈，深浅两种竹色），内容是**圆萝卜片 + 扁柿饼**（带深色蒂），筛子斜放不读成桌面，后面再立一只空筛露出编面；位置从压板旁（中心距约 4.2 m、同一画面）挪到缘侧另一头 |
| 柴墩、斧头和手套 `StumpAxeGloves` | BYARD 缘侧（`Veranda_BYARD` 顶面 y 0.102）柴架东端外，中心 (2.6, 0.102, 5.3)，yaw 180；斧柄朝东、贴着北墙方向 | 劈完柴，斧子砍进墩面放着，一只手套搭在斧柄上，另一只挂在墩沿垂下来，两块刚劈好的柴靠在墩边（朝柴架那侧） | 压板 Plate_BYARD_2：墩边约 **2.15 m**，斧柄末端约 2.3 m（中心距 3.7 m）；Plate_BYARD_1 约 7.5 m | 墩身加高到 0.44 m、外侧是深色树皮、略带根部外扩，顶面露年轮；**不再是圆盘轮廓**：斧头咬在墩面，斧柄低角度（约 28°，不竖起来，避免读成拉杆）伸出 0.7 m，手套是米白棉线手套 + 靛蓝袖口，一只折在柄上、一只翻过墩沿垂下，旁边斜靠两块劈柴。位置和 dot 基本一样（往东 0.25 m 离开柴架底板） |
| 擂钵 `SuribachiOnLid` | STOREK 铁锅 `Dressing_B1_STOREK_IronCauldron_01` 的木盖西板南端（盖板顶 y 0.841），中心 (2.08, 0.841, 1.91)，yaw 90；擂棒沿盖板朝北，不伸出锅外 | 做饭的人在锅边擂芝麻 / 味噌，把擂钵连擂棒先搁在锅盖上 | 压板 Plate_STOREK_1：约 **1.84 m**（中心距 3.2 m）；拾取物 c6.side.steam（清晨）：约 3.2 m；送箱冰槽 IceF_STOREK_1：水平约 1.2 m，但件在 0.84 m 高的锅盖上，不在地面 | **去掉地上的深色方板**，**离开地面**：放到铁锅木盖上（货架 `TubRack` 中层空档只有约 0.2 m，放不下）；擂钵放大到约 24 cm（八寸），外侧深色釉、内侧赭色素烧带 20 道放射梳纹，擂棒短而粗、斜靠钵沿，近看不再像勺子 |

## 截图（`~/Dev/NullSpace-art-c6-regray/Screenshots/art_shots/c6_regray_v3/`）

| 件 | 近景 | 特写 | 远景 |
|---|---|---|---|
| 蜜柑茶盘 | `GUESTC_MikanTray_near_compare.jpg` | `GUESTC_MikanTray_detail_compare.jpg` | `GUESTC_MikanTray_far_compare.jpg`（从南门进屋） |
| 晒筛 | `SIDE_DryingSieve_near_compare.jpg` | `SIDE_DryingSieve_detail_compare.jpg` | `SIDE_DryingSieve_far_compare.jpg`、`SIDE_DryingSieve_context_compare.jpg`（压板在画面里，说明两者分开） |
| 柴墩 | `BYARD_StumpAxe_near_compare.jpg` | `BYARD_StumpAxe_detail_compare.jpg` | `BYARD_StumpAxe_far_compare.jpg`（压板 2 旁）、`BYARD_StumpAxe_farwest_compare.jpg` |
| 擂钵 | `STOREK_Suribachi_near_compare.jpg` | `STOREK_Suribachi_detail_compare.jpg` | `STOREK_Suribachi_far_compare.jpg`（从西门进屋） |

## 可读性（灰盒实时光，自评）

- **蜜柑**：近景、特写一眼是蜜柑 + 茶具；6.8 m（南门）远景是柜面上一点橙色，能看出「有东西」，看不出是什么。仍然**主要是近景件**。
- **晒筛**：近景读得出竹编圆筛、萝卜片和柿饼；远景（约 6 m）是缘侧尽头一团浅竹色。黄昏时缘侧很暗，筛子是那一角最亮的东西，实时光比烘焙后的房间亮，烘焙后再判断。
- **柴墩**：近景读成劈柴墩 + 斧头 + 手套；远景（6 m）能看到墩身和白色手套，不是圆盘，没有按钮感。
- **擂钵**：近景（1.5 m）读得出擂钵和梳纹；5.6 m 远景基本看不见。**只能当近景件**（玩家要把箱子从东门推到压板上，会在锅旁边走动）。

## 技术备注

- 四件代理都没有碰撞体，没有 hide / blank，没改关卡 JSON；碰撞指纹没变。
- 坐标换算（踩过的坑）：这套导出参数下，Blender +X → Unity 房间 +X，Blender +Y → Unity +Z（yaw 0）。
- QA（`nullspace_asset_qa.py --max-tris`）：柴墩通过；蜜柑、晒筛、擂钵报「浮空小零件 / 面朝向不一致 / 共面」（梳纹条、编圈、果蒂这些贴在表面上的小件），灰盒可以接受，正式件要做成连续的面。面数 588–3756，都在预算内。全是纯色材质，低于第 5 章标准（灰盒本来就是这样）。
- 正式件要点：GUESTC 是已编译房间，蜜柑茶盘要进 `SnowInnDressing.json` 和房间一起烘光；SIDE / BYARD / STOREK 也走 SnowInnDressing + 编译链，统一处理。

## 疑问（请 lead / 用户定）

1. 蜜柑：房间里没有被炉或矮桌，只能放柜面。要不要正式件时在坐垫前加一张矮桌（需要加碰撞，改动属于关卡布置），让茶盘放在房间中间、远景也能看见？
2. 擂钵放在锅盖上，故事上是「顺手搁下」。如果觉得锅盖不该放东西，备选是 `TubRack` 中层（只有约 0.2 m 空档，要换小一号）或南墙 `ShelfCrocks` 长凳（离清晨拾取物约 1 m，不推荐）。
3. 晒筛放在缘侧西端，玩家从西门进来时在身后左侧，主路线上不一定会回头看到。如果要放在必经视线里，备选是缘侧东段 x ≈ 3（离压板外缘约 2 m）。

## 正式件（2026-12-07）

| 件 | 入关方式 | 摆位（房间局部） | 离最近压板 / 拾取物（水平，外缘到外缘） |
|---|---|---|---|
| 蜜柑茶盘 | 托盘、染付碟、急须、两只汤吞 = 编译件 `props/Guest_MikanTeaTray.blend`（`SnowInnDressing.json` Room_GUESTC `CabinetMikanTeaTray`，随房间烘光）；四颗蜜柑 + 剥开的皮和果肉 = ArtParts `SnowInnVillageDetails/SM_C6V_GuestcMikans`（橙色不在第 6 章编译色板里） | 两者同一原点 (−3.46, 0.67, 2.40)，yaw −90；西北矮柜柜面，不加矮桌 | 房间无压板 / 拾取物；西门 GUESTC_02 门洞边约 1.15 m（件在 0.67 m 高的柜面上） |
| 晒筛 | ArtParts `SnowInnVillageDetails/SM_C6V_SideDryingSieve`（SIDE 是雪院，编译器不读院子的 props） | (2.60, 0.102, 5.42)，yaw 0；缘侧东段，占 x 2.04–2.94（灯笼架东端 x 0.48，东侧雪灌木从 x 3.10 起） | Plate_SIDE 托盘外缘 **1.73 m**（≥ 1.5 m） |
| 柴墩、斧头、手套 | ArtParts `SnowInnVillageDetails/SM_C6V_ByardStumpAxe`（BYARD 同为雪院） | (2.60, 0.102, 5.30)，yaw 0；斧刃咬在墩东沿，斧柄落到缘侧地板（柄尾 x ≈ 3.32）；手套一副叠着搭在南沿 | Plate_BYARD_2 托盘外缘 1.80 m |
| 擂钵 | 编译件 `props/Storek_SuribachiOnLid.blend`（Room_STOREK `CauldronLidSuribachi`） | (2.08, 0.84, 1.91)，yaw 90；擂棒朝北搭在钵沿 | Plate_STOREK_1 托盘外缘 1.79 m；清晨拾取物 c6.side.steam 3.19 m；冰槽 IceF_STOREK_1 水平 1.19 m（件在 0.84 m 高的锅盖上） |

