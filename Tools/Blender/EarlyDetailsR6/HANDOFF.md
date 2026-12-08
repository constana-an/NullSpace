# 前几章细节件 R6：C4 批改讲桌正式件 + C3 打包角灰盒 v2（2026-12-07）

接手 dot（已停）的 R6。dot 的 brief、代理、灰盒图在 `~/Dev/NullSpace-art-early-r6`（未提交，只读参考：`Documentation/ArtBible/briefs/Early_Details_R6_brief.md`、`Tools/Blender/EarlyDetailsR6Graybox/`）。分支 `art/early-details-r6`，从 main `a7b377de` 切。C1 换盆角按审阅「先放着」，本轮不动。

依据：lead 2026-12-07 的派活说明（C4 用户同意做正式件；C3 只重做灰盒）、审阅 `dot_review_latest.md` R6 节、`Blender_Asset_Pipeline.md` §7 / 7.2b、`Early_Details_R2to5_Review_prompt.md` §3 §4 §7。**C4 的批准记录要由 lead 写进审阅文件**（§7.5），本文件不代为声明。

## 1. C4 批改讲桌（正式件，已提交）

| 项 | 内容 |
|---|---|
| 件 | `Assets/_Project/Art/Models/Parts/EarlyDetailsR6/SM_EarlyR6_C4_MarkingDesk.fbx` + `Textures/T_EarlyR6_MarkingDesk_Color.png`（1024²）+ `Materials.json` |
| 位置 | `Level_C4_School` / `Room_304`，讲桌 `SchoolLectern_304_E01` 南半边，原点 (−3.2, 1.055, −0.25)，yaw 0（模型按房间坐标做好，整组占 x −3.49…−2.93、z −0.58…+0.08，高 3.8 cm） |
| 故事 | 老师批改到一半：右手边一摞没改的（5 本），面前摊开一本正在改（右页红勾、一个红叉、页头圈分），红蓝铅笔横在右页上。中间课桌北凳上的书包（R1 返修）就是交本子上来的那个学生的，书包 note 里本来就这么写——两件在不同家具上，一个故事 |
| 真实尺寸 | 九十年代骑马钉练习本 26 × 18.5 cm，3.5–4.5 mm 厚；红蓝铅笔 17.5 cm、六棱 7.4 mm、两头削尖 |
| 三角形 / 预算 | 312 / 1150（没必要堆面，书和纸本来就是平的） |
| 槽位 | `M_EarlyR6_Paper` 光滑度 0.12、`M_EarlyR6_Pencil` 0.42；只用颜色贴图，没有粗糙度图、没有 UV2，FBX 不嵌图，`addColliders: 0`，不 hide / blank 任何原物件 |

**针对审阅「读成一整块灰砖」的改法**
- 五本是五个独立的书块，各自错开 1–2 cm、转角 −9°…+5°，厚度不等；封皮五种旧色（牛皮、灰蓝、浅绿、灰粉、米白），最上一本灰蓝。侧面贴图是纸页边（细横纹、中间压暗）+ 上下各一条封皮色线，所以每本的边都能分出来。
- 最上一本封皮的外角翻起 38°（4.2 cm 的折角，翻起处露出米白内页），这是剪影上的「不是硬盒」信号。
- 摊开的那本是单独的第六本：两半页从书脊起拱再放平（不是平板），纸边可见；横线、蓝黑字迹（不可辨认的连笔，不写任何线索）、红勾和圈分画在颜色图里，书脊处 AO 压暗。
- 颜色图里画了：纸纤维、封面印刷边框和标题色块、白色姓名栏 + 铅笔写的名字、边角磨白、拇指脏印、书脊折痕暗部；铅笔的红蓝漆、木锥、笔芯、掉漆。

**和讲桌上原有东西的关系**：粉笔盒在 z≈+0.25…+0.32、板擦在 x −3.175…−3.065 / z +0.04…+0.09；这组最近离板擦 3 cm，不压、不挡（`teacher` 机位里三样东西都看得到）。没有悬空：最低点 0 贴桌面，每本贴着下一本。

**QA**（`AssetQA_C4_MarkingDesk.json`，`--max-tris 1150`）：通过。一条警告「11 对背靠背面」，已逐对查过：10 对是铅笔朝下那个棱面和下面纸页的接触（铅笔真的躺在纸上），1 对是翻起封角 0.6 mm 薄片的上下两面。都不是隐藏的多余面，保留。修过：24 个零面积 UV（薄边面）。

