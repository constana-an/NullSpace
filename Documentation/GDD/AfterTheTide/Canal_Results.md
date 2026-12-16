# 《退潮之后》高架水渠 · 坡顶至第一弯

[24 组同机位对照](../../../Builds/C9Canal/index.html)　·　[36 秒并排录像](../../../Builds/C9Canal/compare.mp4)　·　[上一批坡顶回望](Riviera_Results.md)

| 顺渠看第一弯，改前 | 同一机位，改后 |
|---|---|
| ![原水渠正面](../../../Builds/C9Canal/before/07.png) | ![左侧崖壁和灯钩引向钟楼旁的崖口](../../../Builds/C9Canal/after/07.png) |

从坡顶穿过红拱，跨过白线，沿右手边的水流往前走。第一弯的铜压板在两座山崖之间。踩亮压板后向右转，能看见第二段的灯和对岸的拱券。

- [坡顶到白线](../../../Builds/C9Canal/index.html#3)沿用上坡的石材、灯具和铺法。双红线柱保留了两对红线、柱顶缺口及原位置。白线下方仍能看见从第四弯回来的水。
- [顺渠看](../../../Builds/C9Canal/index.html#7)时，近处崖壁压暗，从左侧露出钟楼和海松。比较了[封闭山形](../../../Builds/C9Canal/checks/closed.png)与[初版崖口](../../../Builds/C9Canal/checks/open.png)，最终把[崖口再放宽](../../../Builds/C9Canal/after/11.png)，让天光落在转弯处。
- [从栏墙看对岸](../../../Builds/C9Canal/index.html#8)，四边共用一套渠身、墩柱和拱券。渠唇内侧留湿痕，外侧是浅色干石。第二至第四弯各自的沿岸陈设、岸塔及回流水带仍待单独细修。
- [第一块压板](../../../Builds/C9Canal/index.html#14)上嵌入铜制罗盘。[踩下前](../../../Builds/C9Canal/checks/26.png)能看到刻纹，[踩下后](../../../Builds/C9Canal/checks/27.png)原机关盖住刻纹并亮起。保留原有路面碰撞、压板判定和花瓣运动脚本。

## 实机与复验

2026-12-15，Unity 6000.3.28f1，Apple M3，Metal，高画质。改前、改后各 24 张 1920 × 1080 独立包截图，垂直视场角 66°，同机位、同一时刻。录像两侧各 1280 × 720，每秒 24 帧，无声。相机按脚本以每秒 3 米前进，第 10 秒到白线，第 30 秒转弯。未做后期调色。[播放器检查](../../../Builds/C9Canal/checks/browser.log)覆盖完整回放、切图、滑动、放大和窄屏布局。

[实机日志](../../../Builds/C9Canal/checks/after.log)记录了主线和支路分别在第 33,064 和 37,040 个模拟步到达结局。第一块压板触发后 tabs 为 1，第一枚锁扣激活。沿游戏花瓣轨迹采样 1,200 步，共 19.99986 秒，终点距起点约 2 毫米。另复查了[后巷](../../../Builds/C9Canal/checks/25.png)、[退潮码头](../../../Builds/C9Canal/checks/30.png)和[旧城咖啡馆](../../../Builds/C9Canal/checks/31.png)。

[场景差异](../../../Builds/C9Canal/checks/scene.txt)包含 33 个新渲染物件，92 个原渲染器由开变关。[物理组件和几何校验](../../../Builds/C9Canal/checks/geometry.txt)中，851 个物理组件的序列化内容哈希一致，网格坐标、法线和光照图范围通过检查。[77 项定向测试](../../../Builds/C9Canal/checks/Tests.xml)通过，涉及第九章战役、章节表、流程及构建。未做真人试玩。

[离屏帧时](../../../Builds/C9Canal/checks/timing.csv)每轮预热 60 帧，再采 1,200 帧。三轮中位数分别为 4.24、4.22、4.28 毫秒，P95 为 8.60、8.00、8.23 毫秒。共 3 帧超过 50 毫秒，最长 132.67 毫秒，没有连续两帧超限。采样期间有其他构建和视频编码任务，未验证窗口模式稳定 60 帧。

## 工程位置

[第九章场景](../../../Assets/ATTReview/P12/Level_C9_AfterTheTide.unity)已绑定。需要重新生成时，在工程根目录依次执行 `sh Tools/C9Riviera/make.sh` 和 `sh Tools/C9Canal/make.sh`。前者生成[海岸与北侧岩壁](../../../Tools/C9Riviera/north.h)，后者烘焙[水渠和入口](../../../Tools/C9Canal/canal.cpp)。若从原始场景重建，先沿用前两批的安装步骤，再执行 [ATT/P12/Install aqueduct](../../../Assets/ATTReview/Editor/CanalBuild.cs)。拍摄、比对脚本只用于独立测试副本。

## 工程自动检查

在独立副本运行 [Tools/verify.sh auto](../../../Builds/C9Canal/checks/auto.log)，退出码为 0。资产检查核对了 404 处摆放，生成器完成 98 个场景。[EditMode](../../../Builds/C9Canal/checks/EditMode.xml) 通过 4,708 项，其中第九章战役测试 3 项。[PlayMode](../../../Builds/C9Canal/checks/PlayMode.xml) 通过 524 项，跳过 78 项，零失败。上述定向测试与此处有重叠，不累加。审计标出第五章 LevelC5MonumentPlayTests 中一项用时 43 秒，超过快档时限。本批未跑全工程慢档。
