# Blender 资产流程与验收（2026-12-04）

适用于所有进 `Assets/_Project/Art/Models/Parts/` 并由 `Data/Styles/ArtParts.json` 摆进关卡的 Blender 资产，以及编译房壳。
材质、光照、几何质检的细则沿用 `Ch5_A4_Blender_Lookdev_Rules.md`，本文只规定**流程和验收门槛**。

**起因**：2026-12-03 晚一批第 6 章和预告片资产，尺寸、面数、FBX 回读、碰撞都过了，进关卡后却是空房间里摆几件纯色小道具，远低于第 5 章的水平；ArtParts 还被连同 23 个没入库的 FBX 一起提交进 main，别的检出全部生成失败。
教训：**从玩家镜头倒推资产**；画面验收和几何验收分开，**两样都要过**；交付不直接进正式文件。

## 1. 质量线

- 唯一基准是**第 5 章 Boullée** 的引擎内截图。入库的参照集在 `Documentation/ArtBible/img/ch5_bar/`（`Screenshots/` 不入库，worktree 里没有），机位文件的 `ref` 指向这里。第 1–4 章不作参照。
- 第 6 章的风格是低多边形 + 平直着色（`Chapter6_SnowInn_Direction.md`）：第 5 章是**完成度**基准（烘焙光影、结构层次、细节密度、成组布置），不是让每章都做写实贴图。
- 判断标准：从同一机位截图，和第 5 章参照图并排放，**不显得掉档**。
- 达标资产应当具备：

| 层 | 要求 |
|---|---|
| 大形 | 剪影在 5 m 外一眼可辨；尺度和人（眼高 1.6 m）、门洞（2.2 m）对得上 |
| 中形 | 倒角捕光（实时光下纯直角就是灰盒感）；构件分层，有深度和投影 |
| 小细节 | 接缝、钉、收边、磨损、积雪，放在物理上合理的位置 |
| 材质 | UV + 反照率贴图或 trim sheet；粗糙度有起伏（A4 §1）。**只有命名纯色 = 不达标** |
| 光 | 烘进贴图或顶点色的 AO / 光照（A4 §2）；接触处有接触阴影，不能有悬空件 |
| 成组 | 道具按功能成组：靠墙、靠门、靠工作区，讲得出“谁在这里做什么”。**不许在空房中间散放** |

## 2. 角色

| 谁 | 做什么 |
|---|---|
| lead（Claude 主会话） | 写 brief（§3）、批准构图（§4 第 1 步）、看三联图做画面验收、合入 main |
| 美术代理（Codex 等） | 在**自己的 worktree** 里按 §4 做完并自检，交分支和 HANDOFF；不碰 main 工作区 |
| 用户 | 看三联图拍板；有取舍时决定 |

## 3. brief（没有 brief 不开工）

模板：`Art_Brief_Template.md`。必填：目标关卡 / 房间；**3 个以上玩家视角机位**（写成 `Tools/ArtShots/<任务>.json`）；每个机位的第 5 章参照图；替换清单（`hide` / `blank` 哪些生成零件）；约束；面数和材质预算；验收标准。

## 4. 流程

### 第 1 步：引擎内灰盒构图（要 lead 批准）
- 在 Blender 里用方块代理出构图件（`SM_<前缀>_Proxy_*`），用 ArtParts 摆进**目标房间**（只在自己的 worktree 里改）。
- 跑 `Tools/art_shots.sh Tools/ArtShots/<任务>.json --before '<本任务模型的正则>'`，交出 before | after | 参照三联图。
- 要回答清楚：每件放在哪、和墙门是什么关系、房间是否还显得空、有没有挡住门 / 窗 / 机关 / 视线发现。
- **停下等批准**。构图不过，不进下一步。

### 第 2 步：Blender 制作
- 按 §1 的六层做；材质、烘焙、色彩空间遵守 A4 §1–2。
- 源文件和生成脚本放 `Tools/Blender/<章>/<包>/`，可重新生成：`Blender -b --factory-startup --python-exit-code 1 -P build_*.py`。
- 网格里**不放文字**：标牌只做空白牌底，文字区尺寸写成自定义属性，文字在运行时走 `UiText`（中英双语）。
- 不要 UCX / 碰撞网格；碰撞只在关卡 JSON / 生成器里。

