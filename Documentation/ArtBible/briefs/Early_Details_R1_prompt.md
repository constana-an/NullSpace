# 美术任务 Early-R1：前几章细节件返修、补流程（给 dot，2026-12-07）

dot 在 main 工作区里做了五批「前几章细节件」：`Tools/Blender/EarlyChapterDetails{,2,3,4,5}/`，都没有入库。lead 开子代理审了前三批 13 件：几何是干净的，QA 也可信，但以第 5 章为线整体没有达标。具体问题见下面提示词第 1 节。

这一轮做三件事：
1. 把文件搬进 dot 自己的 worktree；
2. 按审阅意见返修前三批 13 件，并真正接进关卡、出引擎三联图；
3. 第 4、5 批先不做新的，按新清单自查后列出问题。

**长期规则**已经写进 `Documentation/ArtBible/Blender_Asset_Pipeline.md` §7「小道具 / 细节件：常见问题和处理办法」（提交 `7d72092d`）。以后所有细节件都按它做，提示词里也要求 dot 先读它。

lead 已在 dot 的 worktree 从 main `7d72092d` 切好 `art/early-details-r1`。运行：

```bash
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text Early-R1$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/Early_Details_R1_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-early-r1.log 2>&1
```

## 提示词

~~~text Early-R1
你是 NULL SPACE 的美术代理（dot）。任务 Early-R1：返修你做的「前几章细节件」，并把流程补齐。所有文档用中文写。中途不用停下等批准：做完、自检、提交、写 HANDOFF 后停止。

==================== 0. 先读，再动手 ====================
1) ~/Dev/NullSpace/CLAUDE.md。
2) Documentation/ArtBible/Blender_Asset_Pipeline.md 全文，尤其是新加的 §7「小道具 / 细节件：常见问题和处理办法」。这是以后所有细节件的长期规则，不只是这一轮。读完在 HANDOFF 开头用三五句话复述：以后再接到「做几件小东西」这类需求，你会按什么顺序做。
3) 各章方向文档：
   - Chapter3_Comic_Direction.md
   - Chapter4_School_Direction.md
   - Chapter5_Boullee_Direction.md
   - Ch5_A4_Blender_Lookdev_Rules.md
   - 第 1 章 Art_v2 的配色用 NullSpacePalette。
4) 第 5 章入库参照集 Documentation/ArtBible/img/ch5_bar/。

==================== 1. lead 的审阅结论（前三批 13 件） ====================
做得好的：
- 13 件都没有非流形、退化面、重复顶点，缩放已应用，FBX 轴向对，你的 AssetQA.json 数字经复算可信。
- 陶鸟（Early3_C3_CeramicBird）的配色和表情是这批里最好的：赭黄短嘴、深蓝颈纹、墨色眼睛，远看就有表情。用户最喜欢它。

没达标的：
A) 流程跳过了：
   - 没有 brief；没在关卡里摆，没有引擎截图，只有 Blender 棚拍；
   - 文件直接放在 ~/Dev/NullSpace（main 工作区），不在自己的 worktree；
   - QA 只跑了插件的 qa_check，没用项目的 nullspace_asset_qa.py，也没给 --max-tris；
   - build.py 是从第 7 章脚本复制来的：文档串写着「C7 Close-up still life library」，还引用了 WineVelvet / Gilt 等第 7 章的键。
B) 材质：第 4、5 章的件是 5×5 色块图集，噪声强度只有约 0.07。按 Blender_Asset_Pipeline.md §1，「只有命名纯色 = 不达标」。
C) 造型：
   - 扫帚簸箕（Early3_C4_BroomAndPan）：
     - 柄是弯的（build.py 约第 176 行，5 个控制点斜率不一致）；
     - 全长只有约 0.53 m，像手扫把；
     - 18 束毛绕成一圈，像圆刷，不像扁平扫帚头；
     - 簸箕把手有扭绞（tube() 在 |t.z| > 0.91 时换了参考轴）；
     - 扫帚斜着放，顶端什么都没靠着。
   - 双耳石瓶（Early3_C5_LimestoneAmphora）：
     - 32 段旋转体是平直着色，刻面很重；
     - 石色做成了一圈圈色带，看起来是条纹；
     - 雕纹是几道窄缝，耳柄有折角；
     - 造型是希腊陶瓶，不是 Boullée 的语言。
   - 果盘（Early2_C3_ComicFruitDish）：「橙子」是扁圆饼、褐黄色，看着像饼干。
   - 书包（Early2_C4_CanvasSatchel）：像薄荷色饭盒包，没有斜挎带，不是军绿帆布。
