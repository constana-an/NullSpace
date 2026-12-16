# 《退潮之后》高架水渠 · 第二弯至岸塔

[24 组实机对照](../../../Builds/C9Tideworks/index.html)　·　[64 秒并排录像](../../../Builds/C9Tideworks/compare.mp4)　·　[上一批，坡顶至第一弯](Canal_Results.md)

![从上往下依次为第二弯、第三弯、第四弯和接通岸塔。左边改前，右边改后。](../../../Builds/C9Tideworks/overview.jpg)

- 走到[第二弯](../../../Builds/C9Tideworks/index.html#5)，栏墙上的花槽沿着压板向右折。转过弯能看见[礁石与帆船](../../../Builds/C9Tideworks/index.html#9)。东侧山脊往外移，给船和远山之间留出海面。
- 从[第三弯](../../../Builds/C9Tideworks/index.html#11)仰看岸塔，红白塔身加了拱窗和梯底支撑。塔顶灯室换成铜框、玻璃和带肋穹顶，保留原螺旋梯、红门、透镜与光路。
- [第四弯](../../../Builds/C9Tideworks/index.html#18)左侧的铜配重随机关升降，右侧的悬水沿铜边回流。对照[接通前](../../../Builds/C9Tideworks/index.html#21)和[接通后](../../../Builds/C9Tideworks/index.html#23)，原来铺满画面的黄光改成了镂空灯塔，仍能看到远处的白镇和经过门边的花瓣。
- 进入[岸塔灯室](../../../Builds/C9Tideworks/index.html#24)后，回望水渠仍能看见白镇、蓝穹顶和山崖。[向海看](../../../Builds/C9Tideworks/checks/32.png)和[向桥看](../../../Builds/C9Tideworks/checks/33.png)是两个补拍机位。海塔和退潮后的街道留给后续批次。

## 复验

2026-12-15，在 Apple M3 上用 Unity 6000.3.28f1 构建 Mac 独立审片包，Metal 高画质，垂直视场角 66°。[改前](../../../Builds/C9Tideworks/checks/before.log)与[改后](../../../Builds/C9Tideworks/checks/after.log)各拍 24 张 1920 × 1080 原图。录像两侧各为 1280 × 720，每秒 24 帧，无声，未调色。按同一脚本移动相机，每秒前进 3 米，在第 20、40 秒转弯，第 62 秒接通岸塔。[播放器检查](../../../Builds/C9Tideworks/checks/browser.log)覆盖完整回放、切图、滑动对照、放大和窄屏。

主线与支路分别在第 33,064 和 37,040 个模拟步到达结局。支路先绕回起点，再返回第四弯接通岸塔。按游戏轨迹采样 1,200 步，花瓣走完一圈用时约 20 秒，首尾相距约 2 毫米。复查了第二块压板[踩下前](../../../Builds/C9Tideworks/checks/26.png)与[踩下后](../../../Builds/C9Tideworks/checks/27.png)的显示，以及[退潮街道](../../../Builds/C9Tideworks/checks/30.png)的场景恢复。

[场景对比](../../../Builds/C9Tideworks/checks/scene.txt)显示新增 6 个渲染物件，停用 10 个旧渲染器。[几何校验](../../../Builds/C9Tideworks/checks/geometry.txt)确认 851 个物理组件内容哈希一致，网格坐标、法线和光照图范围均通过检查。

[连续切换与重开](../../../Builds/C9Tideworks/checks/retry.log)在未绑定玩家存档的独立包内进行。[接通](../../../Builds/C9Tideworks/checks/40.png)、[断开](../../../Builds/C9Tideworks/checks/41.png)、[再次接通](../../../Builds/C9Tideworks/checks/42.png)时，配重在 20.60 米和 22.40 米之间切换，灯塔标记同步显隐。调用章节重开后，回到 Home，压板计数为零，配重落回低位。

在上批场景的独立回归副本运行 [Tools/verify.sh auto](../../../Builds/C9Tideworks/checks/auto.log)。EditMode 通过 4709 项，含 [3 项第九章战役测试](../../../Builds/C9Tideworks/checks/TideCampaign.txt)。PlayMode 通过 194 项，跳过 49 项，均无失败。未跑全项目慢档，未做真人试玩。

两次 1920 × 1080 离屏采样各跑三轮，每轮预热 60 帧再采 1,200 帧。采样时另有 Unity 任务运行。[首轮记录](../../../Builds/C9Tideworks/checks/timing.csv)中出现一次 935.20 毫秒长帧。[复测](../../../Builds/C9Tideworks/checks/recheck.csv)时同一帧分别为 4.07、3.74、5.18 毫秒，三轮 P95 分别为 20.93、26.60、25.97 毫秒，最长 65.81 毫秒，8 帧超过 50 毫秒。未确定首次长帧的原因，未验证窗口模式稳定 60 帧。

## 重新生成

[第九章场景](../../../Assets/ATTReview/P12/Level_C9_AfterTheTide.unity)已绑定新资源。从上一批场景重建时，在正式工程根目录运行 `sh Tools/C9Riviera/make.sh` 和 `sh Tools/C9Canal/outer.sh`，等待 Unity 导入后执行 [ATT/P12/Install outer canal and shore light](../../../Assets/ATTReview/Editor/TideworksBuild.cs)。[海湾生成源](../../../Tools/C9Riviera/easternInlet.h)和[水渠、岸塔生成源](../../../Tools/C9Canal/tideworks.h)均为本批自建，未引入外部素材。拍摄脚本只在独立副本中运行。
