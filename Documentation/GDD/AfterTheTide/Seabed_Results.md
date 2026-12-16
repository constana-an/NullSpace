# 《退潮之后》从塔脚到海床街道

[79 秒实机对比](../../../Builds/C9Seabed/compare.mp4)　·　[42 组同机位原图](../../../Builds/C9Seabed/index.html)　·　[上一批，双塔与退潮](Glasshouse_Results.md)

![海堤、钟楼广场、旧城入口、海塔红门。左边改前，右边改后。](../../../Builds/C9Seabed/overview.jpg)

## 从岸塔走到红门

- 等退潮结束，从[岸塔出口](../../../Builds/C9Seabed/index.html#1)下海堤。五段石阶每段 39 级，踏步两侧镶蓝釉条。到达[第二个平台](../../../Builds/C9Seabed/index.html#5)向左看，能看到钟楼前的悬船。回头能看见[水渠和岸塔](../../../Builds/C9Seabed/index.html#7)。
- 到[钟楼广场](../../../Builds/C9Seabed/index.html#12)后，越过左边的石井看向悬船。街心的铜边罗盘与[第一座拱桥](../../../Builds/C9Seabed/index.html#19)之间留出通路。
- 走到[右侧铺面](../../../Builds/C9Seabed/index.html#20)近看石券、扇形气窗、木门和铜环。留意[缺角窗板](../../../Builds/C9Seabed/index.html#23)和[咖啡馆](../../../Builds/C9Seabed/index.html#25)。石墙、木板、金属保留不同程度的水渍，排水格栅旁留有碎石和海草。[积水](../../../Builds/C9Seabed/index.html#24)反射对面的窗框与灯光。
- 走出[最后一座桥](../../../Builds/C9Seabed/index.html#39)，顺着缓坡走到[海塔底门](../../../Builds/C9Seabed/index.html#42)。外梯在门侧收住。补拍时把门扇分别设为[闭合](../../../Builds/C9Seabed/checks/47.png)、[半开](../../../Builds/C9Seabed/checks/48.png)和[打开](../../../Builds/C9Seabed/checks/49.png)，检查铜饰是否跟随门扇，以及从门外能否看见正午的咖啡馆。

![街心铺地、缺角窗、右侧铺面和第三座桥。](../../../Builds/C9Seabed/details.jpg)

## 复验

2026-12-16，在 Apple M3 上用 Unity 6000.3.28f1 构建 [Mac 独立审片包](../../../Builds/C9Seabed/checks/build.log)。改前和改后各 42 张 1920 × 1080 原图。录像每侧 1280 × 720，每秒 24 帧，无声，未另行调色。改前和改后按同一脚本分段拍摄，沿街方向每秒前进 3.1 米，省略了部分路段。[浏览器检查](../../../Builds/C9Seabed/checks/browser.log)覆盖换图、滑动对照、放大、窄屏和整段回放。

[改前](../../../Builds/C9Seabed/checks/before.log)和[改后](../../../Builds/C9Seabed/checks/after.log)的主线均在第 33,064 步到达结局，绕行均在第 37,040 步到达结局。提前开闸被拒绝，退潮中下行通道保持关闭，暂停 45 步时计时不变，退潮结束后通道开放。重新开始回到 Home，未绑定玩家存档。复看了[退潮中途](../../../Builds/C9Seabed/checks/43.png)、[退潮结束](../../../Builds/C9Seabed/checks/44.png)和[塔脚转弯](../../../Builds/C9Seabed/checks/45.png)。

[场景对比](../../../Builds/C9Seabed/checks/scene.txt)记录了 109 个新增渲染物件，442 个旧渲染器停用。缺角窗板和藤壶沿用原网格，重新布置在铺面外侧。[几何校验](../../../Builds/C9Seabed/checks/geometry.txt)确认 851 个物理组件的内容哈希一致，网格坐标、法线和烘焙贴图范围通过检查。

### 项目回归

在独立副本中核对本批美术资源和生成工具后运行 [Tools/verify.sh auto](../../../Builds/C9Seabed/checks/auto.log)。Unity [重新生成 98 个场景](../../../Builds/C9Seabed/checks/generate.txt)。[本轮测试](../../../Builds/C9Seabed/checks/summary.txt)中，4,714 项 EditMode 全部通过，PlayMode 基础测试通过 104 项，失败 0 项。[另有两项章节菜单测试](../../../Builds/C9Seabed/checks/skipped.txt)属于慢档，本轮跳过，未跑全项目慢档。

[第九章的三项 EditMode 测试](../../../Builds/C9Seabed/checks/TideCampaign.txt)覆盖旧结局存档、花园解锁条件，以及关卡生成和自动游玩时只保留一份第九章场景。街道通行和画面由上面的 Mac 独立包另行验证。

### 沿街帧耗

同一个 Mac 审片包在 Apple M3 上分两次测量，使用 1920 × 1080 离屏渲染，关闭垂直同步。每次沿录像路线跑三轮，每轮预热 60 帧后采 2,370 帧。计时包括移动相机、场景更新、渲染和等到下一帧的时间。测试期间有其他 Unity 任务在运行。

| 采样 | 三轮 P95（毫秒） | 超过 50 毫秒的帧数 | 最长单帧 |
| --- | --- | --- | --- |
| [第一次](../../../Builds/C9Seabed/checks/recheck.csv) · [统计](../../../Builds/C9Seabed/checks/recheck.txt) | 39.19 / 42.59 / 53.00 | 243 / 7,110 | 188.82 毫秒 |
| [复测](../../../Builds/C9Seabed/checks/repeat.csv) · [统计](../../../Builds/C9Seabed/checks/repeat.txt) | 30.11 / 23.93 / 21.20 | 26 / 7,110 | 85.21 毫秒 |

每轮按耗时从小到大排序，取第 2,252 个值作为 P95。复测时系统负载较低，两次都出现了超过 50 毫秒的帧。录像按固定帧数输出，不能用来判断窗口模式能否稳定达到每秒 60 帧。未做真人试玩。

## 重新生成

[第九章场景](../../../Assets/ATTReview/P12/Level_C9_AfterTheTide.unity)已绑定资源。从双塔批次的场景重建时，在正式工程根目录执行 `sh Tools/C9Canal/seabed.sh 40`，等待 Unity 导入，再执行 [ATT/P12/Install exposed street](../../../Assets/ATTReview/Editor/SeabedBuild.cs)。[海堤、铺面与广场](../../../Tools/C9Canal/seabed.h)复用项目的逐面烘焙工具。[潮痕](../../../Assets/ATTReview/P12/Canal/SaltCourse.hlsl)和[铺地](../../../Assets/ATTReview/P12/Canal/Pavement.hlsl)共用沿街坐标。本批未引入外部素材，拍摄脚本仅在独立副本运行。