**引擎图**（`Tools/art_shots.sh Tools/ArtShots/early_details_r6_c4.json --before '^EarlyDetailsR6/'`，`Screenshots/art_shots/early_details_r6_c4/`，before | after | 参照 ch5 bar crescent day close）：
- `C4_MarkingDesk_near_compare.jpg`：学生侧约 1.5 m（dot 的 near 机位）。桌面左端一摞彩色本子 + 中间一本摊开的，和粉笔盒、板擦成一个工作面。
- `C4_MarkingDesk_close_compare.jpg`：约 0.9 m。看得出五本错开、不同封皮色、灰蓝封面上的姓名栏，摊开那本上的字迹和铅笔。
- `C4_MarkingDesk_teacher_compare.jpg`：讲台后老师的位置（约 0.6 m 俯视），摊开那本正对老师，红勾、圈分、红蓝铅笔都清楚。
- `C4_MarkingDesk_far_compare.jpg`：教室东侧约 5.2 m（dot 的 far 机位）。讲桌面在眼高下方 0.55 m、视线几乎贴着桌面，本子只剩一条很薄的浅色边——**按 §7.2b 这是近景件**，远景不算通过。摆位沿用 dot 的灰盒位置（用户已看过），没为远景挪。
- far 这张 before 左下有一道窗光，after 没有：和 dot 那次一模一样的现象，两次分别生成场景，光照状态不同（不是这件引起的，物件只在讲桌上）。没追根因，见 §4。

## 2. C3 打包角

**批准记录**：用户 2026-12-07 批准打包角灰盒 v2 做正式件，附带意见：接受近景件；下面的纸包改奶白。

### 2a. 正式件（2026-12-07，分支 `art/early-details-r6-c3`）

| 项 | 内容 |
|---|---|
| 件 | `Assets/_Project/Art/Models/Parts/EarlyDetailsR6/SM_EarlyR6_C3_PackingCorner.fbx`，源 `build_c3_packing_corner.py` → `Production/SM_EarlyR6_C3_PackingCorner.blend`（+ `BuildReport_C3_PackingCorner.json`） |
| 位置 | 同灰盒 v2：`Level_C3_T2_SelfFold` / `Room_X`，原点 (2.43, 0, −1.66)，yaw 0；整组 0.57 × 0.44 × 0.36 m，柜北面 / 东墙都留 1–3 cm |
| 构成 | 藏蓝叠被（三层软折边，各层错开 1 cm、转角 −2° / 0.5° / 2.5°，平滑法线，顶面微鼓）；下包奶白 #FBF5E4、青绿绳 #3E9E9A 十字捆、两头三角折角压在绳下（十字结在小包下面，不建）；上包米黄 #F3E6C4、藏蓝绳 + 扁蝴蝶结（两个扁环 + 两根短尾，全贴纸面）。两包靠纸色深浅、绳色（青绿 / 藏蓝）、大小、有无蝴蝶结区分 |
| 三角形 / 槽位 | 936 / 1300；4 槽 `M_EarlyR6_Navy / Ivory / Cream / Teal`（ArtParts `colors`），无贴图、无 UV2、`addColliders: 0` |
| 法线 | 被子全平滑；纸包 3 mm 倒角，> 35° 的边硬（折得挺的纸边） |
| 防穿插 | 绳 3 mm 凸出，十字第二根再高 1.5 mm，折角 1.5 mm：所有同向平行面间距 ≥ 1.5 mm |

QA（`AssetQA_C3_PackingCorner.json`，`--max-tris 1300`）：通过。警告「19 对背靠背面」都是真实接触（折角内面贴纸包端面、蝴蝶结贴纸面、上包底面压在下包的绳上），不是多余面，保留；「只有平涂色」是第 3 章风格本身。

引擎图（`Tools/art_shots.sh Tools/ArtShots/early_details_r6_c3.json --before '^EarlyDetailsR6/SM_EarlyR6_C3'`，`Screenshots/art_shots/early_details_r6_c3/`，before | after | 参照第 3 章 scene G；图在本 worktree，git 忽略）：
- `C3_PackingCorner_near_compare.jpg`（约 1.3 m）：柜脚藏蓝叠被 + 两个捆好的纸包，读得出是「打好的包」。
- `C3_PackingCorner_close_compare.jpg`（新加，水平约 0.9 m、眼高 1.6 m 俯视）：被子的层次、下包奶白 + 青绿十字绳、上包米黄 + 藏蓝绳和蝴蝶结、端头折角都分得开；两包靠色温（下冷白、上暖黄）+ 绳色区分。
- `C3_PackingCorner_far_compare.jpg`（约 5.3 m）、`C3_PackingCorner_door_compare.jpg`（北折门进来约 4.9 m）：柜脚一小块低矮的分层堆，没有竖线；按用户意见作近景件，不放大。

### 2b. 灰盒 v2（历史，已退役）

审阅：v1 远看像拉杆（柜脚一根斜立短杆）、近看像保温瓶（青绿垫上两根竖圆筒）。

