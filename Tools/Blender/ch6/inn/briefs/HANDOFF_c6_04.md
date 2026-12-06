# C6-04 雪宿第一、二幕：四间交付，两间待修共享编译器

> 第一轮为历史记录；最新成品与验收见文末 C6-04b。

基线 `2dc93a53`，工作分支 `art/c6-04`。仅动本批编译房外观；没改关卡 JSON、生成器、玩法、共享编译器、ArtParts 或其他房间配置。陈设是本批自制，未引入外部素材。

| 房间 | 陈设、预算及玩法留空 |
|---|---|
| 小仓库 SHED | **7,508 三角**：开放木架 568、草席及坛罐组 2,384、编篓 1,120，工具挂架 1,072 × 3、入口木雕 220；南墙成组，入口两侧分散高件，北门内和中线彩蛋留空。 |
| 无门之间 NOMON | **1,776 三角**：短木托条及枯枝壁饰 308 × 2、矮凳 176、陶器 324、木雕 220 × 3；东墙做低矮安静的一组，西门通道和东侧彩蛋净空，无新增纸面、行灯或门形家具。 |
| 押入 CLOSET | **2,964 三角**：开放架 568、叠被 264 × 2、圆编篓 1,120、挂饰 308、木雕 220 × 2；只贴边，`Box_CLOSET` 原位与中线不动。当前无可通行的门，是 GUESTD 隔纸看到箱子而不是找门的干扰间。 |
| 侧院 SIDE | 庭院模式，只烘房壳，零新增陈设；`lanternGeometry:false` 保留雪堆和脚印灯光，唯一灯身/铃沿用 ArtParts，压板、环线与门不动。庭院壳自带立面格窗，现有开关不覆盖此路径。 |
| 庭池 POND | **未接入。** 试编把无顶庭池封顶并增加两个吊行灯；既有 ArtParts 池岸/甲板与新网格共面，在俯拍及入门同时出现明显闪烁。保留原有开放天空、池岸、浮台和机关。已有竹石、木栏候选，未进运行时。 |
| 翻转客房 FLIP | **未接入。** 同一玩家眼高镜头试编 0° / +90°：冰道从北墙降到地面，`FLIP_H` 到北墙且门槛齐地，轴座与安全带仍可识别；现有编译器在轴墙无条件生成拟障子格子板与发光灯面，`windowShoji:false` 不控制这段，故撤回试编，保留原外观。 |

**镜头**　`Screenshots/art_shots/c6_04/final/`：按房间前缀查 `*_compare.jpg`。POND（南入口、上层平台、中央甲板）与 FLIP（南门、西冰/轴座、仰看舱口）共六张保留改前外观，**不算成品**；试编证据另放 `Logs/c6-04/probe-captures/`（`pond_south.png`、`pond_gallery.png`、`flip_0.png`、`flip_90.png`）。

- `shed_1_threshold`：进门对准南墙收纳组并看到彩蛋前的净空；`shed_2_opposite_diagonal`：回看北门的出入净宽和侧墙工具。
- `nomon_1_west_entry`：西门向东，矮凳、陶器、枯枝和留空的彩蛋位置同框；`nomon_2_quiet_corner`：从东南角回看西门，和墙上装饰明显分开。
- `closet_1_view_from_north`：从背侧检查原箱与中线；`closet_2_view_from_south`：从障子所在一侧检查叠被和编篓的轮廓不与箱子混淆，房中不添门。
- `side_1_west_entry`：西门向东看压板和木缘侧；`side_2_veranda_to_lantern`：从缘侧看脚印起点、单灯和两扇门。室内对照第 5 章的结构层次与明暗关系，不追求本轮不要求的硬边光斑。

**技术证据**　9 件 FBX 回读、0 ERROR；单件最高 2,384 三角，单房最高 7,508 三角。QA 的纯色警告符合本章分色加烘焙管线；叠被搁架离地、挂饰原点在墙、草席/罐件在架上，均非落地悬空；叠被和编篓内部贴面、被芯及篓盖结构为不可见面。三间室内地板只用两种近色长木板（线性亮度相差 6.32%），暗细缝不算第三板色。