D) 技术：
   - UV2 一个三角形占一格，只用了约 25% 的面积，纹素密度差 10–56 倍，不能拿来烘焙；
   - 背靠背隐藏面：通风格栅 4 对、样石 13 对、长凳册 7 对、古籍 6 对、扫帚 8 对；
   - 贴图 960²，不是 2 的幂；
   - FBX 嵌入了贴图（embed_textures=True）；
   - 每批的 *_Kit.zip 约 11 MB，不能入库。
E) 圆润形体用了平直着色：陶鸟 20 段、仙人掌。进了第 3 章的卡通着色器，暗步交界会是锯齿。

==================== 2. 位置和边界 ====================
- 工作区：cd ~/Dev/NullSpace-art-c6-bath，分支 art/early-details-r1（lead 已从 main 的 7d72092d 切好）。只在这里读写和提交。不切分支、不合并、不推送。
- 看状态用 git status --short -uall。提交时逐个 git add 明确路径。Unity 自动改写、和本任务无关的 .meta 不提交。
- 第一步，把 ~/Dev/NullSpace/Tools/Blender/EarlyChapterDetails{,2,3,4,5}/ **复制**到本 worktree 的同名路径：
  - *_Kit.zip 和 __pycache__ 不复制；
  - **不要删除、不要修改 main 工作区里的原件**，在 HANDOFF 里列出 main 里要删的路径，由 lead 删。
- **不改**：关卡 JSON、玩法代码、生成器、碰撞、门膜和门框颜色、编译房间、共享着色器。
- 接进关卡只通过 Data/Styles/ArtParts.json 加条目 + Art/Models/Parts/<包>/ 放 FBX（Blender_Asset_Pipeline.md §4 第 3 步）。
- **这一轮不做新的件**。第 4、5 批（8 件）只做自查，见第 3 节第 5 条。

==================== 3. 要做的事 ====================
1) brief：写 Documentation/ArtBible/briefs/Early_Details_R1_brief.md，13 件每件一段：
   - 放进哪一关、哪个房间（用章节表里的正式关卡；第 1 章 Art_v2、第 3 章 Comic_v2、第 4 章 Level_C4_School、第 5 章 Level_C5_Monument），具体靠哪面墙、窗台或角落；
   - 玩家在多远、从哪里看到它；
   - 真实物件参照：尺寸、年代、结构；
   - 本章做法（按 §7.2 的表）；
   - 三角面预算。
   摆位要求：
   - 不挡门、窗、机关、光路、推箱路线和视线发现；
   - 成组靠墙、靠窗、靠工作区，不在房间中间散放；
   - 不放在可旋转房间里（旋转后会悬空）。
   写好后直接做下一步（这一轮不用停下等批准），但 lead 验收时摆位不合理会退回。

2) 机位：写 Tools/ArtShots/early_r1.json。每件至少两个玩家眼高 1.6 m 的机位，一个近（1–2 m）、一个远（≥ 5 m），ref 用 img/ch5_bar 或本章最好的完成房间。可以按关卡分成多个机位文件，art_shots.sh 一次只跑一关的话就分文件。

