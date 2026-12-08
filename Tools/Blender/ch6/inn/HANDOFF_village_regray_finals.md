# 雪乡细节 · 四件正式件（客房蜜柑茶盘、侧院晒筛、后院柴墩、蛋室擂钵）

分支 `art/c6-village-regraybox`（worktree `~/Dev/NullSpace-art-c6-regray`，已合入 main `26977a7d`）。
灰盒摆位表 `Documentation/ArtBible/briefs/C6_Village_Regraybox_Placement.md`；**用户 2026-12-07 批准四件灰盒做正式件**，
附带意见：不加矮桌；擂钵放锅盖；竹筛挪到缘侧东段；柴墩斧柄压低、手套搭着（批准记录和正式摆位已写进摆位表）。

## 做了什么

模型脚本 `Tools/Blender/ch6/inn/build_village_regray_props.py`（Blender 后台，从工作树根目录跑；一次产出全部件、
`SnowInnVillageDetails/Materials.json`，QA 用 FBX 写到 `Logs/c6-village-regray-finals/`，不入库）。改件 = 改脚本重跑 +
重编 GUESTC / STOREK（.blend 每次重存字节都会变，两间房都会过期，要一起重编）。

| 件 | 房间 / 时段 | 入关方式 | 摆位（房间局部） | 三角面 |
|---|---|---|---|---|
| 蜜柑茶盘：托盘、染付碟、急须、两只汤吞 | GUESTC（第二幕夜） | 编译件 `props/Guest_MikanTeaTray.blend` → `SnowInnDressing.json` Room_GUESTC `CabinetMikanTeaTray`，随房间烘光 | (−3.46, 0.67, 2.40)，yaw −90，西北矮柜柜面 | 1,044 |
| 蜜柑茶盘：四颗蜜柑 + 剥开的皮和果肉 | 同上 | ArtParts `SnowInnVillageDetails/SM_C6V_GuestcMikans`（与上面同原点、同 yaw） | 同上 | 772 |
| 晒筛 | SIDE（第一幕黄昏） | ArtParts `SnowInnVillageDetails/SM_C6V_SideDryingSieve` | (2.60, 0.102, 5.42)，yaw 0，缘侧东段 | 4,088 |
| 柴墩 + 斧头 + 手套 | BYARD（第三幕清晨） | ArtParts `SnowInnVillageDetails/SM_C6V_ByardStumpAxe` | (2.60, 0.102, 5.30)，yaw 0 | 3,484 |
| 擂钵 + 擂棒 | STOREK（第三幕清晨） | 编译件 `props/Storek_SuribachiOnLid.blend` → Room_STOREK `CauldronLidSuribachi` | (2.08, 0.84, 1.91)，yaw 90，铁锅木盖西板 | 1,120 |

### 为什么这样分路线
- **GUESTC、STOREK 是编译室内**（`compile_inn_room.py` 读 `props`，陈设和房间一起烘光），所以托盘和擂钵进 `SnowInnDressing.json`。
- **SIDE、BYARD 是雪院**（房间有 `footprints` → 编译器走 yard 模式，不调用 `dressing()`，`props` 根本不会被编进去）；
  C6-E3 的院子陈设也因此全走 ArtParts。这两件照做，材质配方在同包 `Materials.json`（木 / 竹 / 树皮用 E3 同款 `T_PG_Cedar` 平铺纹理，世界米制 UV）。
- **蜜柑是混合**：第 6 章编译色板 `ipal.py` 里没有不发光的橙色（`ember` / `amber` / `shoji_out` 都发光，禁止用于陈设），
  而 `ipal.py` 在每间编译房间的输入指纹里，给它加键会让全章 29 间房过期。所以托盘、碟、茶具编译烘光，果子走 ArtParts（橙 `#E8781E`、叶 `#3E6B2C`）。
  实机夜景里两者看起来是一组（见三联图），没有烘焙件 / 实时件的明暗断层。

