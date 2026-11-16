# 第 4 章「止于至善」（教学楼）— 阶段 4 交接（2026-11-15）

写给接手的会话。上一个 lead 会话到此为止；所有子代理已关闭，没有 Unity / Blender 在跑，`Logs/.verify.lock` 不存在。全部提交都在本地 `main`，**没有推送**（用户说 "push" 才推）。

## 1. 现在在哪

五个阶段：1 概念 ✔ → 2 系统 ✔ → 3 关卡详细设计 ✔（用户 2026-11-15 "全部接受"）→ **4 画面（进行中，试点第三轮刚给用户看过）** → 5 机器人测试 + 自动通关 + 接入章节表 + 构建。每个阶段结束要等用户确认。

阶段 4 的分步（契约 §4）：P1 试点 ← **在这里** → P2 铺开 41 间房 → P3 玩法物件外观 → P4 立面与远景 → P5 帧时与体积测量。

## 2. 必读（按这个顺序）

1. `CLAUDE.md`（项目规则、命令、坑）。
2. `Documentation/ArtBible/Chapter4_School_Direction.md`：画面方向 + 管线契约 + 文件归属 + 用户决定记录。
3. `Documentation/GDD/c4/Level_C4_School_v0.3.md`：关卡定稿；§10 = 阶段 5 待验清单，§11 = 美术要读得出的东西。
4. `Documentation/GDD/c4/Furniture_v0.1.md`（+ 同名 `.json` 清单）：家具词汇、各教室黑板墙 / 标语、踩家具的高度论证、阶段 5 机器人清单 9 项。
5. 图：概念 `Screenshots/c3_school/school_sheet.jpg`；最新引擎内截图 `Screenshots/c4_school/p1c/`（`compare.jpg` 是并排对比）；楼层色样张 `Screenshots/c4_school/p1/floor_colours.jpg`。Screenshots 不入库，只在本机。

## 3. 用户对最新一轮（p1c）的反馈 — 下一步就做这些

用户原话：「1. 太暗了。2. 有点太粗糙了（用 blender 精细建模行不行）同时你提到的问题也都认可，需要处理。」

| # | 问题 | 说明 |
|---|---|---|
| 1 | **太暗** | 整体偏暗偏灰（303 像阴天傍晚），水磨石从浅灰白变成深灰褐。P1 太亮太平，P1b 压过头了。目标是概念图的下午阳光：光斑最亮，但白墙和地面是亮的。现参数：烘焙太阳 9 W/m²、天空 0.45、灯管不参与烘焙；着色器曝光 1.6 + 滤镜曲线，饱和度 0.85。 |
| 2 | **太粗糙 → 用 Blender 精细建模** | 现在所有东西都是 `sfurniture.py` / `sgeom.py` 里用代码拼的盒子：课桌是实心盒、凳子是方块、钟的边是 16 个小方块、树是叠起来的盒子。用户要求精细建模：倒角、桌腿和桌斗、凳腿、讲桌、实验台水槽龙头、柜门把手、钢窗的窗扇 / 把手 / 窗台、灯具、黑板框和粉笔槽、门扇等。仍然由 bpy 脚本无界面生成（项目约定），可以用倒角 / 细分 / 曲线等修改器；注意外观要留在碰撞盒内（编译器会检查，超出 5 mm 报错）、3 m 以下可触摸凸出 ≤ 3 cm 的规则、以及三角面数（现在带家具的教室约 2.5 万面 / 间，帧时还没量）。 |
| 3 | 课桌颜色太深 | 现在红褐色；概念图是浅蜂蜜色木头。 |
| 4 | 502 的标语没挂上 | 「好好学习 天天向上」：后墙有门洞和机关，清单里 `backWall` 为空，也没有够宽的墙段放牌子。要么加放置规则（如侧墙横幅），要么改清单（改清单要重跑 `gen_c4_school.py`）。 |
| 5 | 前黑板粉笔字太小 | 字高 11 cm，后排只看得到白痕；概念图有两行大标题。 |
| 6 | 圆钟粗糙 | 并入第 2 项。 |
| 7 | 远景粗 | 北楼太白太平、没有蓝绿玻璃带和条形面砖的密度；树是方块；从五楼看不到天井地面和操场；天空是平的渐变。（P4，但试点里也要像样） |
| 8 | 玩法物件还是灰盒外观 | 红框门（灰色实心膜）、普通门框（藏青）、折痕板、剪口、门牌（藏青牌）、光柱、箱子。P3。概念图：普通门是棕色木门，红门是关着的漆面门扇，门牌是白底红头。 |
| 9 | 没有绿色「安全出口」灯箱 | 数据里的标牌仍是灰盒 TextMesh。P3。 |