3) 返修。按 §7.2 / §7.3 做，每件写出改了什么：
   - 扫帚簸箕：重做。
     - 九十年代中国教室值日用的高粱扫帚或塑料扫帚，全长 1.1–1.3 m，直柄，扁平扫帚头；
     - 长柄簸箕约 0.9 m，修掉把手扭绞；
     - 整组按靠墙放设计，原点在地面接触点，柄顶靠墙。
   - 双耳石瓶、样石（Early_C5_FlutedStoneSample）、古籍图纸（Early2_C5_ArchiveFolio）：按 Boullée 和 A4 规则重做材质。
     - 暖石灰石，砌块或磨面贴图（2 的幂），粗糙度有起伏，倒角，烘 AO；去掉色带。
     - 石瓶的造型改成 Boullée 的语言：素面、厚重、纯几何，比如带凹槽的圆柱瓶或球形瓮配方座。可以换掉双耳造型，在 HANDOFF 里说明为什么。
     - 古籍图纸要有纸张和墨线的真实感。
   - 第 4 章三件（暖水瓶 Early_C4_TeacherFlask、书包 Early2_C4_CanvasSatchel、扫帚簸箕）做写实材质：
     - 搪瓷掉瓷、帆布织纹、木纹、钢件划痕；
     - 书包改军绿帆布，加斜挎带和翻盖扣。
   - 果盘：橙子改成球体，暖橙色（第 3 章色板 #D99A4E 或 #E3A94B），三颗堆叠要自然。
   - 陶鸟、仙人掌：
     - 改平滑法线或加权法线；
     - **陶鸟的配色、造型、比例都不动**；按第 3 章规则不加纹理；
     - 引擎截图里确认描边和颈纹在 1.5 m 和 3 m 都清楚。
   - 第 1 章四件（通风格栅、卷线挂架、长凳册、雨水口）：
     - 删隐藏面、修 UV2 / 贴图规格；
     - 接进关卡后，如果和 Art_v2 的三档明暗或描边不协调，就调整；
     - 卷线挂架写明属于哪一章哪一关（旧第 2 章已并入第 1 章）。
   - 全部件：
     - 删掉背靠背隐藏面；
     - UV2 按面积打包、留边距（要烘光的件），不烘光的件不交 UV2；
     - 贴图改成 2 的幂，FBX 设 embed_textures=False，贴图单独入库；
     - build.py 清掉第 7 章的残留，改成本包自己的文档串和材质键。

4) 接入和自检：在本 worktree 里接进关卡，然后按 Blender_Asset_Pipeline.md §4 第 4 步的四项全部跑：
   - nullspace_asset_qa.py，带 --max-tris，要烘光的件带 --expect-lightmap-uv；
   - art_check.py --staged；
   - 碰撞指纹只比 Collision/ 行，必须一致；
   - art_shots.sh 三联图。
   三联图逐张自己看：和第 5 章参照或本章最好的房间比，掉档就继续改。看不出来、或者拿不准算不算达标的，写进 HANDOFF，不要回避。
   测试：Tools/verify.sh（生成 + EditMode）必须绿。

5) 第 4、5 批自查：按 §7 的清单逐件写一行。
   - 内容包括：有没有 brief、尺寸和真实物件对不对、材质做法对不对、隐藏面、UV2、贴图规格、法线；
   - 每件给一句结论：可以按本轮方法修 / 要重做 / 建议不做；
   - **不要动手修**，lead 看完自查再派下一轮。

==================== 4. 交付 ====================
- 在 art/early-details-r1 上提交。可以分几个提交，但每个提交都要能独立通过 art_check。逐个 git add 明确路径；zip、预览拼图、__pycache__ 不入库。
- 写 Tools/Blender/EarlyChapterDetails3/HANDOFF_early_r1.md（中文），内容依次是：
  1. 开头复述你以后做细节件的流程（见第 0 节第 2 条）；
  2. 13 件逐件表：关卡 / 房间、改了什么、面数和预算、三联图路径、结论（自认达标 / 仍有问题）；
  3. 自检四项的结果；
  4. 第 4、5 批的自查表；
  5. main 工作区里要删的路径清单；
  6. 没做完的和原因。
- 不要用 pgrep -fl / ps 打印命令行，不要 pkill。Blender 或 Unity 跑不起来就如实写「没跑成」，不要绕过或伪造。
- 写完停止。
~~~
