你在 NULL SPACE 继续做第七章歌剧院正式美术，这一轮是 M2b：M2 引擎内评审后的两处修补。中文写文档和 HANDOFF。用 blender-agent-skills（blender-hardsurface-modeling、blender-pbr-materials、blender-export-pipelines、blender-asset-qa）。

【工作位置】git worktree ../NullSpace-art-c7m2b，分支 art/c7-m2b，基于 main（已含 M2 三条线）。规则同 M2（先读 Documentation/ArtBible/briefs/C7_Art_M2_prompt.md 的「并行规则」「质量线」「硬性禁止」，本轮本线前缀 m2b）。不碰主工作区，不合并、不推送，逐个 git add 明确路径。git 写不进去时用 bundle 交付到 /private/tmp/art-c7m2b.bundle。
本轮额外允许改：rooms/Room_FOYER.json、sets/m2foh_*.py（前厅线已结束，由你接手），以及 Art/CompiledOpera/Level_C7_Opera/Room_FOYER/**。

【1. 前厅吊灯只留一盏，挂在用户定的位置】
现在 FOYER 有两盏吊灯：前厅线在中轴新做了一盏双层吊灯；运行时的灰盒吊灯 C7_Foyer_Chandelier 在用户 12-09 定的位置：房间局部 x=2.0、z=3.7，吊坠底部约 y=4.0 m（见 Assets/_Project/Scripts/Editor/C7GreyboxDressing.cs 的 ChandelierLocal 注释：从出生点看验票台的视线偏右，第二幕从画门里退几步还能看到它）。
做法：把编译件里那盏正式吊灯移到这个位置（吊杆从顶棚垂下，吊坠底 ≈4.0 m，规模按这个位置和视线调，不能挡出生点 → 验票台的视线），删掉中轴那盏，重新烘焙（光从新位置来）。lead 会在 Unity 里关掉灰盒吊灯的网格，保留节点和它的实时灯。
重编 FOYER，四项自检，重拍 Tools/ArtShots/c7_m2_m2foh.json 里 foyer_* 四个机位。

【2. 追光灯正式模型（运行时可交互件）】
追光是玩法物件，运行时由 Assets/_Project/Scripts/Editor/LevelGameplayBuilder.Ch7Spot.cs 生成（只读，看懂结构）：节点 FollowSpot_<id> 原点处有碰撞盒 LevelLayout.FollowSpotSize；子件 _Base（中心 (0,-0.2,0)，0.3×0.1×0.3）；转动的头 _Head（原点）下有 _Lamp（0.22×0.22×0.42，中心在头原点，灯口朝 +Z）和 _Lens（z=+0.215，0.16×0.16）；还有吊杆 _Hanger 和滤片口的黄铜框。关卡里有三台：Room_LOGE13、Room_GALLERY、Room_WINGL。
做一台 1920 年代剧院追光灯（铸铁 / 黑漆灯筒、黄铜铭牌位（无字）、散热鳍、前端遮光板、叉架底座），交付一个 FBX：Assets/_Project/Art/Chapter7/OperaKit/m2b/SM_C7_FollowSpot.fbx，内含三个独立网格，名字和枢轴严格如下（lead 用它们替换运行时的灰盒网格，所以尺寸必须落在同样的包围范围内，不得超出碰撞盒）：
- `Base`：叉架和底座，枢轴 = 灯头转轴中心（与 _Head 原点重合），不随灯头转。
- `Lamp`：灯筒 + 鳍 + 遮光板，枢轴 = 转轴中心，灯口朝 +Z，可绕 Y 轴转。
- `Lens`：灯口玻璃一片，枢轴 = 转轴中心（lead 给它发光材质）。
Unity 坐标系导出（+Y 上、+Z 前，按 blender-export-pipelines 的 Unity FBX 预设），单位米，缩放已应用。材质：2048 以内 PBR（底色 / 法线 OpenGL / URP 遮罩，A 通道光滑度），贴图放同目录。三角面 ≤15k。出四向看样图放 Screenshots/c7_m2b/followspot/。

【验收与交付】
- FOYER：编译通过、ohash FRESH、四项自检。追光：blender-asset-qa 通过，Unity 预设导出后重导入检查轴向、枢轴、尺寸（写进 HANDOFF 的表格：每个网格的包围盒 min/max）。
- HANDOFF：Tools/Blender/ch7/opera/HANDOFF_M2b.md，逐条写做法、自检、许可（下载了素材就登记）。
