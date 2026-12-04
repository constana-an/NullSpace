# 美术任务 C6-01 第 2 步：内汤 + 客房廊的正式陈设（2026-12-04）

接在第 1 步后面，同一个 worktree、同一个分支。等当前那次 Codex 运行结束后再发（不要两个 Codex 同时改这个 worktree）。Codex 要以完全权限运行。

~~~text
继续美术任务 C6-01（第 6 章 内汤 Room_BATH + 客房廊 Room_GUESTC）。上一份提示词 Documentation/ArtBible/briefs/C6_Bath_GuestC_prompt.md 的所有规则继续有效，只有下面写明的地方例外。所有文档和 HANDOFF 用中文写。

==================== 0. 位置 ====================
cd ~/Dev/NullSpace-art-c6-bath（分支 art/c6-bath-guestc）。只在这里读写和提交，不碰 ~/Dev/NullSpace 主工作区，不合并、不推送。
看状态一律用 git status --short -uall。

==================== 1. 先收尾第 1 步的修改 ====================
lead 的第 1 步意见（哈希只算本关本房间那一段；浴池往东延长或补小木汤槽；地砖改成石灰色调；高窗冷光；客房廊墙面挂件和坐垫；门牌被长押挡住的问题对所有编译房间统一处理）如果还没做完，先做完。
完成标志：
- python3 Tools/Blender/ch6/inn/ihash.py 和 Unity 生成日志的哈希一致；
- Assets/_Project/Art/CompiledSnowInn/ 下每个房间的 manifest 哈希都等于 ihash.py 当前算出的值（全部 FRESH）；
- 两个房间的三联图已按新构图重出。
构图到此视为 lead 已批准，不用停下等待，直接进入第 2 步。

==================== 2. 第 2 步：把方块代理换成正式陈设 ====================
SnowInnDressing.json 里每个 proxy_* 都换成正式模型，最后一个代理也不留。每一件自己决定来源：

A. 上网找（用户已允许直接下载，不用先问）：
   - 先找这些站：Poly Haven（CC0）、Kenney（CC0）、Quaternius（CC0）、ambientCG（CC0 贴图）、OpenGameArt 和 Sketchfab（只要 CC0 或 CC-BY，用许可筛选）。
   - 第 1 步已经下载的 3 个 glb（Logs/step1-stage/external-models/：浴凳木桶、藤编篮、和箪笥）可以用。先到来源页确认写明 CC0；42 MB 的和箪笥套件只取需要的那一件。
   - 许可必须允许商用和修改（CC0 优先；CC-BY 要在登记里写署名要求）；不用从其他游戏 / 影视扒出来的、没有明示许可的、或许可写得含糊的。
   - 下载当时就在 Documentation/ThirdPartyLicenses/README.md 登记一行：名称、来源 URL、作者、版本、许可证、署名要求、修改情况（减面、改色等）、使用范围、可进公开仓库；写上原件的 SHA-256。
   - 原件和许可原文放 Tools/Blender/third_party/<名称>/（.glb / .blend 走 LFS，会自动处理）。
B. 自己在 Blender 里建模：参考 12-03 的源文件（只读）~/Dev/NullSpace/Tools/Blender/ch6/OnsenGuestroomDressing/、InnThresholdDressing/、RotenburoModularKit/，按质量线重做。

不管哪种来源，进房间之前都要在 Blender 里加工成第 6 章的样子：
- 低多边形 + 平直着色（方向文档 §0、§3）。去掉原有的 PBR 贴图和法线贴图，材质换成编译器色板（ipal.py）里的键，例如 hinoki、hinoki_d、wood_m、stone_l、indigo、coping、bath_stone；需要新颜色就按方向文档 §2 在 ipal.py 里加键，不另造颜色。
- 减面：每件 ≤ 3000 三角面（浴池 ≤ 5000），每个房间的陈设合计 ≤ 25000。
- 倒角捕光，分层清楚；和地面、墙面真实接触（不悬空、不和地面共面）；删掉背靠背的隐藏面和内部看不见的面。
- 加工好的网格存成 Tools/Blender/ch6/inn/props/<名称>.blend（每件一个对象，原点在底面中心，Blender Z 向上、−Y 为正面，米制）。