### 外部素材（2026-12-04 用户定：可以直接下载）
- 可以直接下载模型、贴图、HDRI 等当起点，不必先问。许可要允许商用和修改（CC0 优先；CC-BY 要署名）；不用从其他游戏 / 影视扒出来的、或没有明示许可的。
- 下载当时就在 `Documentation/ThirdPartyLicenses/README.md` 登记一行（来源 URL、作者、许可、SHA-256、修改、使用范围）。
- 原件放 `Tools/Blender/third_party/<名称>/`（LFS 入库，旁边放许可原文）；**不直接进 Assets**。在 Blender 里减面、改材质到本章色板、和房间一起烘光，导出后和自制件走同一套第 4、5 步验收。下载的成品原样摆进关卡不算完成。

### 第 3 步：接入（只在自己的 worktree 里）
- FBX 放 `Art/Models/Parts/<包>/`，配 `Materials.json`；按现有轴向约定（本项目导入时会烘进轴向转换：局部 Y 旋转一般是 0，不是 180，见 `8eb31618` 的说明）。
- ArtParts 条目：`hide` / `blank` 掉被替换的生成零件；运行时按名字查找的零件（门框、膜、灯箱等）不能改名或删掉。
- 不改关卡 JSON、玩法代码、碰撞、门膜和门框颜色（红框只给可重连门，不加会被误读成交互的发光件）。

### 第 4 步：自检（四项都要贴进 HANDOFF）
1. **Blender 质检**：
   ```bash
   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
     -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx <本包全部 FBX> --blend <源 .blend> \
     --max-tris <预算> [--expect-lightmap-uv] --out Tools/Blender/<章>/<包>/AssetQA.json
   ```
   内含插件 `qa_check`（z-fighting、悬空、法线、缩放、UV、材质）加项目规则（文字、碰撞网格、纯色材质、第二套 UV）。`ERROR` 必须清零；`warn` 要么修，要么在 HANDOFF 里逐条写理由。
2. **入库一致**：`python3 Tools/art_check.py`（ArtParts 引用的每个 FBX / .meta / 配方 / 贴图都在磁盘上、且已 `git add`）。
3. **碰撞没动**：`LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut <dir>` 改前改后各一次，只 diff `Collision/` 行，应为空。
4. **画面**：`Tools/art_shots.sh` 三联图，每个 brief 机位一张。自己先和参照图比：掉档就继续改，不交。

### 第 5 步：交付
- 在 worktree 的分支上提交：FBX + .meta + 源文件 + 脚本 + Materials.json + ArtParts 改动 + AssetQA.json，**一个提交**，逐个 `git add` 明确路径。
- `HANDOFF.md`（中文，一页）：做了什么、三联图路径、四项自检结果、接受了哪些警告及理由、已知问题。
- 不推送、不合 main。lead 验收后合入。

## 5. 验收门槛（lead 合入前逐条看）

| 门 | 判据 | 谁判 |
|---|---|---|
| 自动 | `nullspace_asset_qa` 无 ERROR；`art_check.py` 通过；碰撞指纹无差异；面数在预算内 | 脚本 |
| 规则 | 网格里无文字；配色用 `NullSpacePalette` / 本章方向文档；红框只给可重连门；没挡门窗机关和视线发现；烘焙不过期（`[ArtBake] STALE` = 0） | lead |
| 画面 | 三联图：和第 5 章参照并排不掉档；道具成组、不散放；房间不再显得空 | lead → 用户 |

任何一门不过就退回，附三联图和具体意见。

## 6. 工具

| 工具 | 用途 |
|---|---|
| `Tools/Blender/qa/nullspace_asset_qa.py` | Blender 侧质检（包装插件 `blender-asset-qa` 的 `qa_check` + 项目规则） |
| `Tools/art_check.py [--staged]` | ArtParts 引用的文件在磁盘上且在 git 里；`verify.sh` 每次都跑；提交前用 `--staged` |
| `Tools/art_shots.sh <shots.json> [--before regex] [--ref img]` | 固定机位 before / after / 参照三联图（Unity 批处理，要先关 Editor，会拿 verify 锁） |
| `Tools/ArtShots/*.json` | 各任务的机位文件；`example_L02_axis_seat.json` 是格式示例 |
| `art_shots.sh --before-dir <dir>` | 不走 ArtParts 的改动（如第 6 章编译房间）：先 `--out <x>/baseline` 拍基线，之后用基线做 before 栏 |
| `Documentation/ArtBible/briefs/` | 已写好的任务提示词，可以直接交给代理（例：`C6_Bath_GuestC_prompt.md`） |
| `ArtCapture -captureShots` / `NULLSPACE_ARTPARTS_SKIP` | 上面脚本用的底层开关 |
| 插件 `review_shots.py` / `turntable.py` | 单件线框、随机色、转台看样（A4 §2–3） |
