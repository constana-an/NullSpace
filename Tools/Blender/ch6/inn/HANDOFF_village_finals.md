# 雪乡细节 · 两件正式件（玄关包袱、无门之间纸鹤）

分支 `art/c6-village-finals`（从 main `a7b377de` 切）。接手外部美术代理 dot 停下的两件灰盒：R1「玄关包袱」、R4「无门之间纸鹤」。
两件的灰盒构图审阅结论都是「通过（附意见）」，见 `Documentation/ArtBible/briefs/Early_Details_R2to5_Review_prompt.md` §7 和 lead 的 dot 审阅；本轮按 lead 给的任务做正式件。

## 做了什么

| 件 | 房间 / 时段 | 源 | 摆位（房间局部） | 三角面 | 颜色键 |
|---|---|---|---|---|---|
| 玄关包袱 + 折好的手巾 | `Room_HALL`（大堂，第一幕黄昏；夜里用不到 HALL） | `props/Genkan_FuroshikiBundle.blend` | 鞋凳 `Genkan_SugiShoeBench` 凳面南段，(−4.636, 0.484, 2.38)，yaw −96 | 874（brief 上限 1,300） | `indigo` `indigo_l` `scroll` |
| 纸鹤一组 | `Room_NOMON`（无门之间，支线 A2S7，第二幕夜） | `props/Nomon_PaperCranes.blend` | 长凳 `QuietBench` 北端，(2.58, 0.382, −0.10)，yaw 90；陶瓶在同凳 z −0.90，中间空 0.4 m 以上 | 120（上限 420） | `scroll` `clerestory` |

- 两件都写进 `Assets/_Project/Data/Styles/SnowInnDressing.json`（HALL、NOMON 两段各加一条），房间重编：
  `Tools/Blender/ch6/inn/compile_level.sh Level_C6_SnowInn Room_NOMON Room_HALL` → `Art/CompiledSnowInn/Level_C6_SnowInn/Room_{HALL,NOMON}/`（Room.fbx、Light.exr、manifest.json）。和房间一起烘光，**不走 ArtParts**；dot 灰盒的 ArtParts 代理行和 `C6VillageProxy*/` 代理 FBX 都没有带进来。
- 模型脚本 `Tools/Blender/ch6/inn/build_village_finals_props.py`（Blender 后台，从工作树根目录跑；QA 用 FBX 写到 `Logs/c6-village-finals/` 或参数给的目录，不入库）。改件 = 改脚本重跑 + 重编这两间。
- 没有新碰撞（陈设只进编译网格；关卡 JSON、玩法代码没动）。

### 包袱（审阅意见：结像提手、整体像蓝茶壶）
- 包体压扁成软垫形：34 × 27 cm，包体高 13 cm，连结 17 cm（灰盒 28 cm）。侧面三圈轻微错位的环，平直着色出布的软褶。
- 结压平：扁疙瘩（深靛）上横一道拧过的布（浅靛），整体只高出包面约 4 cm。
- 两只布耳平躺在包面上，斜向两边，各有一条中折（两块平面在脊线相交）。
- 四个布角：系结的两角从结向两头铺开（浅靛），折进去的两角从长边折上来、尖端压在结下（深靛）。远看读成「四角往中间收的布包」。
- 旁边一条折成三层的手巾（`scroll` 暖白，两端各一道靛条），一头压在包袱下面。它是 R1 brief 里「随手放下的窄布」，同时给深色包袱一块浅色对比，鞋凳上不只是一团深蓝。
- 不用 `paper` 等发光键；没有文字和花纹。

