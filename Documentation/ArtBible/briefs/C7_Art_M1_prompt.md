你在 NULL SPACE（Unity 6.3 URP 第一人称空间解谜游戏）里做第七章歌剧院的正式美术。用中文写所有文档和 HANDOFF。这一轮是 M1：搭建编译管线，并做出三间样板房。

【Blender 技能】
你装了 blender-agent-skills 插件。开工前读这几个 skill，按它们的做法做：blender-core、blender-pipeline-automation、blender-pbr-materials、blender-texture-baking、blender-lighting-lookdev、blender-export-pipelines、blender-game-optimization、blender-asset-qa。交付前必须过一遍 blender-asset-qa 这道关。
Blender：/Applications/Blender.app/Contents/MacOS/Blender（5.2.3）。你是在沙盒外启动的，Blender 可以正常跑。跑不起来时，不许伪造结果，也不许用别的办法绕过：在 HANDOFF 里写「Blender 没跑成」，附上报错，然后停止。

【工作位置】
只在当前目录里工作（git worktree ../NullSpace-art-c7m1，分支 art/c7-m1）。不要读写 ~/Dev/NullSpace 主工作区，不要切换分支，不要合并，不要推送。
在本分支提交时，逐个 git add 明确的路径，用 git status --short -uall 确认没有漏掉新文件。git 写不进去的话（共享 .git 的锁），就用 git bundle 交付到 /private/tmp/art-c7-m1.bundle，并在 HANDOFF 里说明。

【开工前必读】
1. Documentation/Architecture/C7_Opera_Compiled_Contract.md：接口契约，已冻结，逐条遵守。有不合理的地方写进 HANDOFF 的「契约问题」一节，不要自己改契约。
2. Documentation/GDD/c7/C7_Art_Plan_v0.1.md：整体计划。
3. CLAUDE.md：「关卡数据与房间坐标约定」「外观层契约」「已知坑」。
4. Documentation/ArtBible/Blender_Asset_Pipeline.md（尤其 §1 质量线、§7.2b 摆位）和 Documentation/ArtBible/Ch5_A4_Blender_Lookdev_Rules.md。
5. 参考地图：Tools/Blender/ch7/OperaReference/README.md、build_reference_opera.py、C7_OperaReference.blend（只读，冻结）、Assets/_Project/Art/Chapter7/OperaReference/SceneData.json（136 个材质、灯光）。
6. 第 6 章编译管线作为写法参照（不要改它）：Tools/Blender/ch6/inn/compile_level.sh、compile_inn_room.py、ihash.py。
7. 关卡：Assets/_Project/Data/Levels/Level_C7_Opera.json（只读），以及生成它的 Tools/LevelSolver/gen_c7_opera.py。注释里写了每间房怎么从参考地图的内墙定位置（Unity x = Blender x，Unity z = Blender y），还写了哪些房间是新加的、哪些加宽过。
8. 质量线参照图：Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg、ch5_B_2.jpg（第 5 章引擎内截图），用图片工具实际打开看。

【本轮要做的】

A. 管线（Tools/Blender/ch7/opera/）
  - compile_level.sh、ohash.py，以及每间房一个配置文件 rooms/<roomId>.json，命令和哈希按契约 §2 和 §4。
  - 编译脚本：从参考 .blend 取出这间房相关的对象，变换到房间局部坐标（Unity 轴），按房间盒裁切，按关卡 JSON 开门洞和窗洞，套用补丁，加陈设，在 Blender 里用 Cycles 烘焙只算漫反射的入射光到 uv1 图集（Light.exr），导出 Room.fbx（Shell / Glass / Emissive / Vista + Axis_X / Axis_Z）和 manifest.json，产物放 Assets/_Project/Art/CompiledOpera/Level_C7_Opera/<roomId>/。
  - 烘焙时，房间外面的地方（相邻房间、池座大空间）要作为遮挡体和反弹面参与，但不导出。门洞外的光可以用对面房间的大致亮度补上（在房间配置里写）。