### 相对灰盒的改动（审阅意见 + QA）
- **蜜柑**：不加矮桌，仍在柜面。果蒂不再是浮在表面的小圆片，而是果子自己顶部下陷的一块绿色面；顶上一颗的叶子根部埋进蒂窝。
  剥开的皮是一张五瓣的闭合薄片（上面白瓤、背面和切边橙色，瓣尖微翘），果肉带瓣棱。急须的盖缝、钮和壶身是同一个旋转体，壶嘴和侧把插进壶身。汤吞里的茶面是杯子内壁的封口面（橄榄绿 `bamboo`）。
- **晒筛**：挪到缘侧东段（占 x 2.04–2.94；西边灯笼架到 x 0.48，东边 E3 雪灌木从 x 3.10 起）。竹筛是一个 6 mm 厚的闭合旋转体，编圈和辐条是筛面自己的分色面（低对比两种竹色），不再是浮着的环和条。
  竹筛朝院子（南）斜 9°：南沿搭在桶沿上，北侧垫一块木楔（之前斜放没有支点）。萝卜片和柿饼按筛面曲率倾斜、各埋 1 mm。空筛立在桶西侧，靠在桶和竹筛沿上，筛面朝西南（从西门进来能看到）。
- **柴墩**：**斧柄压到最低**：斧刃咬进墩东沿 2.5 cm，斧柄顺势斜落到缘侧地板上（柄尾离地 0），不再是向上翘的「拉杆 / 旗杆」。斧头放大到 16 cm（灰盒的小方块近看不像斧头）。
  **手套搭着**：一副棉线手套叠着搭在南沿，掌心和靛蓝袖口平铺在墩面，手指顺着树皮垂下 5–7 cm（四指只在最后几厘米分开，没有缝隙排成梳子）；手套贴着墩的实际面（24 边形墩面按平面量），下层压进墩面 1.5 mm，上层压进下层 1.5 mm。
  年轮是墩顶面自己的分色环，不是浮在上面的圈。两块劈柴斜靠在西侧（朝柴架），顶端碰到树皮。
- **擂钵**：放大的梳纹改成内壁本身的 40 道刻槽（每隔一个顶点往壁里推 2.5 mm，槽侧面用深一档的 `work_oak`），口沿和外壁是深色釉 `ink`。擂棒加粗到约 4.7 cm，搭在北侧钵沿上（第一版太细，近看像勺）。

## 距离（水平，件的外缘到压板托盘外缘 / 拾取物区外缘）
- SIDE 晒筛 → Plate_SIDE 托盘：**1.73 m**（要求 ≥ 1.5 m）。足迹灯笼 (−5, −4) 约 11 m。
- BYARD 柴墩（含斧柄尾）→ Plate_BYARD_2 托盘：1.80 m；离柴架 E3 底板约 0.20 m。
- STOREK 擂钵 → Plate_STOREK_1 托盘：1.79 m；清晨拾取物 c6.side.steam：3.19 m；冰槽 IceF_STOREK_1 水平 1.19 m（件在 0.84 m 高的锅盖上，不在地面）。
- GUESTC 茶盘：房间没有压板 / 拾取物；西门 GUESTC_02 门洞边约 1.15 m（件在 0.67 m 高的柜面上）。

## 验收
- 资产 QA（`Tools/Blender/qa/nullspace_asset_qa.py`）：逐件 `--max-tris` 跑过（托盘 1800、组合 2600、蜜柑 900、擂钵 1500、晒筛 4500、柴墩 3500），
  另外汇总一次写 `props/AssetQA_village_regray_finals.json`：6 个 FBX + 2 个 .blend **全部 PASS，0 错误**（灰盒的浮空 / 共面 / 面朝向不一致全部消失）。
  蜜柑托盘另做了「编译件 + 果子」组合 FBX 一起查（果子单独看是放在托盘上的，组合后才有支撑）。剩余警告：
  - flat colour only：第 6 章编译陈设和院子 ArtParts 都是这样（编译件靠房间烘光，院子件靠平铺纹理配方）。
  - UV overlap：ArtParts 件用世界米制盒投影 UV 平铺木纹，不烘焙，重叠是有意的；编译件的 UV 由房间编译器重新打图集。
  - hidden back-to-back faces（晒筛 52 对、柴墩 11 对）：萝卜片 / 柿饼压在筛面上、手套压在墩面和彼此身上的接触面（压入 1–1.5 mm），属于「放在上面」的正常接触。
  - 蜜柑 lowest point z=0.0105：果子放在托盘底上（托盘是编译件），原点和托盘共用。