**v2 怎么改**：所有东西都**平放、叠放**，宽大于高，没有任何竖杆、把手、圆钮：
- 地上一床叠好的棉被（藏蓝 #27406F，56 × 42 × 15 cm，三层折边朝屋里，圆鼓的边）；
- 被子上一个牛皮纸包（第 3 章箱子色 #D99A4E，38 × 27 × 12 cm，奶白绳十字捆），转 10°；
- 最上面一个小的奶白纸包（#F3E6C4，26 × 19 × 8 cm，藏蓝绳 + 扁结），反向转 12°。
- 整组 0.56 × 0.42 × 0.36 m，紧贴柜子北面、靠东墙（`Level_C3_T2_SelfFold` / `Room_X`，原点 (2.43, 0, −1.66)，和 dot 的位置几乎一样，柜北面 z = −1.975、东墙内面 x = 3.0 都留了 1–3 cm）。故事：有人把被褥和东西打好包，堆在柜边等搬走。不占 EXIT 垫、北折门、南窗。

图（`Tools/art_shots.sh Tools/ArtShots/early_details_r6_c3_graybox.json --before '^EarlyR6Proxy/'`，`Screenshots/art_shots/early_details_r6_c3_graybox/`，参照 = 第 3 章 scene G）：
- `C3_PackingCorner_near_compare.jpg`：约 1.3 m（dot 的 near 机位），读得出深蓝被子、上面两个捆好的纸包。
- `C3_PackingCorner_far_compare.jpg`：约 5.3 m（dot 的 far 机位），柜脚一块低矮的分层小堆，没有竖线。
- `C3_PackingCorner_door_compare.jpg`：新加，从北折门进来的路线视角，约 4.9 m。

代理：`Tools/Blender/EarlyDetailsR6/build_c3_packing_proxy.py`（已提交，只是脚本）→ `Production/SM_EarlyR6Proxy_C3_PackingCorner.{fbx,blend}`（不提交）；当时装进引擎用 `install_r6.py --proxy`（正式件做好后该选项已删，`install_r6.py` 会清掉任何 `EarlyR6Proxy/` 行）（加一行 `EarlyR6Proxy/` 到 ArtParts，**这一行和 `Assets/.../EarlyR6Proxy/` 都不提交**）。工作树里现在留着代理 FBX（未跟踪），ArtParts 里没有代理行。代理 1380 三角形，只是灰盒（倒角段数多），正式件预算仍按 brief 的 1300。

给用户看时要问的：① 这个构图（被子 + 两个纸包）读得对不对；② 远景（5 m）它只是柜脚一小块，接受当「近景件」还是要再放大 / 加高（比如再加一个包、或者被子换成卷起来的铺盖卷——但铺盖卷是圆柱，有回到「筒」的风险）；③ 牛皮纸色和地面赭色接近，正式件靠描边分开，或者下面那个包也改奶白。

## 3. 文件

C3 正式件（`art/early-details-r6-c3`）提交：`build_c3_packing_corner.py`、`Production/SM_EarlyR6_C3_PackingCorner.blend`、`Production/BuildReport_C3_PackingCorner.json`、`AssetQA_C3_PackingCorner.json`、`install_r6.py`（加 C3 行、删 `--proxy`）、`Tools/ArtShots/early_details_r6_c3.json`、`Assets/.../EarlyDetailsR6/SM_EarlyR6_C3_PackingCorner.fbx(.meta)`、`ArtParts.json` 一行。不提交：`Production/*.fbx`。

C4 那轮：

- 提交：`build_r6_marking.py`（Blender 无界面一次生成模型 + 颜色图 + `.blend`）、`install_r6.py`（拷进 Assets、确定性 guid 的 .meta、重写 ArtParts 行，可重复跑）、`preview_r6.py`（过程图，不是验收图）、`build_c3_packing_proxy.py`、`Production/SM_EarlyR6_C4_MarkingDesk.blend`、`Production/Textures/T_EarlyR6_MarkingDesk_Color.png`、`Production/BuildReport.json`、`AssetQA_C4_MarkingDesk.json`、两个机位文件 `Tools/ArtShots/early_details_r6_c4.json` / `early_details_r6_c3_graybox.json`、`Assets/_Project/Art/Models/Parts/EarlyDetailsR6/**`、`ArtParts.json` 一行。
- 不提交：Production 里的 FBX、C3 代理 FBX / .blend / ArtParts 行、`Screenshots/`（git 忽略，图只在本 worktree）。

## 4. 疑问 / 没做完

- C4 远景（5 m）只是一条薄边：讲桌面比眼睛低 0.55 m，平视几乎看不到桌面上的东西。按规则算近景件；如果 lead 要远景可读，只能换到更低处或竖起来的东西，那就不是「批改」了。
- far 机位 before / after 光照不一致（窗光条纹有无）：dot 那次也一样，是 `art_shots.sh` 两个 pass 的场景光照状态问题，不影响物件本身；如要对比图干净，可以用 `--before-dir` 先拍一组基线。
- 一共 312 三角形，远低于 1150 预算：没有为了用预算加东西（审阅要的是错开的本子，不是更多物件）。
- C4 正式件的批准记录：请 lead 写进审阅文件（谁、何时、批了什么）。