用户更早的要求（仍然有效）：
- 「还是不像学校」→ 桌椅、讲台、黑板、中国式标语和建筑同样重要（已做第一版）。可以再加窗帘、粉笔盒、课程表、地图、卫生角这类小物，但**不能做出像玩法的装饰**。
- 墙裙色 A 套：1F `#7E9AAE`、2F `#C9A66B`、3F `#8FA87A`、4F `#B98378`、5F `#5F9E80`。
- 校训 = **止於至善**，用东南大学版集王羲之字（`LocalFonts/SEU_Motto/motto_horizontal.svg` 的路径直接转网格，不带校徽校名）。**第 4 章标题 = 止于至善**（接入章节表时用，阶段 5）。
- 学校是高中（用户举的例子是高考标语）：一二楼高一、三楼高二、五楼高三，四楼实验室。
- 部分房间要看得到室外 / 开放式外廊，最终目的是看起来像学校楼。
- 给用户看的图必须是引擎内截图；用**逐项差异**验收，不用百分比。

## 4. 已有的东西

**关卡数据**（稳定在 `f119481`）：41 间房、6 区、182 件家具（普通方块，种类写在 id 前缀 `<Look>_<房间>_<朝向><序号>`：SchoolDesk / SchoolPodium / SchoolLectern / LabBench / SchoolCabinet / DeskStack；`LevelLayout.cs` 没动）。各区证明不变（A 9、B 12、E 8、C 4、D 每层 3，0 条死路）。`Level_C4_School.json` 和 `Furniture_v0.1.json` 都是 `Tools/LevelSolver/gen_c4_school.py` 的输出（`--check` 比对）。**改关卡数据后全部编译房间过期，要重编。**

**管线**（`a5fa967`）：
- `Tools/Blender/school/`：`compile_school_room.py`（壳、墙裙、窗、家具、文字、Cycles 烘焙）、`compile_school_exterior.py`、`sgeom.py`、`slayout.py`（自有的关卡 JSON 解析，支持 33.5 m 长房间）、`spalette.py`、`sfurniture.py`、`shash.py`（无 bpy 的哈希，与 C# 对拍）、`font_instances.py`、`gen_textures.py`（程序贴图 + 测试）、`compile_level.sh <levelId> [roomId…]`、`capture.sh`、`compare_sheet.py`、`preview_room.py`。
- Unity：`Scripts/Editor/SchoolLevelStyle.cs`（`School_v1` = 灰盒装饰 + 编译壳；选灰盒做基础是因为只有它画全了这一关的所有玩法部件）、`SchoolCapture.cs`、`Art/Shaders/SHD_School_Compiled.shader`、`Tests/EditMode/SchoolStyleTests.cs`（9 项）、`LevelStyleResolver.cs` 和 `LevelPresentationBuilder.Create` 各加一行、`Data/Styles/LevelStyles.json` 加一行。
- 资产（`9b90eaa`）：`Art/CompiledSchool/Level_C4_School/` 已编 **9 间**：303、304、501、502、503、G5、N3G、N301、N302 + Exterior，共 21 MB；`Art/Textures/School/` 6 MB。其余 32 间还是灰盒外观。
- 哈希 = 关卡 JSON + roomId + 风格版本 + 编译脚本 + 家具清单内容；字体 / SVG 文件不进哈希（文字内容进）。
- 文字：字形网格化后走不烘焙的贴花层。两个已修的坑：Noto 可变字体轮廓重叠 → 必须按非零规则填充；每个字各占一个不到一纹素的光照图岛 → 烘出来是黑的。
- 编译时间（4096 采样）：教室 40–150 s，外廊约 190 s，9 间 + 远景约 15 分钟；全部 41 间估计 1 小时左右。

**本机才有、不入库的东西**（`.gitignore` 已含 `/LocalFonts/`，登记在 `Documentation/ThirdPartyLicenses/README.md`）：
- `LocalFonts/NotoSansSC/NotoSansSC-wght.ttf`（上游完整字体，OFL；`instances/` 是脚本生成的 Regular / Bold）。
- `LocalFonts/SEU_Motto/motto_horizontal.svg`（无明示许可；用户知悉风险后决定原样使用）。
- 缺这些文件时编译器报错；已编译的字形网格入库，所以生成和构建不需要它们。

## 5. 验证状态