接入方式和第 1 步相同：在编译器里和房间一起烘光，不用 ArtParts。
- 在 iparts.py 里加一个通用函数：从 props/<名称>.blend 里 append 对象，按 SnowInnDressing.json 给的位置和 yaw 放进 relief 缓冲。
- SnowInnDressing.json 每项改成 { "id", "source": "props/<名称>.blend", "position", "yaw" }，size 去掉，尺寸以模型为准。
- 哈希：ihash.py 和 SnowInnLevelStyle.cs 的 HashOf 都要把本房间引用的每个 props/*.blend 的文件内容（SHA-256）算进去，否则改了模型房间不会过期。两边必须一致。
- 改了 iparts.py / compile_inn_room.py 后，CompiledSnowInn/ 下所有已编译房间都要按新哈希重编（FORCE=1），最后全部 FRESH。

具体陈设（坐标都是房间局部坐标，以第 1 步收尾后的 SnowInnDressing.json 为准；可布置区和必须留空的范围见上一份提示词第 5 节，不能越界）：
Room_BATH（内汤，清晨）
- 贴南墙的室内浴池：石砌池沿（coping）、池壁（bath_stone）、静止水面；不放进水口、阀门、浮台这类会被当成机关的东西
- 东南的小木汤槽，或者延长后的浴池（以第 1 步的结果为准）
- 东北洗い場：冲洗凳 + 木桶（可以用下载的 bath-stool-bucket 加工）、低矮洗面台、墙上的镜子和水龙头（镜面用 stone_l 之类的浅色块，不做真实反射）
- 西北更衣角：脱衣架（hinoki）、藤编篮（可以用下载的 rattan-baskets 加工）、叠好的毛巾
- 汤气：只在 HANDOFF 里写发射点（浴池和汤槽水面上方），Unity 用现有蒸汽粒子，不烘进贴图
Room_GUESTC（客房廊，深夜）
- 西南：行李组（旅行箱、包袱、斗笠之类，wood_m / indigo）
- 西北：矮柜（可以用下载的和箪笥加工，只取一件矮柜）+ 插花小花瓶
- 南墙东段：挂轴或壁挂（indigo），贴墙薄件
- 西墙门两侧、长押高度的挂件，矮柜旁的坐垫（indigo），以第 1 步收尾时摆的位置为准
- 不加任何暖光源：行灯是唯一的暖光，也是玩法

==================== 3. 自检（四项结果都写进 HANDOFF） ====================
1) Blender 质检：把每件加工后的陈设单独导出成 Tools/Blender/ch6/inn/props/qa/<名称>.fbx（只用于质检，不进 Assets），运行
   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- \
     --fbx Tools/Blender/ch6/inn/props/qa/*.fbx --max-tris 5000 --out Tools/Blender/ch6/inn/props/AssetQA.json
   ERROR 必须清零。「flat colour only」这条警告在第 6 章是预期结果（平直着色是本章风格），在 HANDOFF 里统一说明一次即可；其余警告要么修，要么逐条写理由。
2) python3 Tools/art_check.py 必须 ok。
3) 碰撞指纹：在本分支改动前的提交（cdf035a8，用 git stash 或临时 worktree）和现在各跑一次
   unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut <目录> -logFile Logs/fingerprint.log
   只 diff Collision/ 行，必须为空（你不改关卡 JSON，碰撞本来就不该变）。
4) 三联图：Tools/art_shots.sh Tools/ArtShots/c6_bath_guestc.json --before-dir Screenshots/art_shots/c6_bath_guestc/baseline/after
   打开全部 6 张 *_compare.jpg 和第 5 章参照图逐张比较：掉档就回去继续改，不要交。每张写一段说明：画面里有什么、和参照图相比还差什么。

另外按正式陈设的实际外形更新碰撞提案 Tools/Blender/ch6/inn/briefs/c6_bath_guestc_collision.json（高于 0.3 m、占地超过 0.4 × 0.4 m、玩家走得到的件都要有盒子）。

==================== 4. 提交与交付 ====================
- 在本分支提交（可以分两次：第 1 步收尾一次，第 2 步一次），逐个 git add 明确路径，不要 git add -A / git add .。
  要包含：编译器和哈希的改动、SnowInnLevelStyle.cs、SnowInnDressing.json、props/*.blend、third_party/ 下的原件和许可、ThirdPartyLicenses/README.md 的登记、重编后的 CompiledSnowInn 产物、碰撞提案、AssetQA.json、HANDOFF.md。
  不提交 Logs/、Screenshots/、props/qa/*.fbx。
- Tools/Blender/ch6/inn/briefs/HANDOFF.md（一页）：每件陈设的来源（下载 / 自建，下载的写名称和许可）、三角面数；三联图路径和逐张说明；四项自检结果；接受的警告及理由；汤气发射点；未解决的问题。
- 写完就停止，等 lead 验收。

==================== 5. 禁止 ====================
- 在 ~/Dev/NullSpace 主工作区写任何文件；合并、推送、切换分支
- 改关卡 JSON、玩法代码（Scripts/{Core,Player,Spatial,Rooms,Puzzles}/**）、测试、verify.sh；手改 .unity / .prefab
- 改门膜、门框颜色，或改名、删除、遮挡运行时按名字查找的对象（门框、膜、行灯、灯座、障子）
- 用许可不明、不允许商用或修改、或从其他游戏 / 影视扒出来的素材；下载了不登记
- 把下载的成品原样摆进房间（必须加工成第 6 章风格并一起烘光）
- Blender 或 Unity 跑不起来时伪造结果或绕过：直接在 HANDOFF 写「Blender 没跑成」或「Unity 没跑成」，附报错，然后停止
- 看不了图片时假装看过：如实写「无法查看图片」
~~~
