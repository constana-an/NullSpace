# 第 4 章画面：教学楼（School_v1）— 方向与管线契约

状态：阶段 4 进行中（2026-11-15 起）。关卡数据 `Level_C4_School`（41 间房，定稿 `GDD/c4/Level_C4_School_v0.3.md`，§11 是美术要读得出的东西）。
概念图（用户 2026-11-12："整体挺不错"）：`Screenshots/c3_school/school_sheet.jpg`，脚本 `Tools/Blender/c3_school_concept.py`。

## 1. 目标画面

一栋九十年代到两千年代的中国中小学教学楼，下午的太阳。写实材质 + 烘焙光照，不是连环画，不描边。

- **室内**：水磨石地面（铜条分格）、白灰墙 + 油漆墙裙（1.2 m，上沿一条深色线）、白顶、吊杆日光灯、钢窗（绿漆窗框，细分格）、黑板 + 粉笔槽 + 上方校训红字和圆钟、课桌凳、门上方班级门牌、绿色"安全出口"灯箱。
- **外廊**（G1–G5、N3G、BR3）：一侧是教室的墙（门、盲高窗 = 磨砂气窗），另一侧**无玻璃**：1.1 m 实心栏板 + 压顶 + 方柱，看得见天井、对面的楼、操场、校外。碰撞里那层"玻璃"不画。
- **外立面与远景**：白色条形面砖、蓝绿玻璃、外廊栏板的横线条；天井地面、操场（红跑道绿草）、围墙、行道树、远处居民楼、天空。
- **楼层色**：每层墙裙颜色不同，用来认楼层（先出样张给用户选）。
- **玩法物件必须一眼认出，且全关只有它们用这些信号**：
  - 红框门 = 全关唯一的信号红（校训红字改成深褐红或金色，避免抢）。
  - 玩法光柱 = 唯一的体积光柱。南窗的太阳只在地上留光斑（烘焙），不出光柱。
  - 折痕板、剪口虚线、感光板、压板、箱子、展板、施工围挡：见 v0.3 §11。
- **不做**：能被误认为玩法的装饰（第 3 章评审的教训）；3 m 以下凸出超过 3 cm 的可触摸浮雕（碰撞是平的）。

## 2. 管线（沿用第 3 章 Comic_v2 的架构，换材质和光照）

```
Level_C4_School.json ──► Tools/Blender/school/compile_school_room.py  (每间房一次，套 blender.lock)
                              │  几何：壳、墙裙、窗框、门套、家具、灯具（按房间角色）
                              │  UV0 = 平铺贴图（米制），UV1 = 光照图集
                              │  Cycles 烘焙：太阳 + 天空 + 室内灯 + 间接光 → Light（HDR）
                              ▼
      Assets/_Project/Art/CompiledSchool/<levelId>/<roomId>/{Room.fbx, Light.exr, manifest.json}
      Assets/_Project/Art/CompiledSchool/<levelId>/Exterior/{Exterior.fbx, ...}   (立面 + 远景，一次)
                              ▼
Editor/SchoolLevelStyle.cs（ILevelStyle "School_v1"）：先让基础实时风格装饰全关，再把有新鲜编译资产的房间
换成编译壳（SHD_School_Compiled：贴图 × 顶点色调 × 光照图）。资产缺失 / 哈希过期 → 该房间保持基础风格并警告。
```

约定：