### 纸鹤（审阅意见：灰盒通过，正式件做出清楚的折线）
- 一只站着的鹤：菱形身体（8 个平面）、细长的颈和尾、颈端折下的头、两翼各带一条谷折。斜 20° 对着房间（四分之三侧），从西门和凳前都能同时看到颈、尾和两翼。暖白 `scroll`：第一次实机用灰靛，夜里在深色凳面上几乎看不见，改成最亮的纸色；颈和尾是竖着的窄片，夜里仍偏暗，靠剪影读。
- 一只停在「鹤基本形」的半成品：两层菱形，上层略小、中线是脊，一片翼瓣折到一半竖起来。灰靛 `clerestory`。
- 一张展开过的备纸（约 19 cm 见方）：对角线和中线的山折 / 谷折，一角微微翘起。`scroll`。
- 实际尺寸，不放大；不发光。

## 验收

- 资产 QA（`Tools/Blender/qa/nullspace_asset_qa.py --max-tris`，包袱 1300、纸鹤 420）：两件 .blend 和 FBX 都 PASS，无错误。报告 `props/AssetQA_village_finals.json`。剩下的警告：
  - 「flat colour only」：第 6 章编译房间的陈设就是顶点色平直着色 + 房间烘光，和既有 `props/*` 一致。
  - 「hidden back-to-back faces」（包袱 11 对、纸鹤 2 对）：叠着的布层 / 纸层底面贴着下层顶面（间隙 ≥ 1 mm，不是共面），属于「一层压一层」的正常接触，三角面预算内不删。
- 碰撞指纹：`LevelSceneFingerprint.GenerateAndDumpBatch` 前后各导一份，`Level_C6_SnowInn` 的 `Collision/` 行完全一致（见下方 lead 报告里的 diff 结果）。
- 三联图（before = main 的同机位基线 / after / 参照 = 本章已完成房间的同时段实机帧）：`Screenshots/art_shots/c6_village_finals/`
  - HALL（黄昏）：`HALL_Furoshiki_{near,close,far}_compare.jpg`，参照 `REF_HALL_dusk_desk`（大堂账台一侧）。
  - NOMON（夜）：`NOMON_PaperCranes_{near,close,far}_compare.jpg`，参照 `REF_GUESTC_night`（第一间编译客房 GUESTC 夜）。
  - 机位文件：`Tools/ArtShots/c6_village_finals.json`（带 `act`）；基线 + 参照：`c6_village_finals_baseline.json`。
- `python3 Tools/art_check.py --staged`：ok（390 处摆位）。
- `BASE=main Tools/verify.sh auto`：EditMode 4526/4526 通过；PlayMode 3 片 472 项，1 项失败 =
  `ChaptersV2PlayTests.MainMenu_GroupsTeachingWingsAndFinale_…` 180 s 超时（主菜单章节选择，与本改动无关）。
  单独重跑：`FILTER='LevelC6SnowInnPlayTests|LevelC6SnowInnSidePlayTests|SnowInnArtParts|SnowInnActLook|ChaptersV2PlayTests' Tools/verify.sh play-only`
  17 项全过（1 项原本就 Ignore），含第 6 章主解 `MainSolution_DuskNightDawn_WalkDown` 和四条支线（A2S7 就是 NOMON 所在的无门之间）、ChaptersV2 那一项（3 s 通过）。

## 注意

- `build_c6_04_props.py` 的 `update()` 会整段重写 NOMON 的 `props`（它的 ROOMS 表里没有纸鹤）。以后谁重跑那个脚本更新 NOMON，要先把 `QuietBenchPaperCranes` 一条加回去，或者只跑别的房间。
- 第一次实机时包袱边缘有几处黑点：布层的扇形三角弦线切进了下面的圆顶，半埋在包体里的面烘出来几乎是黑的。现在每条边分三段、加半径一半处的内圈，布层完全浮在包体上，黑点消失。以后改这类「贴在曲面上的薄片」要注意同一个问题。
- 纸鹤在夜里很小（真实尺寸），5 m 远景只读出「凳上一小簇浅色纸」；鹤的形状靠 1–1.5 m 的近景。这和灰盒审阅的预期一致，没有为远景放大。