B. 对齐报告：Tools/Blender/ch7/opera/Alignment_Report.md
  - 把关卡全部 35 间房的盒子（内表面）叠到参考地图上，出俯视图和两张剖面图（PNG，自己打开看），确认左右没有翻转（lateralSign）、楼层高度对得上。
  - 逐间列出：参考地图里有没有这间房；关卡尺寸和地图尺寸的差；关卡碰撞（地板、座椅排、台阶、fixtures、platforms）和地图视觉差多少（超过 0.03 m 的都列出来）；准备怎么处理（以关卡为准改视觉）。
  - 地图上没有的房间（CUBE、UNDER、LOGE13、LCORRX、ALCOVE，以及加宽过的包厢）：写清楚打算用哪些参考地图构件和材质，按同一套剧院语言补出来。

C. 三间样板房：Room_LOGE13（新房间，挂在吊杆区上方，西窗看舞台，东墙是红框门）、Room_LCORR1（包厢后面的弧廊，有 3 扇红框门）、Room_LOGE02（加宽后的包厢，东窗看池座）
  - 完整做，不做低配：墙面护墙板、壁纸或织物、踢脚、顶棚线脚、壁灯、地毯、包厢栏板、座椅等，沿用参考地图的材质和贴图（深酒红丝绒，不是信号红）。
  - 陈设按「谁在这里做过什么」成组摆（§7.2b），不要散放。
  - 门洞周边 0.10 m 内留空；红框门、门膜、门牌都由运行时生成，不要画。
  - Blender 内检查图：用 Tools/ArtShots/c7_m1.json 的 6 个机位（房间局部坐标，眼高 1.6 m，yaw 0 = +Z / North），在 Blender 里用相同机位、相同 FOV（60°，水平方向按 16:9 换算）渲染，Cycles，开烘焙结果，放 Screenshots/c7_m1/blender/<name>.png。每张和第 5 章参照图并排拼成一张，自己打开逐张比较。掉档就继续改，不要交。
  - 引擎内的三联图由 lead 做（Unity 端的 Opera_v1 风格正在同时写）。你不用跑 Unity。

D. 自检（结果写进 HANDOFF）
  1) Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx <三间的 Room.fbx> --out Tools/Blender/ch7/opera/AssetQA_M1.json。ERROR 必须清零，每条 warn 要么修，要么写明接受的理由。
  2) 按 blender-asset-qa skill 的清单查：z-fighting、浮空件、法线、非流形、UV 重叠（uv1 图集不许重叠）、贴图色彩空间。
  3) 能站表面的高度检查：在 Blender 里按关卡 JSON 重建这三间房的碰撞盒（地板、fixtures），在能站的表面上每 0.25 m 向下打射线，测到 Shell 的距离，最大差值要 ≤ 0.03 m。写成脚本放 Tools/Blender/ch7/opera/check_walkable.py，以后每间房都会用。
  4) 三角形数、材质数、图集分辨率，对照契约 §5.7 的预算。
  5) 再跑一遍 ohash.py --all，确认三间房的 manifest 哈希和它一致。

E. 交付
  - 在本分支提交一次：脚本、房间配置、产物（FBX、EXR、manifest，不要 .meta，Unity 会生成）、检查图、对齐报告、AssetQA。
  - HANDOFF：Tools/Blender/ch7/opera/HANDOFF_M1.md，一页，写清：做了什么；每间房的编译时间、三角形数、图集尺寸；五项自检结果；对齐报告的要点；契约问题；下一步建议（M2 的房间按什么顺序做、能不能拆成多个 worktree 并行）。

【硬性禁止】
- 改关卡 JSON、gen_c7_opera.py、玩法代码（Scripts/**）、测试、verify.sh、碰撞，手改 .unity 或 .prefab，改 C7_OperaReference.blend 本身（要改就写补丁脚本）。
- 红色只给可重连门。不加会被误读成交互的发光件。
- 网格里不放文字。
- 删除或改动不是你本次创建的文件。
- 外部素材：允许下载，条件见 CLAUDE.md「外部素材」一行（CC0 优先；下载当时就在 Documentation/ThirdPartyLicenses/README.md 登记一行）。
