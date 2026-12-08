# 前几章细节件 R2/R3/R5 正式件：第 1 章两件 + 第 4 章两件（2026-12-07）

依据：`Documentation/ArtBible/briefs/Early_Details_R235_Placement.md`（用户 2026-12-07 晚批准的摆位与「正式件要做到」一列）、`Blender_Asset_Pipeline.md` §7。分支 `art/early-details-r235-ch14`（从 `c6944075` 切）。第 3 章三件（眼镜盒、鸭舌帽）不在本轮。

## 1. 交付

| 件 | 关卡 / 房间 / 位置 | 真实尺寸 | 三角形 / 预算 | 槽位 |
|---|---|---|---|---|
| 布手套一副 `SM_EarlyR235_C1_WorkGloves` | `Level_C1M_07_WayBack` Room_C，Bench_C 东端 (−2.44, 0.501, −6.5)，yaw 18 | 一只 25 cm 长、掌宽 10 cm、平放厚 2.2 cm；整组 25 × 28 × 4.6 cm | 894 / 900 | Ivory、Peach |
| 洒水壶 `SM_EarlyR235_C1_WateringCan` | `Level_C1M_02_ShedHall` Room_Y，种植床 (4.53, 0.002, 3.6)，yaw −90 | 壶身 Ø19 × 25 cm（约 7 L），连壶嘴 44 cm，提梁顶 35 cm | 1168 / 1200 | Salmon、Ivory、Navy |
| 算盘 `SM_EarlyR235_C4_Abacus` | `Level_C4_School` Room_302，W10 座位 (1.6, 0.752, −0.34)，yaw 90 | 32 × 14.5 × 2.5 cm，13 档，2+5 珠，珠 Ø22 × 12.8 mm | 1040 / 1100 | AbacusWood、AbacusBeads |
| 搪瓷笔筒 `SM_EarlyR235_C4_PencilCup` | 同一座位 (1.55, 0.752, −0.07)，yaw 0 | 杯 Ø8 × 10 cm（带把手的旧搪瓷杯当笔筒），3 支铅笔 + 1 支毛笔，最高 19 cm | 622 / 700 | Enamel、Pencils |

- 文件：`Assets/_Project/Art/Models/Parts/EarlyDetailsR235/`（FBX、`Materials.json` = 第 4 章配方、`MaterialsC1.json` = 第 1 章平涂配方、`Textures/` 两张 1024² 颜色图）；`ArtParts.json` 顶部 4 行（没有代理行）。全部只渲染、导入不加碰撞（`addColliders: 0`），没有 UV2，FBX 不嵌贴图。
- 源：`build_r235_ch14.py`（Blender 无界面一次生成四件 + 贴图 + `Production/*.blend`），`install_r235_ch14.py`（拷进 Assets、写确定性 guid 的 .meta、重写 ArtParts 行，可重复跑），`preview_r235.py`（只是过程图）。

### 每件的做法
- **手套**：两只同为象牙色（一副）。下面一只左手掌心朝上，掌心有 2.3 mm 厚的缝缀皮补片（桃色，逐圈射线贴在手套面上，同 R4 兔耳做法），指尖微微翘起；上面一只右手手背朝上，按高度场「搭」在下面那只的小指侧（不穿插、不悬空）。手指短而胖、根部并拢、长短不一、略微张开并带弯，不是梳齿。形体：椭球拼合 → 体素重建 → 平滑 → 先删掉贴凳面的底面再减面（预算全花在看得见的面上）。
- **洒水壶**：圆筒壶身 + 卷边壶底 / 肩部凸筋（倒角捕光）、居中加水口（内壁 Navy 暗部）、从壶身下部前方伸出的长锥形壶嘴 + 加强片、莲蓬头（Ivory 卷边、Navy 出水面）、前后跨过加水口的压制提梁（Ivory）和两个 Navy 铆座。
- **算盘**：一圈斜角深色木框（底部开口，同真物）、横梁带三颗骨色定位点（第 4、7、10 档）、竹芯档、五棱双锥算珠（平滑法线 + 硬赤道）。梁上拨着「1997」（第 7–10 档），第 11 档一颗珠停在半路，像算到一半。颜色图：框面中间和外沿磨亮、侧面靠桌面压暗（AO）、内侧整体压暗；珠子有生长纹、赤道磨亮、孔口暗。
- **笔筒**：薄荷绿搪瓷、钴蓝卷口和底边、白色内壁（越往底越暗 = AO 画进颜色图），掉瓷只在杯口卷边一圈（9 处）和两处磕碰 + 一处杯脚（黑铁芯、灰蓝底釉边、淡锈晕），把手边缘一处。铅笔：深绿（带金色环）、黄色、短红笔，削出的木锥和石墨尖画在贴图里；毛笔竹杆 + 扎线 + 吃过墨的笔头。四件靠在杯口不同方位，摆法由间隙搜索得出（两两间距 ≥ 6 mm，`seg_dist` 断言）。
- **第 4 章材质**：只用颜色贴图 + 每槽位一个常数光滑度（AbacusWood 0.30、AbacusBeads 0.50、Enamel 0.62、Pencils 0.30），没有粗糙度图，AO 已画进颜色图。

### 洒水壶颜色：用 Salmon
引擎里比了两种（`Tools/ArtShots/early_details_r235_ch14_can_navy.json`，图 `Screenshots/art_shots/early_details_r235_ch14_can_navy/after/`）：Navy 壶身和种植床的 Navy 边框、深色木条混在一起，背光面几乎发黑；Salmon 受光面和紫灰色床面拉得开，但背光面在 Art_v2 默认阴影量（0.9）下会变成和床差不多的紫灰。最后用 Salmon，并把这件的阴影量设为 0.72（`artDetail` + `colors[].shade`，第 1 章已有部件这样做）。