- `a5fa967` + `9b90eaa`：`Tools/verify.sh`（生成 + EditMode）3407/3407；求解器测试 232 通过。
- P1 时做过场景指纹：其余 46 个关卡逐字节不变，教学楼 1522 行 `Collision/` 不变。P1b / P1c 没有重跑指纹（只动了 School_v1 的代码）。家具提交后教学楼的碰撞当然变了（多 182 个方块）。
- **没做**：PlayMode（任何一次）、构建、体积增量、帧时。家具改了关卡数据但没有 Unity 机器人验证（阶段 5）。
- 已知与本章无关的 PlayMode 失败：`Level06PlayTests` ×2、`LevelC2A1PlayTests` 1、`LevelC2A2PlayTests` 1、偶发 `LevelC2C1PlayTests`、Issue #41。

## 6. 规则（用户原话，照做）

- 同一工作区里可能有别的会话。git add 只写明确的路径，不用 -A，不用 stash，不用 reset；不碰别人没提交的文件（现有：`Assets/_Project/Art/Baked/Level_C2_*`、`Tools/Blender/c3_school_concept.py`）。
- 只在本地提交。用户说 "push" 才推送。
- 测试按 CLAUDE.md 的分级来，Unity 一律走 `Tools/verify.sh`（带锁）。Blender 调用要套共享锁和超时：
  `lockf -k /private/tmp/claude-501/-Users-shijiean-Dev-NullSpace/ec6a3163-28a5-41f0-9022-fc5073cfe0f2/scratchpad/blender.lock perl -e 'alarm 3600; exec @ARGV' /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P <脚本> -- <参数>`
- 不改系统设置（不静音、不 pmset、不 caffeinate）。下载任何资产之前先问用户。
- 改共享运行时代码（PlayerMotor、穿门、RoomGraph、关卡流程、生成器）要跑全量测试。
- 子代理按需开；做完及时关掉。用户说「暂停测试」就立刻停掉所有 Unity。
- 第 3 章的画面和关卡是定稿，不动（`Tools/Blender/comic/**`、`hero/**`、`Comic*.cs` 只读）。
- 用中文回复用户。用户的邮箱等私人信息不发给外部服务。

**外部代理 agy（Antigravity / Gemini）试用结论**：`gemini-3.8-flash-high` 适合规格写死、有测试可判对错的独立脚本和数据活（它写了 `gen_textures.py`）；不适合画面判断（自己看不出木纹像瓦楞纸）和要跑 Unity 的活。无头模式下任何没放行的命令或读工作树外的文件都会直接终止整轮：放行清单给宽（python、git 子命令、ls、mkdir、wc、cat、head、tail、grep），输出放在它自己的工作树内。

## 7. 遗留的小事

- `git worktree list` 里还有旧的代理工作树（`.claude/worktrees/agent-*`、`../NullSpace-agy-*`、`../NullSpace-exh`），不是本轮建的或已用完；没清理，要清先确认没有别的会话在用。
- 课桌碰撞是一整块 0.75 m 高的平顶，人站到凳子一侧会悬空 0.3 m。拆成桌 / 凳两块要多约 150 个碰撞体；当时决定先不拆。**精细建模后如果外形和碰撞盒差得明显，这一条要重新考虑**（改碰撞 = 改关卡数据 = 重跑证明和 `test_c4_furniture.py`）。
- 时间预算约 13–15 分钟，在 15–20 的下沿；用户同意阶段 5 实测后再定是否加内容。
- 连廊与北楼之间 0.5 m 缝：用户同意画成门斗 / 伸缩缝（还没画）。
- `CLAUDE.md` 的"当前状态"还停在阶段 3 结束；到下一个里程碑时覆盖重写。

## 8. 试点第四轮（P1d，2026-11-16）— 等用户确认

针对 §3 第 1–6 项，做在 303 / 304 / 501 / 502 / 503 / G5 / N3G / N301 / N302 九间和远景上。截图 `Screenshots/c4_school/p1d/`（`compare.jpg`、`sheet_grid_3x6.jpg`）。