- `art_check --staged`：215 个摆位、254 个文件，通过。
- 碰撞指纹：91 场景、13,238 条 `Collision/` 记录逐行一致；本批六间含 137 条。差异文件为空。
- 新鲜度：42 个 manifest 全部 FRESH（第 6 章既有 15 间和仓库中既有 2 个外景均未重烘），Unity 生成无 `stale compiled`。
- 第 6 章实机支线机器人 `SideQuest_A2S7_RoomWithoutDoors`：1/1 通过；隔纸识别、进入 NOMON 并拿到 `c6.side.shoji` 彩蛋。
- `BASE=2dc93a53 SHARDS=2 Tools/verify.sh auto`：退出 0。EditMode 4,486 通过；PlayMode 376 通过、50 个正常跳过、0 失败。与单进程 XML 的 426 个测试名及结果逐项一致。单进程第一次退出 4，是范围审计把两个无测试方法的辅助机器人（IceLoopRobot、ZoneRobot）误当测试类；未改测试脚本。

三只 `Dressing_C604_*` 碰撞盒是提案，未安装：SHED 木架及编篓，NOMON 矮凳；CLOSET 无玩家入口，不装。文件 `briefs/c6_04_collision.json`。

**给 lead**　请先让 POND 编译保留无顶（`ceiling:false` 要进入 Python/C# 对称房间投影）并明确既有池岸/墙/看台由哪一层独占；应保留现有活动浮台、进水口和阀门 ArtParts，以及第三幕的水面倒影视线。FLIP 给轴墙格子板、发光灯面各一个房间关闭开关，保留轴承、安全带和烘焙亮度，再复核横竖两个姿态。两处都不用改玩法。

---

## C6-04b：庭池、翻转客房收尾；侧院、小仓库返工

以合并后的 `79b68c9f` 为基线（主线 `a8379759`，含 C6-B2 和其 42 个陈设碰撞盒）。只改 `art/c6-04` 的目标房；NOMON、CLOSET 保持上一轮的状态。未改关卡 JSON、玩法代码、ArtParts 或外景。所有新增陈设均在本地 Blender 建模，未引入第三方素材。

### 表面归属：POND

| 表面或物件 | 唯一绘制层 |
|---|---|
| 房间地板、舱口周边、池底铺石 | 原 ArtParts：`SM_PG_PondBasin`；舱口/门膜仍由运行时 |
| 池岸、池壁和西窗湿边 | 原 ArtParts：`SM_PG_PondBasin`，西窗湿边由 `SM_FD_PondEdge`；不叠编译砖面 |
| 南、北、中、东甲板与 2.5 m 看台台体 | 原 ArtParts：`SM_PG_PondBasin` |
| 四面围墙、西墙低窗、墙帽 | 原 ArtParts：`SM_PG_PondWalls`；保留原窗洞和低窗视线 |
| 北回廊局部旧檐、固定旧灯和挡板 | 原 ArtParts：`SM_PG_PondGallery`；局部旧檐不是封顶 |
| 水面及倒影、冰面 | 运行时；不引入第二张水面 |
| 活动浮台、进水口与阀门 | 保留运行时对象，原 ArtParts 附着的外观随机关；不烘进房壳 |
| 天空、时段色彩 | 运行时。编译器不输出满幅屋顶、天花、梁格、新吊灯；离线柔光只烘新增陈设 |
| 两角竹石及木栏 | 本轮编译几何；只占甲板的靠墙角落，避开阀门、低窗、浮台、进水口和反射路径 |

### 房间选项与兼容性

| 选项 | 缺省（原样） | 本轮配置 |
|---|---|---|
| `openSky` | `false` | POND 打开；要求关卡已有 `ceiling:false`，配合 `ownedSurfaces:artPartsBasinWallsGallery` |
| `axisWallPanels` | `true` | FLIP 关闭自动拟障子轴墙板 |
| `lampPanels` | `true` | FLIP 取消轴墙灯框和灯面；保留相同离线灯坐标、能量和数目 |
| `courtyardWindows` | `shoji` | SIDE 用 `darkGlazing`（单片暗玻璃、木框、窗台），不加格纸或发光层，`lanternGeometry:false` 保持 |
| `compilerOptionsDigest` | 不填写 | 仅上述三间记录扩展脚本 SHA-256；摘要不匹配时编译入口直接报错，不得借缓存跳过 |

`compile_level.sh` 仅给显式选项选择扩展入口。未开启的房间依然执行未改字节的 `compile_inn_room.py`；原 Python/C# 哈希算法未改。后续若改扩展脚本，须同步刷新用到它的三个房间的配置摘要，不能只复制缓存文件。