### 第 1 章阴影量（要 lead 知道）
第一次进引擎时，象牙色手套在凳面上读成深紫（凳子在阴影里，Art_v2 默认阴影量 0.9 把 Ivory 拉到阴影色）。所以第 1 章两件改走 `artDetail` 路径：配方 `MaterialsC1.json` 只有平涂颜色（没有贴图），行里 `shade` 手套 0.62、洒水壶 0.72（Navy 槽位保持默认）。这比房间其他表面亮一档，近看不显得发光；如果 lead 认为不该让部件偏离房间的阴影量，改 `install_r235_ch14.py` 里的 `GLOVE_SHADE / CAN_SHADE` 重跑即可。

## 2. QA（`Tools/Blender/qa/nullspace_asset_qa.py --max-tris <预算>`，结果 `AssetQA_*.json`）

| 件 | 结果 | 说明 |
|---|---|---|
| 手套 | 通过 | 警告「flat colour only」：第 1 章按规定就是平涂。过程中修了：补片与手套面 z-fighting（补片抬到 2.3 mm）、两只手套底面共面（删掉贴凳底面） |
| 洒水壶 | 通过 | 同上的平涂警告 |
| 算盘 | 通过 | 警告 UV 重叠 97%：图集故意复用（同一木纹给四根框、所有珠子共用一块，不烘光）；duplicate verts=4（FBX 拆法线后的重合点，未追） |
| 笔筒 | 通过 | 无警告（修了笔杆端盖的零面积 UV） |

最低点都是 0（贴桌面 / 凳面 / 床面）。算盘珠最低离桌面约 2 mm，笔筒底与杯脚贴桌。

## 3. 引擎图（`Tools/art_shots.sh Tools/ArtShots/early_details_r235_ch14.json --before '^EarlyDetailsR235/'`）

`Screenshots/art_shots/early_details_r235_ch14/<name>_compare.jpg`（before | after | 参照），`after/<name>.png` 原图：
- `C1_Gloves_near / close / far`、`C1_WateringCan_near / close / far`、`C4_AbacusPencil_near / close / far`。
- 机位：near、far 沿用灰盒机位文件；**洒水壶 far 换了**（灰盒那个 (0,1.6,0) 机位在棚屋里，只拍到墙），现在是 (−1.5, 1.6, 2.6) 沿种植床看过去，约 7.9 m。close 是新加的约 1 m 近景：手套、洒水壶的近景眼高降到 1.3 / 0.95 m（蹲看），第 4 章站姿 1.6 m。
- 参照：第 1 章用 `img/v2/v2_L03_4_L_window_vista.jpg`（Art_v2 本章房间）；第 4 章用 `img/ch5_bar/crescent_day_1of3_close.jpg`。参照栏标题按机位文件的 `refLabel` 写（见 §5）。

## 4. 自评（和第 5 章比）

- **笔筒**：最站得住。掉瓷位置对、搪瓷 / 铅笔 / 毛笔一眼认得出。1 m 处杯口小掉瓷只有几个像素，更细的东西看不见。
- **算盘**：1 m 内读得出框、梁、档、珠和拨到一半的读数；放大珠径后不再像散点。木纹在 1 m 外基本看不出（框只有 1.15 cm 宽），整体靠剪影和深浅读。远机位（约 5 m）只是课桌上的一个深色小块 + 绿色小杯，**是近景件**。
- **手套**：读成一对白色布手套 + 桃色掌心补片；但外形是减面后的低多边形，剪影边缘有折线，近看（1 m）手套口两角略尖。远机位里只有几个像素的浅色点——凳子靠墙、凳面在阴影里，**近景件**。这件离第 5 章那档最远。
- **洒水壶**：1 m 和 near 机位读得出是长嘴洒水壶；壶嘴朝墙（按批准的 yaw −90），从主要视线看去莲蓬头在远侧。8 m 远景里是床上一个小鲑鱼色点。

## 5. 改了一个共用工具
`Tools/art_shots.py` 一行：参照栏标题原来写死「REFERENCE (ch5 bar)」，现在机位可以带 `refLabel`，缺省不变。原因：§7 和 R2–R5 审阅意见要求「参照栏要标对（放本章图就写本章）」，第 1 章这里放的是 Art_v2 图，不改就会被标成 ch5 bar。对其他机位文件没有影响。

## 6. 验证
- `python3 Tools/art_check.py --staged`：ok（385 placements）。
- `BASE=main Tools/verify.sh auto`：全绿（exit 0）。EditMode 4515/4515；PlayMode 冒烟 + 选中类 137 项，134 过、3 跳过、0 失败；生成通过；art_check ok。

## 7. 没做完 / 疑问
- 手套剪影的折线和手套口尖角：要再好需要提高预算（~1400）或手工拓扑，不是再调参数能解决的。
- 第 1 章两件的阴影量偏离（见 §1），要 lead 拍板。
- 洒水壶壶嘴朝墙：如果希望从走道看到莲蓬头，把 yaw 改成 90（摆位表批准的是 −90，没改）。
- 远景可读性：手套、算盘 + 笔筒在 5 m 外都只占几个像素，按 §7.2b 属于「近景件」；摆位已获批准，没再挪。
- `Screenshots/` 被 git 忽略，图只在本 worktree。
