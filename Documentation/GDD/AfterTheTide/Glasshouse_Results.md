# 《退潮之后》双塔与退潮

[60 秒实机录像](../../../Builds/C9Glasshouse/compare.mp4)　·　[36 组同机位对照](../../../Builds/C9Glasshouse/index.html)　·　[上一批，第二弯至岸塔](Tideworks_Results.md)

![从上到下依次为岸塔外梯、上行拱廊、海塔透镜和退潮后的海湾。左边改前，右边改后。](../../../Builds/C9Glasshouse/overview.jpg)

## 看哪里

- 从[岸塔外梯](../../../Builds/C9Glasshouse/index.html#4)向下走，铜扶手沿石阶转弯，灯光落在嵌边和立柱上。转到临海面，可以顺着两道[红拱](../../../Builds/C9Glasshouse/index.html#8)找到日轮木门。
- 穿门后沿[海塔栈桥](../../../Builds/C9Glasshouse/index.html#11)走到透镜前。对比[调焦前](../../../Builds/C9Glasshouse/index.html#13)和[调焦后](../../../Builds/C9Glasshouse/index.html#14)，蓝灯从右侧移到中央，与黄灯对齐。回岸塔能看见两束光在[中央浮标](../../../Builds/C9Glasshouse/index.html#17)交会。
- 录像从 00:28 开始退潮。到[第 12 秒](../../../Builds/C9Glasshouse/index.html#29)，缆绳绷直，船停在钟楼前。水面继续下降，逐渐露出雨棚、街边石阶和[防波堤](../../../Builds/C9Glasshouse/index.html#32)。[塔脚出口](../../../Builds/C9Glasshouse/index.html#36)以后的近景街道留到下一批。

## 实机复验

2026-12-15 在 Apple M3 上用 Unity 6000.3.28f1 构建 [Mac 独立审片包](../../../Builds/C9Glasshouse/checks/build.log)，使用 Metal。改前和改后按同一脚本拍摄。每侧原图 1920 × 1080，录像每侧 1280 × 720，每秒 24 帧，无声，未另行调色。第 25、26 组为海上补拍，第 27 至 32 组使用游戏内拉近视角。[播放器检查](../../../Builds/C9Glasshouse/checks/browser.log)覆盖原图切换、滑动对照、放大、窄屏和完整回放。

[改前日志](../../../Builds/C9Glasshouse/checks/before.log)和[改后日志](../../../Builds/C9Glasshouse/checks/after.log)记录水位和船的位置。按每秒 60 步推进，第 720 步水位为 −19.70 米，船高约 −19.67 米。第 1932 步复查时水位为 −32 米，船高保持不变，下塔通道已打开。对照页末帧标为第 32 秒，实际采样于 32.2 秒。

主线和绕行路线分别在第 33,064 步和第 37,040 步到达结局。提前按 G 未触发退潮，暂停 45 步时水位计时不变，恢复[退潮前状态](../../../Builds/C9Glasshouse/checks/40.png)后重新开始回到 Home。审片包未绑定玩家存档。另复查了[岸塔入口](../../../Builds/C9Glasshouse/checks/37.png)、[后巷](../../../Builds/C9Glasshouse/checks/38.png)和[坡顶](../../../Builds/C9Glasshouse/checks/39.png)。

[场景差异](../../../Builds/C9Glasshouse/checks/scene.txt)记录了 26 个新渲染物件和 766 个从启用改为停用的旧渲染器。[几何校验](../../../Builds/C9Glasshouse/checks/geometry.txt)确认改前、改后 851 个物理组件的内容哈希一致。

12 月 15 日至 16 日，在上一批的独立回归副本中运行 [Tools/verify.sh auto](../../../Builds/C9Glasshouse/checks/auto.log)。首次生成场景时包服务要求登录。随后仅在测试副本中使用工程缓存的同版本 Unity Pipeline 0.10.0-exp.1，自动选测扩展到 play。正式工程的包配置未改。

[本轮报告](../../../Builds/C9Glasshouse/checks/summary.txt)中，EditMode 通过 4,710 项，含 [3 项第九章战役用例](../../../Builds/C9Glasshouse/checks/TideCampaign.txt)。PlayMode 通过 950 项，跳过 129 项，两类测试均无失败。另用正式工程更新后的回归清单核对本轮 XML，[16 项必测用例](../../../Builds/C9Glasshouse/checks/required.log)全部通过。耗时审计标出了纪念碑、雪旅馆和学校的 3 个慢用例。未跑全项目慢档，未做真人试玩。

在 1920 × 1080 分辨率下分两次离屏采样，每次三轮。每轮预热 60 帧，随后记录 3,600 帧，覆盖塔顶退潮和沿外梯下行。计时从调用渲染开始，到下一帧协程恢复为止。采样期间另有 Unity 场景生成任务在运行。

[首次采样](../../../Builds/C9Glasshouse/checks/timing.csv)三轮 P95 分别为 11.56、11.71、12.08 毫秒。首轮第 2668 帧耗时 59.80 毫秒。[复测](../../../Builds/C9Glasshouse/checks/recheck.csv)同一帧分别为 11.26、20.57、18.76 毫秒，三轮 P95 为 13.06、24.12、20.33 毫秒。两次合计 21,600 帧，其中 7 帧超过 50 毫秒，最长 101.30 毫秒，未连续出现。原因尚未定位，未验证窗口模式稳定 60 帧。

## 重新生成

[第九章场景](../../../Assets/ATTReview/P12/Level_C9_AfterTheTide.unity)已绑定新资源。要从上一批场景重建，在正式工程根目录运行 `sh Tools/C9Riviera/make.sh 32` 和 `sh Tools/C9Canal/glasshouse.sh 48`。待 Unity 导入后执行 [ATT/P12/Install twin lights](../../../Assets/ATTReview/Editor/GlasshouseBuild.cs)。[双塔和拱廊](../../../Tools/C9Canal/glasshouse.h)、[水下石基和码头](../../../Tools/C9Riviera/soundings.h)均为本批自建，未引入外部素材。拍摄和采样脚本仅在独立副本运行。