### 镜头与构图

固定 14 张沿用 `Tools/ArtShots/c6_04.json`（左：上一轮的原始基线；中：本轮；右：第 5 章）。两张姿态三联图左栏是上一轮在同机位的试编，不是灰盒。图在 `Screenshots/art_shots/c6_04b/final/`。

| 镜头 | 逐张检查 |
|---|---|
| `pond_1_south_entry` | 从入口看两个池的分界、原水面和前进方向，远角种植不抢主轴。 |
| `pond_2_gallery_to_pools` | 由看台回看西墙低窗、池岸及中央甲板，旧檐只遮看台边。 |
| `pond_3_central_deck` | 中央甲板看浮台、东池、东门；走道上无新增陈设。 |
| `flip_1_south_entry` | 入口先看到轴承、北墙冰道及其落点，墙面没有纸窗或灯箱。 |
| `flip_2_ice_and_axle` | 同框看侧轴、原冰面和安全带；贴墙压条退在冰道两边。 |
| `flip_3_ceiling_hatch` | 仰看舱口及北墙冰条；出口周边无悬挂件。 |
| `flip_pose_00` | 固定眼高，北墙冰置于竖面，保留轴承红环与安全带。 |
| `flip_pose_90` | 以同一世界机位旋转 +90°，检验冰条与原顶舱口的落点及贴墙件。 |
| `side_1_west_entry` | 行经雪院看侧墙暗玻璃与压板；亮点来自石灯而不是窗。 |
| `side_2_veranda_to_lantern` | 回望唯一的石灯和门，窗不再像纸门，无新陈设碰脚印路径。 |
| `shed_1_threshold` | 进门读到三面墙的收纳主题；木架、长箱、草包不长成可推立方体，彩蛋轮廓独立。 |
| `shed_2_opposite_diagonal` | 斜看北门与雪具，北门内净空不被侧墙堆放遮住。 |
| `nomon_1_west_entry`、`nomon_2_quiet_corner` | 已通过的矮凳、陶器、枯枝和隔纸阅读顺序，不改。 |
| `closet_1_view_from_north`、`closet_2_view_from_south` | 已通过的叠被、篓和原箱子，不改。 |

参考第 5 章的前中远层次及主次明暗，不照抄其大型硬边天光。庭池近远复查、抬头看天图及翻转双姿态原图在 `Screenshots/art_shots/c6_04b/details/`。

### 预算、实机与碰撞提案

| 房间 | 本次交付 |
|---|---|
| POND | 两组竹石各 1,452 三角，两段贴墙木栏各 616，合计 **4,136**。实机 `PlayerCamera_PondWaterAndFloat` 通过：南入口、上层平台在 A 池满水时，中央甲板在 B 池满水且浮台升起时，各拍原机位和近景。开天空洞图及近远看均未见上一轮大块共面交替。`pond-live/` 三张三联图的左栏特意标为编辑器基线，不能与中栏实际水位直接等同。 |
| FLIP | 五条对称薄木饰，单件 444、合计 **2,220**，本体厚 12.1 cm、离墙最远小于 15 cm。实际 X 轴 +90° 时北冰的中心落到世界 y=0，舱口中心在 y=1.10（2.2 m 开口门槛齐地），冰条和舱口中线不被新件遮挡。 |
| SIDE | **0** 新陈设三角。窗型改在庭院房壳内，单片暗玻璃不再有障子格或背光；脚印灯、压板与雪缘保留。 |
| SHED | **12,416** 陈设三角（含旧件）；新增长条收纳箱、米袋、草包、蓑衣斗笠、挂雪具。西墙蓑衣顶部约 2.07 m，东墙雪具 2.17 m，南墙木架 1.91 m；两侧中景成组，地面堆放退到墙边。旧木架后移 9 cm，落实彩蛋周围 1 m 净空；北门内 1.5 m 不放陈设。 |

碰撞盒均为 `briefs/c6_04_collision.json` 的接入提案，**未装入关卡**。新增 SHED 的长箱、米袋、草包，POND 的两组竹石、两段木栏，共七个；另跟着木架摆位修正旧提案。请 lead 决定是否接入；接入时应复查院池甲板边缘和仓库通路。本轮没有需要 lead 解决的编译器阻塞。

### 编译摘要（SHA-256）