1. **哈希**：manifest 的 hash = 关卡 JSON + roomId + 风格版本 + 编译脚本文本（与 `ComicCompiledRoom.HashOf` 同法）。改了关卡 JSON 要重编。
2. **外观层契约不变**：不加碰撞体（`PresentationContractTests`）；按名字查找的运行时渲染器（膜、门框、安全带等）保持存在；编译壳挂在房间根下面，这样房间剔除（`RoomVisibility`）照常生效。远景不属于任何房间，始终显示。
3. **光照全烘焙**：房间不用实时方向光阴影（顺带解决"房间剔除 × 太阳阴影"的问题）。可动 / 会变的东西（膜、箱子、折痕板、剪口板、光柱、感光板、压板、灯牌、接线）保持实时，用不受光或简单受光的材质。剪开 / 折开后的洞口周围光照略不准，可以接受。
4. **可旋转立方体（Room_LT）**：在立方体空间里烘焙，只用固定在壳上的灯；六面可以相同（用户早先定过"六面相同不是问题"），但要保留能认朝向的东西（阶梯教室：黑板墙、阶梯线条画在墙上、座位不建模或只贴在一面）。两个 0.6 m 光孔和孔框要清楚。
5. **侧向重力竖井（Room_SHAFT）**：按它自己的重力装修（"地面"是西墙），楼层大字按竖井重力贴。
6. **贴图**：程序生成（`Tools/Blender/school/gen_textures.py`，numpy + Pillow，无下载、无第三方许可），放 `Assets/_Project/Art/Textures/School/`。要用下载的素材必须先问用户。
7. **文字**：门牌、标牌、楼层号、黑板标语、黑板报用网格字形（参考 `compile_comic_glyphs.py` 的做法）。字形来源只在本机（`LocalFonts/`，不入库、不进构建，登记在 `ThirdPartyLicenses/README.md`）：标语等 = `LocalFonts/NotoSansSC/NotoSansSC-wght.ttf`（上游完整可变字体，取 Regular / Bold 实例）；**校训「止於至善」= `LocalFonts/SEU_Motto/motto_horizontal.svg`（东南大学版集王羲之字，四个字的路径直接转网格，不带任何校徽校名）**。编译产物（字形网格）入库，所以没有 `LocalFonts/` 的机器仍能生成和构建；源缺失时编译器报错，不静默换字体。
8. **Blender 调用**一律：`lockf -k /private/tmp/claude-501/-Users-shijiean-Dev-NullSpace/ec6a3163-28a5-41f0-9022-fc5073cfe0f2/scratchpad/blender.lock perl -e 'alarm 3600; exec @ARGV' /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P <脚本> -- <参数>`。Unity 一律走 `Tools/verify.sh`（带锁）。
9. **体积**：光照图按每米 ≥ 12 纹素的最小图集；关注 Release 构建体积（现 150.5 MB），每步报增量。
10. **不动第 3 章**：`Tools/Blender/comic/**`、`hero/**`、`Comic*.cs`、第 3 章资产只读；需要的函数复制到 `school/` 或以只读方式 import（import 的脚本要进哈希清单）。

## 3. 文件归属（阶段 4）

| 可写 | 只读 |
|---|---|
| `Tools/Blender/school/**`、`Assets/_Project/Art/CompiledSchool/**`、`Art/Textures/School/**`、`Art/Shaders/SHD_School_*`、`Scripts/Editor/School*.cs`、`Scripts/Rendering/School*.cs`、`Data/Styles/LevelStyles.json`（只加 `Level_C4_School` 一行）、`Editor/LevelStyleResolver.cs`（只登记风格名）、`Tests/EditMode/School*`、本文件、`ArtBible/img/c4/**` | 关卡 JSON 与 `Tools/LevelSolver/**`（要改关卡找 lead）、玩法代码、第 1–3 章的风格与资产 |

## 4. 分步与验收

| 步 | 内容 | 给用户看什么 |
|---|---|---|
| P1 试点 | 编译器 + 风格 + 着色器；三间房：Room_502（教室，含折痕板 / 剪口 / 天窗光孔）、Room_503、Room_G5（外廊）；最小远景（天井、北楼立面、天空） | 引擎内截图 4–6 张 + 与概念图的逐项差异；楼层色样张 |
| P2 铺开 | 41 间房全部编译；各房间角色（教室、实验室、准备室、外廊、前室、竖井、阶梯教室立方体、挡光间、大厅、传达室、连廊、北楼、卫生间门斗） | 沿主解路线的截图一组 |
| P3 玩法物件外观 | 红门、折痕板、剪口、展板、围挡、导轨、箱子、感光板、压板接线、光柱、灯牌与标牌 | 每个物件一张近景 |
| P4 远景与立面 | 完整立面、操场、校外；外廊无玻璃 | 从每层外廊往外看 |
| P5 测量 | Development 构建里用 `RoomCullProbe` / `FrameTimeProbe` 量帧时（原生分辨率、开关剔除对比），构建体积 | 数字表 |

验收用**逐项差异**，不用百分比。给用户看的图必须是引擎内截图（`ComicCapture` / `CompiledRoomCapture` 一类的批处理截图工具）。

## 5. 记录

- 2026-11-15（P1 后）用户：「大致可以，但还是不像学校」→ 教室必须有课桌椅、讲台、黑板、中国式标语（关卡线加家具 `GDD/c4/Furniture_v0.1.md`）；墙裙色 = A 套（1F #7E9AAE、2F #C9A66B、3F #8FA87A、4F #B98378、5F #5F9E80）；校训 = 止于至善，用东南大学版集王羲之字；第 4 章标题 = 止于至善。
- 2026-11-15：阶段 3 验收通过，进入阶段 4。用户同意：连廊与北楼之间 0.5 m 缝画成门斗 / 伸缩缝；构建内帧时在本阶段用真实房间量。
- 2026-11-16（P1d）用户对 P1c：「太暗」「太粗糙，用 Blender 精细建模」→ 精细建模库 `smodels.py`，细部逐顶点烘焙光照（模式 4），亮度重调；详见交接文件 §8。
- 2026-11-16（P3 后）用户：门扇滑进墙里认可；503 展板原位落地接受；第 3 步确认。P4 立面与远景只改远景脚本 + 着色器 `_FacadeLight` + 外廊曝光，房间不重编；详见交接文件 §10。
