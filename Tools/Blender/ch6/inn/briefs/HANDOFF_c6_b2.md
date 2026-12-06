# HANDOFF C6-B2：屋根裏 / 上层 / 客房 8 间正式美术

分支 `art/c6-b2`（从 `83c69807` 切出）。8 间房全部编译烘焙入库：LOFT、EAVES、ATTIC、UPPER、NOOK、GUESTD、GUESTE、HIDE。编译器、C#、关卡 JSON、`gen_c6_snowinn.py` 都没动。

## 交付

| 内容 | 位置 |
|---|---|
| 道具生成脚本（23 件 `B2_*`，复用 C6-02/03/B1 的 13 种旧件） | `Tools/Blender/ch6/inn/build_b2_props.py` |
| 道具源 | `props/B2_*.blend`，QA 用 FBX 在 `props/qa/b2/` |
| 陈设摆放（只加了 8 个房间段，`source: "C6-B2"`） | `Assets/_Project/Data/Styles/SnowInnDressing.json` |
| 编译结果 | `Art/CompiledSnowInn/Level_C6_SnowInn/Room_{8 间}/` |
| 机位（15 个） | `Tools/ArtShots/c6_b2.json` |
| 三联图 | `Screenshots/art_shots/c6_b2/final/*_compare.jpg`（基线 `…/baseline/after`） |
| 碰撞提案（42 个 `Dressing_B2_*`，**未装**） | `briefs/c6_b2_collision.json` |
| 资产 QA | `props/AssetQA_c6_b2.json`：23 件全过，0 ERROR |

房间选项：LOFT / EAVES 用 `ice_gallery`（两色工作地板），ATTIC 用 `bath_entry`，UPPER 用 `bath_entry` + `windowShoji:false`，NOOK 用 `service_gallery` + `windowShoji:false`，三间客房用 `guest_corridor`（榻榻米）。没用 `""`（会加行灯）。

## 每间房

- **LOFT / EAVES / ATTIC / UPPER / NOOK（屋根裏）**：靠墙低坡顶斜板（`B2_RoofSlope_*`，椽子 + 板缝 + 桁），整体更暗。LOFT 和 UPPER 的高台正面用平贴木板（`B2_DeckFace_*`，最多凸出 1.5 cm；短面不加柱，因为加柱后像柜门）。ATTIC 两座层架 Block 的正面画成满架存货（`B2_ShelfFace`，凸出不超过 0.16 m）。中景组：衣桁 + 叠被 + 葛笼 + 伞立。EAVES 是雪具墙 + 长凳 + 蓑衣。雪桶、拉杆、红舱口、平台的路线和门前都避开了（生成器里有 KEEP 断言）。
- **GUESTD / GUESTE（客房）**：与 GUESTC 同一套语言（榻榻米、床之间、挂轴、衣桁、行李、坐垫、茶具），没有灯具。GUESTD 自带的 `B2_TokoCorner` 是床之间（低台 + 床柱 + 落挂 + 抽象墨山挂轴 + 松枝花瓶）。GUESTE 的冰道、箱子和三扇门占掉大半个房间，所以陈设偏少。
- **HIDE（藏身处）**：矮桌 + 账本 + 砚台、被褥、坐垫、葛笼，加 4 件挂墙件。冰道、托盘和箱子的路线都留空了。

每房三角面（陈设 / 编译总数）：LOFT 15254 / 23614，EAVES 9470 / 13360，ATTIC 16624 / 24374，UPPER 10934 / 16670，NOOK 9726 / 13802，GUESTD 10936 / 13898，GUESTE 5164 / 8072，HIDE 6734 / 8766。单件最多 2568 面。

## 检查

- 资产 QA：0 ERROR。剩下的都是 WARN：
  - 所有件都是 flat colour，低于第 5 章门槛。整章编译房间都这样，靠烘焙出明暗。
  - 坡顶板 `lowest z` 为负，因为原点在板顶面，这是设计如此。
  - 坡顶 / 层架有背靠背面。
- `finish()` 会删掉看不见的面：贴墙件 y=0 的背面，以及落地件 z=0 的底面。这些面在之前的 QA 里会报 z-fighting。
- 碰撞指纹、FRESH、verify 见下面的「验证结果」。

## 给 lead 的事项

1. **碰撞提案要装**：把 `c6_b2_collision.json` 的 42 个盒加进 `gen_c6_snowinn.py` 的 `DRESSING_BLOCKS`，然后重生成关卡 JSON。`Dressing_*` 盒不进房间 hash（`ihash.py` / `SnowInnLevelStyle` 都排除），装完不用重编；只需重跑碰撞指纹和机器人测试。
2. 客房（尤其 GUESTE）受机制限制偏空。如果要再丰富，只能往墙上加东西。
3. ATTIC、UPPER 的雪桶和平台还是灰盒（没有 ArtPart），不在本单范围内。

## 验证结果

- 碰撞指纹（`LevelSceneFingerprint.GenerateAndDumpBatch`，前 = 83c69807 资产）：91 个场景的 `Collision/` 行全部相同。`Level_C6_SnowInn` 只有这 8 间的 Geometry 变了，其他场景逐字相同。
- FRESH：生成日志里 23 间编译房间（原 15 间 + 本单 8 间）全部挂上，0 条 STALE。`exterior False` 与基线相同（本关外景走 ArtParts）。
- `art_check.py --staged`：ok。
- `SHARDS=1 Tools/verify.sh auto`（判成 play）：
  - EditMode 4486/4486。
  - PlayMode 889 项：785 过，0 失败，104 跳过（慢档）。
  - 求解器 598 项：596 过，2 跳过。
  - 退出码 0。