| 房间 | 改前（合并后） | 改后 |
|---|---|---|
| Room_ATTIC | `5c6c3a252539086694337942a416e03444d92c38b4044f6684293d2c5f744c22` | `5c6c3a252539086694337942a416e03444d92c38b4044f6684293d2c5f744c22` |
| Room_BATH | `b9bd93fd742d493f56e0f834e5a20bce7c519835a10b7cda1ad5d0059a283a5a` | `b9bd93fd742d493f56e0f834e5a20bce7c519835a10b7cda1ad5d0059a283a5a` |
| Room_BATHG | `ed823034bde8fcaf3fad58b3d0d0f7caa41ddc302d8f0ceff232076c7735da32` | `ed823034bde8fcaf3fad58b3d0d0f7caa41ddc302d8f0ceff232076c7735da32` |
| Room_BFRONT | `5cd851844047e56197371c127a415007db54107898d54d6cc91c441c8dbf5c1d` | `5cd851844047e56197371c127a415007db54107898d54d6cc91c441c8dbf5c1d` |
| Room_BHUT | `1321b01be0ed510e552fe14d3618bf97c6a2be3fb9436c5d3c17f0c7a77d1080` | `1321b01be0ed510e552fe14d3618bf97c6a2be3fb9436c5d3c17f0c7a77d1080` |
| Room_BVEST | `c6480180107299780c5e58068e9245ea11e48743a7e58b6e7cd5d55576c194a3` | `c6480180107299780c5e58068e9245ea11e48743a7e58b6e7cd5d55576c194a3` |
| Room_BYARD | `2894a179ea4f1b0ed12259fbeb9e55564f8f3a1a6547fe3a5270e83959e73ee7` | `2894a179ea4f1b0ed12259fbeb9e55564f8f3a1a6547fe3a5270e83959e73ee7` |
| Room_CLOSET | `e8020e9133afb633749d0311c8fe5249120296b8af9ca3467b2e0488c0fa32f5` | `e8020e9133afb633749d0311c8fe5249120296b8af9ca3467b2e0488c0fa32f5` |
| Room_EAVES | `b6e558e2e71ceb125be6854df85d11a764419fe86503a52c5e981cd16aaded36` | `b6e558e2e71ceb125be6854df85d11a764419fe86503a52c5e981cd16aaded36` |
| Room_FLIP | 未编译 | `539d5ced5dd9ce7eaed777e865f6675da1393fd9bc2e808b6d14d8d6352604a6` |
| Room_GUESTC | `8a3e09f49e3d8191f07ff3dc110250acceeb76bb8d9ecafb245c809bee1f1537` | `8a3e09f49e3d8191f07ff3dc110250acceeb76bb8d9ecafb245c809bee1f1537` |
| Room_GUESTD | `9399e504919c08029148e1d38924476cab369c87c947086d6b0a2cd6f5d2b09d` | `9399e504919c08029148e1d38924476cab369c87c947086d6b0a2cd6f5d2b09d` |
| Room_GUESTE | `76688b3a54b0cad0c879b7ff4f8c9a6454701d52775d6232356dc01618084706` | `76688b3a54b0cad0c879b7ff4f8c9a6454701d52775d6232356dc01618084706` |
| Room_HALL | `bfc87c02ac3e631bb9526de6b5872186e0ac454b61d891425cd6581e0faa5beb` | `bfc87c02ac3e631bb9526de6b5872186e0ac454b61d891425cd6581e0faa5beb` |
| Room_HIDE | `b032bfbd344e7196c8bf4e07d11c415f5ab5a1e3809320319f39eee1f3998baa` | `b032bfbd344e7196c8bf4e07d11c415f5ab5a1e3809320319f39eee1f3998baa` |
| Room_LANE | `24e5fccbed3242085e6fa57e5af46719f0274299ba8c1c5085d8f347bf202ac0` | `24e5fccbed3242085e6fa57e5af46719f0274299ba8c1c5085d8f347bf202ac0` |
| Room_LOFT | `34c8a1b34a51a2271fbd0e3d1416a96d38d01a5e889e2c033b4158433f05787f` | `34c8a1b34a51a2271fbd0e3d1416a96d38d01a5e889e2c033b4158433f05787f` |
| Room_NOMON | `f7a45814258fb8a0281ed5a277a2db3ad42b181371c73783595acc8156627857` | `f7a45814258fb8a0281ed5a277a2db3ad42b181371c73783595acc8156627857` |
| Room_NOOK | `83ac710cb4d97c4d9cfecd802b558d13a48be237a46afd24e70d86933cf0c8db` | `83ac710cb4d97c4d9cfecd802b558d13a48be237a46afd24e70d86933cf0c8db` |
| Room_POND | 未编译 | `934b64f0f9387e6c4ac3ef93b489fa303d5561bdbda1d94eb1b1cd3b14c19ba0` |
| Room_SHED | `f127dd5efca4b5e63024df9914c3ebda931cdc5da310e540b1aba8161c1d5bc6` | `0e0f475ba20ac25bbf1220b6735ec6a79569823fab3d4929fa8505029730b00e` |
| Room_SIDE | `e76ff0a048033741903f90e7f2486e9c1052159d402e3b2bd59bb52f4d3d9b34` | `475c463a1c7a20082baa40996aa1bbc96678ba8f5bec226bd86627206dda4e94` |
| Room_STORE | `7469d68bc2237d5faf855d05a5ff40d57225d5c36a4f4021d2e6e38b8960e41e` | `7469d68bc2237d5faf855d05a5ff40d57225d5c36a4f4021d2e6e38b8960e41e` |
| Room_STOREF | `849c31d90f13dac13b09921204d28c393d9b1ff4357682edf9e2742736dfdb44` | `849c31d90f13dac13b09921204d28c393d9b1ff4357682edf9e2742736dfdb44` |
| Room_STOREIN | `b59fe75716fca3ae12e76b47e1be31e912097b3254b8b8b27c8bf5637f20afb4` | `b59fe75716fca3ae12e76b47e1be31e912097b3254b8b8b27c8bf5637f20afb4` |
| Room_STOREK | `826463e3a1fffde5c05e87b94d5bfe1b8e2b7209135dcaa4cd273f368f307c44` | `826463e3a1fffde5c05e87b94d5bfe1b8e2b7209135dcaa4cd273f368f307c44` |
| Room_SVC | `044508aff92b2ef1e8a33de3d8fd88227b84a1c16fa2b657397f9550a4be68d2` | `044508aff92b2ef1e8a33de3d8fd88227b84a1c16fa2b657397f9550a4be68d2` |
| Room_UP | `a84e5895e60ae7378cf0fb2d01f25c3e15bb50c5d717ee3d50a9553f9d2fa8dd` | `a84e5895e60ae7378cf0fb2d01f25c3e15bb50c5d717ee3d50a9553f9d2fa8dd` |
| Room_UPPER | `e73cd8f874346f513e9ec29e913ce2dfd48c6af0838ed8d19d792b953846a1af` | `e73cd8f874346f513e9ec29e913ce2dfd48c6af0838ed8d19d792b953846a1af` |

