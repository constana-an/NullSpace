# 给美术代理（Codex）的 Blender 资产提示词（2026-12-04）

用法：lead 先按 `Art_Brief_Template.md` 写好 brief（含 `Tools/ArtShots/<任务>.json` 机位文件），把下面「提示词」里的 `<…>` 填好，把 brief 全文贴到最后。

## 启动（lead 执行）

```bash
cd ~/Dev/NullSpace
git worktree add -b art/<任务> ../NullSpace-art-<任务> main
cd ../NullSpace-art-<任务>
# Blender 在 Codex 沙盒里会因 Metal 被拦而崩溃（exit 139），必须在沙盒外跑；所以只在这个一次性 worktree 里用 bypass
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(cat ~/Dev/NullSpace/Documentation/ArtBible/briefs/<任务>_prompt.md)" </dev/null > codex-<任务>.log 2>&1
```

第一次在新 worktree 里用 Unity：先让它跑 `Tools/verify.sh generate`（导入 Library 并生成场景），不要第一次就跑 `art_shots.sh`。

## 提示词

```text
你在 NULL SPACE（Unity 6.3 URP 第一人称空间解谜游戏）里做 Blender 美术资产。用中文写所有文档和 HANDOFF。

【工作位置】只在当前目录（git worktree ../NullSpace-art-<任务>，分支 art/<任务>）里工作。
不要读写 ~/Dev/NullSpace 主工作区里的任何文件，不要切换分支，不要合并到 main，不要推送。

【开工前必读】
1. CLAUDE.md：「关卡数据与房间坐标约定」「外观层契约」、ArtParts / 手工部件那几段、「已知坑」
2. Documentation/ArtBible/Blender_Asset_Pipeline.md（本流程，逐条遵守）
3. Documentation/ArtBible/Ch5_A4_Blender_Lookdev_Rules.md（材质、烘焙、质检细则）
4. 本章方向文档：Documentation/ArtBible/<ChapterN_..._Direction>.md
5. 下面的 brief，以及 brief 里每个机位的第 5 章参照图（用图片查看工具实际打开看）

【质量线】
唯一基准是第 5 章 Boullée 的引擎内截图。交付标准是：同一机位的截图和第 5 章参照图并排放，不显得掉档。
几何 QA 全过但画面掉档 = 不合格。只有命名纯色材质、道具散放在空房间中间 = 不合格。
达标必须同时具备：清楚的剪影；倒角捕光和构件分层；合理的小细节；UV + 反照率贴图或 trim sheet，粗糙度有起伏；
烘进贴图或顶点色的 AO / 光照，接触处有接触阴影；道具按功能成组、靠墙靠门，讲得出谁在这里做什么。

【流程，按顺序，每步都有交付物】
第 1 步 引擎内灰盒构图
  - 用方块代理（SM_<前缀>_Proxy_*）在 brief 的房间里摆出构图，用 ArtParts 放进关卡（只改本 worktree 的 ArtParts.json）。
  - 运行：Tools/art_shots.sh Tools/ArtShots/<任务>.json --before '<本任务模型正则>'
  - 打开每张 *_compare.jpg 自己看，写一段说明：每件放在哪、为什么、有没有挡门窗机关和视线。
  - 写 HANDOFF_step1.md 后【停止】，等 lead 批准再继续。本次运行到此为止。
第 2 步 Blender 制作（批准后的下一次运行）
  - 按质量线六层做；源 .blend 和可重跑的 build_*.py 放 Tools/Blender/<章>/<包>/。
  - 网格里不放任何文字：标牌只做空白牌底，文字区尺寸写成自定义属性，文字由运行时 UiText 绘制。
  - 可以直接下载外部模型 / 贴图当起点，不用先问：许可要允许商用和修改（CC0 优先；CC-BY 要署名），不用从其他游戏 / 影视扒出来的或没有明示许可的；下载当时就在 Documentation/ThirdPartyLicenses/README.md 登记一行（来源 URL、作者、许可、SHA-256、修改、使用范围）；原件放 Tools/Blender/third_party/<名称>/（旁边放许可原文），在 Blender 里改成本章风格、和房间一起烘光后再导出，不能原样摆进关卡。
  - 不做碰撞网格；碰撞只在关卡 JSON。
第 3 步 接入
  - FBX + Materials.json 放 Assets/_Project/Art/Models/Parts/<包>/；用 ArtParts 替换灰盒代理，hide / blank 被替换的生成零件。
  - 本项目 FBX 导入会烘进轴向转换，局部 Y 旋转一般是 0，不是 180；先放一件对齐了再批量放。
  - 运行时按名字查找的对象（门膜、门框、灯箱、机关等）不能改名、删除或挡住。
第 4 步 自检（四项结果都写进 HANDOFF）
  1) Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- \
       --fbx <本包全部 FBX> --blend <源 .blend> --max-tris <预算> --out Tools/Blender/<章>/<包>/AssetQA.json
     ERROR 必须清零；每条 warn 要么修，要么在 HANDOFF 里写接受的理由。
  2) python3 Tools/art_check.py   必须 ok（引用的文件都已 git add）
  3) 碰撞指纹：unity run … -executeMethod NullSpace.EditorTools.LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut <dir>
     改前改后各一次，只 diff Collision/ 行，必须为空
  4) Tools/art_shots.sh Tools/ArtShots/<任务>.json --before '<本任务模型正则>' --ref <第 5 章参照图>
     打开三联图和参照图逐张比较；掉档就回第 2 步继续改，不要交。
第 5 步 交付
  - 在本分支提交一次：FBX、.meta、源文件、脚本、Materials.json、ArtParts 改动、AssetQA.json。
    逐个 git add 明确路径（不要 git add -A / git add .），用 git status --short -uall 确认没有漏掉新文件。
  - HANDOFF.md 一页：做了什么；三联图路径；四项自检结果；接受的警告及理由；已知问题。

【硬性禁止】
- 改关卡 JSON（Assets/_Project/Data/Levels/**）、玩法代码（Scripts/{Core,Player,Spatial,Rooms,Puzzles}/**）、碰撞、门膜、
  门框颜色、verify.sh、测试；手改 .unity / .prefab
- 红色只给可重连门；不加会被误读成交互的发光件
- 可旋转房间：不开窗，外包围盒不能变大
- Blender 或 Unity 跑不起来时，不许伪造结果，不许用别的方式绕过：直接在 HANDOFF 写「Blender 没跑成」或「Unity 没跑成」，附报错，然后停止
- 删除或改动不是你本次创建的文件

【任务 brief】
<把 brief 全文贴在这里>
```

## lead 验收清单（收到 HANDOFF 后）

1. 打开每张三联图，和参照图比：掉档就退回，附具体意见。
2. 看 `AssetQA.json`：ERROR = 0；逐条看被接受的 warn。
3. 在 main 上：`git diff main...art/<任务> --stat` 只应涉及 Parts、Tools/Blender、ArtParts、ArtShots；`python3 Tools/art_check.py --staged` 通过后再提交。
4. 合入后跑 `Tools/verify.sh auto`；删掉 worktree。