- **精细建模**：新增 `Tools/Blender/school/smodels.py`（倒角盒、圆杆、弯管、车削、带洞台面、树冠）。课桌（桌面、桌斗带中隔板、方钢管腿、脚垫、横档）、四腿方凳、讲台（地板条 + 圆角踏沿）、讲桌（框板正面、抽屉拉手、粉笔盒、板擦）、实验台（下沉水槽、鹅颈龙头、柜门拉手）、柜子（框门、搁板、车削瓶罐）、钢窗（外框、中梃、亮子、每樘窗扇、合页、把手、室内窗台）、灯具（灯盘、反光翼、双管、吊杆、吸顶盘）、黑板（铝框、粉笔槽、粉笔、板擦）、圆钟（车削边、刻度、指针）、树（树干、分枝、团状树冠）。全部画在碰撞盒内（编译器检查）。
- **细部光照改成逐顶点烘焙**：精细零件比光照图纹素小，放进图集会烘黑。`props` / `furniture` 两个缓冲的面改为模式 4（顶点光：R、G 在 UV1，B 在 UV3.x），墙地顶和黑板面仍走光照图。规则：零件相接不相交（埋进别的零件的顶点会烘黑），大平面要切格。着色器 `SHD_School_Compiled` 加模式 4；导入器开了 `weldVertices`（版本 2）。
- **亮度**：烘焙太阳 11、天空 2.6（颜色调浅）、灯管开 8 W；着色器曝光 1.9，远景 0.6。
- **其余**：课桌贴图改浅蜂蜜色；前黑板字高 13–19 cm；502 的标语挂到 2.6 m 以上的空墙（`banner`）；磨砂窗改成自发亮；远景楼加屋顶女儿墙、楼梯间、水箱、层线；北楼窗改蓝绿玻璃 + 窗框、棕色门；天空 32 环不再有色带。
- **数字**：满配教室 6.5–7.3 万三角面（303：家具 2.9 万、窗灯黑板 1.9 万、文字 2.3 万、壳 0.1 万），谜题教室约 5 万，N302 8.5 万，外廊 1.2 万，远景 4.1 万；2048 采样每间 50–110 s，外廊 145 s，九间 + 远景约 13 分钟；资产 21 → 35 MB。`Tools/verify.sh`：EditMode 3407/3407，求解器 232。PlayMode、构建、帧时仍未做。
- **没做 / 已知**：外廊和北楼白墙在室外偏曝、偏平；503 展板仍是到顶的棕色方盒；柜子的玻璃门没有玻璃（着色器不透明）；实验台龙头为了留在碰撞盒内低于台面；课桌凳子一侧的碰撞仍是 0.75 m 平顶（见 §7，利弊已报给用户，没改关卡数据）；文字三角面偏多（可降曲线精度）；玩法物件、木门、安全出口灯箱留给 P3。

## 9. 2026-11-16 当天进度（P1e → P2 → P3）— 接手从这里读起

本节是最新状态；与 §1、§3、§5、§8 冲突时以本节为准。

### 9.1 做到哪了

| 步 | 内容 | 提交 | 用户 |
|---|---|---|---|
| 试点 P1d | 精细建模 + 逐顶点烘焙光 + 调亮 | `0a0a453` | 已认可方向（亮度、精细程度） |
| 第 1 步 P1e | 太阳调暖调强、天花板低一档、文字降面 | `b85c436` | 已确认。光斑只落在窗下一窄条（太阳仰角约 55°，是玩法数据），**用户：接受现状**，不为画面另设太阳 |
| 第 2 步 P2 | 41 间房全部编译（含可旋转立方体、侧向重力竖井、无门密封间） | `940e630` | 已看，认可我列的问题，并追加三条（见 9.2） |
| 第 3 步 P3 | 玩法物件外观 + 文字避让 + 503 展板落地 + 立方体去黑板 | `950f821` | **还没确认**，有两个问题等回答（见 9.3） |
| 第 4 步 | 立面与远景 | — | 未开始 |
| 第 5 步 | 构建内帧时与体积测量 | — | 未开始 |

都只在本地，未推送。课桌碰撞盒：用户明确说**不改**（保持 0.75 m 平顶单盒）。

### 9.2 用户在 P2 之后的三条要求及处理

1. **立方体里的黑板去掉** → 已去掉（清单里没有的房间不再自动放黑板）。
2. **有些文字被遮盖、重叠** → `SchoolObjects.ExportLabels`（`capture.sh` 每次都会跑）把所有门牌 / 标牌 / 进度灯的世界包围盒写到 `Tools/Blender/school/labels/<level>.json`，并报互相重叠（现在 0 处）；房间编译器读这个文件，标语、牌匾、竖井灯板避开它们（`R.label_zones`，编译日志 `LABEL HITS` = 还压着的，现在没有）。大厅出口门的门牌自动上移避开进度灯排；503 展板后面那块看不到的门牌不绘制。**labels 文件不进哈希**：改了关卡 JSON 后要先跑一次 `capture.sh` 刷新它，再编译房间。
3. **503 悬空的柜子，删掉或落地挪到另一个角落** → 它是 A 区谜题的展板（`Board_503_Front / _Return`，挡住在 503 里瞄高折痕板的视线，光从下面过；见 `GDD/c4/zones/Zone_A_v0.2.md` §1.3），删或挪要重做 A 区并重跑证明。所以做法是**原位落地**：浅灰绿板面 + 三根钢立柱带底座接地（只有外观，无碰撞，`R.visual_only`）。已如实告诉用户，用户尚未回应是否接受。