- 碰撞：没有新碰撞体、没改关卡 JSON。`LevelSceneFingerprint` 前后各导一份（`Logs/fp_before`、`Logs/fp_after`，91 个场景）：
  `Level_C6_SnowInn` 的 `Collision/` 行（978 行）完全一致；全文只多了三行（三件 ArtParts 的 Geometry 渲染器），其他 90 个场景逐字节相同。
- `python3 Tools/art_check.py --staged`：ok（394 处摆位）。
- `BASE=main Tools/verify.sh auto`：EditMode 4526/4526；PlayMode 3 片 463 项全过（60 项 Ignore/跳过），rc 0。
  audit 报一条与本改动无关的旧问题：`LevelC2B2PlayTests.AlternativeViaE_ReconnectAfterSecondTurn_Completes` 33 s 未标 `[Exhaustive]`。
- `FILTER='LevelC6SnowInnPlayTests|LevelC6SnowInnSidePlayTests|SnowInnArtParts|SnowInnActLook' Tools/verify.sh play-only`：12 项，11 过 1 原本 Ignore，rc 0（含第 6 章主解和支线）。
- 三联图（before = 合入 main 后、加件前的同机位基线；参照 = 本房间同时段的实机广角）：`Screenshots/art_shots/c6_village_regray_finals/`
  - 机位文件 `Tools/ArtShots/c6_village_regray_finals.json`（带 `act`：GUESTC 夜、SIDE 黄昏、BYARD 清晨、STOREK 清晨；`refLabel` 写本章房间）。
  - `GUESTC_MikanTray_{near,close,far}`、`SIDE_DryingSieve_{near,close,far,context}`、`BYARD_StumpAxe_{near,close,far}`、`STOREK_Suribachi_{near,close,far}`，以及 `REF_*` 四张参照。

## 注意（会重写这些房间的脚本）
- `build_b1_props.py` 的 `update()` 以前整段重写 STOREK 的 `props`（会丢掉擂钵）。**已改**：只重写本表 `props/B1_*` 等同源条目，其他脚本加的条目保留（与 main 上 `build_c6_04_props.py` 的处理一致）。
- GUESTC：`build_c6_02_props.py` 只替换 `Guest_NorthWainscot*`，`build_c6_03_props.py` 只替换 `Pass2_*`，都会保留 `CabinetMikanTeaTray`，不用改。
- ArtParts 三行没有脚本会重写（E3 的 `stage_c6_e3_yards.py` 不改 `ArtParts.json`）。
- 灰盒代理（`C6RegrayProxy/*.fbx` 和 ArtParts 四行代理）已删除，没有提交；`Tools/Blender/C6VillageRegraybox/` 里的灰盒源仍保留作记录。

## 可读性（实机）
- 蜜柑：近景、1 m 特写一眼是蜜柑 + 茶具；6.8 m（南门）远景是柜面上一点橙色。
- 晒筛：黄昏里缘侧最亮的东西，从西门（约 8 m）看得到「缘侧上的竹筛」，和压板分得开（context 图压板在前景）。
- 柴墩：近景读成墩 + 斧 + 手套；远景（压板 2 旁约 5 m）是墩上一块白，斧柄斜落不再像拉杆。
- 擂钵：近景读得出梳纹和擂棒；5.6 m 远景是锅盖上一只小碗。仍是近景件。
