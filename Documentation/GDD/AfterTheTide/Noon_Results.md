# 《退潮之后》红门之后，回到正午

[18 秒实机对比](../../../Builds/C9Noon/compare.mp4)　·　[24 组同机位原图](../../../Builds/C9Noon/index.html#6)　·　[上一段，塔脚至海床街道](Seabed_Results.md)

![海塔红门、门外看正午、通关落点、桌面。左边改前，右边改后。](../../../Builds/C9Noon/overview.jpg)

## 复看路线

从海床长街走到海塔。在[门环近景](../../../Builds/C9Noon/index.html#3)里，每扇门各有一个铜环。按 E 推门，看[门扇侧面和锁板](../../../Builds/C9Noon/index.html#5)。等门打开后，分别[向左](../../../Builds/C9Noon/index.html#7)和[向右](../../../Builds/C9Noon/index.html#8)移动，比较桌沿、窗框、灯塔和对岸房屋的位置。原版已实时绘制咖啡馆，只把横移量的 26% 传给门内相机。现在按视点与门洞四边的相对位置计算投影，前后移动也会改变透视。

按 W 或再次按 E [回到正午](../../../Builds/C9Noon/index.html#12)。镜头在约 0.61 秒内落回通关视角，亮度随之回落。启用减弱动态效果时跳过这段变化。杯口的热气、窗下瓷砖和桌上投影在[近景](../../../Builds/C9Noon/index.html#16)里更清楚。转向[水墙](../../../Builds/C9Noon/index.html#18)，可以看到水面折射、石阶和落在室内地砖上的水光。

![门环、门外侧移、百叶窗和水墙。](../../../Builds/C9Noon/details.jpg)

## 2026 年 12 月 16 日实机复验

[Unity 6000.3.28f1 独立审片包](../../../Builds/C9Noon/checks/build.log)在 Apple M3 上用 Metal 运行。两版均用游戏相机按同一脚本取景，保留原来的暮色和正午，不另行调色。每组原图为 1920 × 1080。录像两侧各 1280 × 720，每秒 24 帧，无声。第 2 秒开门，第 4 秒左右侧移，第 10 秒调用游戏的进入逻辑，随后由审片相机移近桌面再转向水墙。已[完整回放并检查对照页](../../../Builds/C9Noon/checks/browser.log)。这次没有真人试玩，固定帧数的录像也不能用于判断实际窗口帧率。

[改前](../../../Builds/C9Noon/checks/before.log)和[改后](../../../Builds/C9Noon/checks/after.log)的主线均在第 33,064 步到达结局，绕行均在第 37,040 步到达结局。过门后恢复满潮，重复进入被拒绝，重开回到 Home。改后还核对了中英文提示的位置。杯口投影纵坐标约为 587，两种语言的提示上沿都在 787 附近。原图与录像隐藏了界面。

[场景比对](../../../Builds/C9Noon/checks/scene.txt)记录新增 6 个渲染物件，停用 8 个旧渲染器。[几何检查](../../../Builds/C9Noon/checks/geometry.txt)覆盖网格、法线、烘焙图集边界，851 个物理组件的哈希与改前相同。

在隔离工程中执行 [REGRESSION=tide-door Tools/verify.sh auto](../../../Builds/C9Noon/checks/auto.log)，[重新生成 98 个场景](../../../Builds/C9Noon/checks/generate.txt)。[测试报告](../../../Builds/C9Noon/checks/summary.txt)显示 EditMode 通过 4,715 项，PlayMode 通过 122 项，均无失败。[跳过的 12 项](../../../Builds/C9Noon/checks/skipped.txt)为章节菜单 2 项和第五章结尾 10 项，均属慢档。本次没有跑全项目慢档。

[第九章的四项编辑器用例](../../../Builds/C9Noon/checks/TideCampaign.txt)均通过。新增的[门环用例](../../../Builds/C9Noon/checks/door.txt)在原场景中检测到旧门环还在显示，在交付场景中通过。

## 重建与回归

从海床街道批次重建，在工程根目录运行 `sh Tools/C9Canal/seabed.sh 40 LeafTrim` 和 `sh Tools/C9Canal/noon.sh 48`。Unity 导入后执行 [ATT/P12/Install noon return](../../../Assets/ATTReview/Editor/NoonBuild.cs)。[场景](../../../Assets/ATTReview/P12/Level_C9_AfterTheTide.unity)已绑定资源。新增网格和逐面烘焙都来自[项目内的生成工具](../../../Tools/C9Canal/noon.cpp)，没有引入外部素材。审片脚本仅在隔离副本运行。

门环用例在 [TideCampaignTests](../../../Assets/_Project/Tests/EditMode/TideCampaignTests.cs) 中。仅改动 Assets/ATTReview 下的场景或渲染资源时，可用 `REGRESSION=tide-door Tools/verify.sh auto` 指定此项，复看门环仍需使用上面的近景。