### 9.3 等用户回答的问题

1. **门扇滑进墙里是否认可**（`SchoolDoorLeaves`：关着是两扇镶板门，可通行时向两侧滑入墙内后隐藏）。原因：房间墙贴墙，平开会伸进隔壁或立在本房间里没有碰撞。门扇动画只看过静态截图，没在运行中看过。
2. **第 3 步是否确认**，确认后开始第 4 步。

### 9.4 P3 里各物件现在的样子与没做到的

做了：普通门棕木框 + 木门扇；红门红漆框 + 红漆门扇；门牌白底红头（尺寸仍是 1.3 × 0.9 m，试玩定的可读性尺寸）；「安全出口」绿色灯箱白字，其余标牌白底板；折痕板米色纸 + 红折线；剪口墙色板 + 深色虚线；箱子带边条木箱；光柱暖色；立方体安全带 / 分格线改浅灰；没有编译外观的固定物（大厅长椅、花盆、架子、三楼挡板、404 托盘导轨）换了颜色但仍是单色方块。

没做：进度灯排仍是藏青底板；已连通的门洞是一片暖白色膜，看不到对面（第 1、2 章的 `MembraneThroughView` 没接，41 间房的开销没量，建议并到测量那一步评估）；大厅 7.5 m 高墙面是空的；101 几乎是空的（关卡数据如此）。

### 9.5 第 4 步（立面与远景）要做的

北楼和主楼立面的条形面砖与蓝绿玻璃带、天井地面、操场、连廊与北楼之间的伸缩缝、外廊白墙偏曝偏平（`ExteriorExposure` 0.6 / `Exposure` 1.8）。脚本 `Tools/Blender/school/compile_school_exterior.py`。交付：每层外廊往外看的引擎内截图 + 与概念图的逐项差异 + 面数 / 编译时间 / 体积。

### 9.6 数字（P3 后）

- 41 间房合计 137.6 万三角面，远景 4.1 万。满座教室 6.5–7.0 万、实验室 5.5–6.2 万、标本室 N302 8.4 万（最高）、外廊 0.8–1.5 万、大厅 4.7 万、立方体约 0.2 万（去黑板后）、竖井 0.9 万。
- 全量编译（2048 采样，41 间 + 远景）36–40 分钟；`CompiledSchool/Level_C4_School` 99 MB（试点 9 间时 35 MB）。
- 帧时、构建体积：没量。

### 9.7 验证（`950f821`）

`Tools/verify.sh play`：EditMode 3407/3407；PlayMode 473 项，失败 4 项 = CLAUDE.md 记着的已知失败（`Level06PlayTests` 2、`LevelC2A1PlayTests` 1、`LevelC2A2PlayTests` 1，归第 2 章线）；求解器 232 通过。构建、构建内 autoplay 没跑。`Level_C4_School` 没有机器人测试，也没进章节表（阶段 5）。

### 9.8 这一天新增 / 改动的要点

- `Editor/SchoolObjects.cs`（玩法物件外观、标签导出与重叠检查）、`Rendering/SchoolDoorLeaves.cs`（滑动门扇）。`SchoolLevelStyle.Decorate` 末尾调 `SchoolObjects.Apply`。
- `NameplateDecor.StylePlateName`：风格自己的门牌底板叫 `StylePlate`（不叫 `Board`），字用 Navy，`DoorLabelsTests` 的颜色约定才成立。
- 编译器：可旋转房只烘自己的贴面灯板（世界光和太阳关掉），外表面 UNLIT；侧向重力房按自己的重力铺水磨石；无门房间只靠轴标记定位；`compile_level.sh` 不带房间名 = 全部房间。
- 任何脚本改动都会让 41 间房全部过期（回落灰盒外观）→ 重编 36–40 分钟，放后台跑。小改动先用 `--samples 16 --out <临时目录>` 干跑验证。
- 截图机位存在 `Tools/Blender/school/shots/`：`all_rooms.json`（41 间各一张）、`objects.json`（玩法物件近景）、`pilot_light.json`。用法：`Tools/Blender/school/capture.sh -schoolShots <文件> -captureOut Screenshots/c4_school/<目录>`。
- 截图：`Screenshots/c4_school/p1e/before_after.jpg`、`p2/_a.jpg _b.jpg _c.jpg _special.jpg`、`p3/_s0.jpg _s1.jpg _s2.jpg`（不入库）。