### 最终技术验收

- Blender 资产 QA：17 个不同资产（20 次 FBX 回读，含试件重验），0 错误。本章分色陈设接收烘焙光；挂墙、放在木架或嵌地的件按实际支撑理解通用原点警告。单件最高 2,384 三角，单房最高 12,416 陈设三角。
- `python3 Tools/art_check.py --staged` 通过：215 个摆位、254 个文件。
- `LevelSceneFingerprint`：91 场景、13,280 条 `Collision/` 原样，其中第 6 章 940 条；`collision.diff` 为空。Unity 生成无已编译资产过期。
- `compile_level.sh` 检查 29 间全部 FRESH；除目标 4 间，其余 25 间哈希和资产不变。
- `Tools/verify.sh auto`：EditMode 4,486 项，4,486 通过 / 0 失败 / 0 跳过；PlayMode 426 项，376 通过 / 0 失败 / 50 跳过，退出 4。
- 退出 4 为已知范围审计将辅助机器人误列成测试类；照 brief 用 `FILTER='LevelC6SnowInnPlayTests|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only`，退出 0：119 项，118 通过 / 0 失败 / 1 跳过。
- `PlayerCamera_PondWaterAndFloat`：1/1 通过，确认实际玩家镜头有水面且 B 满时浮台升起。
- 证据在 `Logs/c6-04b/`，固定、姿态、实机截图在 `Screenshots/art_shots/c6_04b/`。
- C6 主线从傍晚到清晨、走完后山实机机器人 `MainSolution_DuskNightDawn_WalkDown` 通过。
