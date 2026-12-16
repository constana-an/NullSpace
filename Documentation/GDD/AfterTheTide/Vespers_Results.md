# 《退潮之后》教堂后巷两跨 · 2026-12-15

[10 组同机位对照](../../../Builds/C9Vespers/index.html)　·　[18 秒往返录像](../../../Builds/C9Vespers/compare.mp4)　·　[全章计划](Art_Plan.md)

| 入口改前 | 入口改后 |
|---|---|
| ![改前](../../../Builds/C9Vespers/before/01.png) | ![改后](../../../Builds/C9Vespers/after/01.png) |

右侧壁灯照到门檐与拱柱。抬头能看见分块的券石、拱顶花砖、吊灯和红边床单。路中央的磨痕会随视角反光，石缝和两侧保留暗面。第二道拱脚的两盏灯给出前进方向，透过拱还能看见粉色的天。

**最容易看出差距的位置在[第二道拱外](../../../Builds/C9Vespers/index.html#8)。** 按计划保留第三跨作参照，石板和旧路在这里有明显的明暗分界。下一段先把铺地和栏顶接到上坡，逐步收掉灯光，再继续做远处立面。

## 怎么看灯光

- [原模型试光](../../../Builds/C9Vespers/probe.png)保留原几何、贴图和表面参数，在新灯位试加暖光并压低环境光。此图为单独补拍，未使用新拱和门窗的遮挡贴图。关闭试光后，入口截图与改前 PNG 完全一致。
- [遮住新灯罩](../../../Builds/C9Vespers/after/covered.png)后，看门檐、拱柱和栏顶能否判断灯在哪一侧。[关闭局部补光](../../../Builds/C9Vespers/after/lampsOff.png)则只留灯罩和窗户的亮色，方便看局部灯光照到了哪些地方。
- [圣殿开场](../../../Builds/C9Vespers/street.png)沿用封版图，供比较画面层次。圣殿与后巷的构建及分辨率不同。

## 工程改动

[第九章场景](../../../Assets/ATTReview/P12/Level_C9_AfterTheTide.unity)在 Saltwind 下增加一个 Vespers | Church lane 子物体，含 MeshFilter 和 MeshRenderer。原有 67 个渲染器关闭，保留原物件、碰撞和通行逻辑。拱中心位于世界坐标 z = 131 和 123。灯位和遮挡跟随这套模型，改灯位时须同步修改生成器和着色器。

- [生成器](../../../Tools/C9Vespers/lane.cpp)生成 103,076 个三角形。[烘焙工具](../../../Tools/C9Vespers/bake.h)把环境遮蔽和三处灯光的可见度写入一张 2048 × 2048 贴图。[导入器](../../../Assets/ATTReview/Editor/VespersImporter.cs)从 Arcade.vespers 读取网格和贴图。[着色器](../../../Assets/ATTReview/P12/Vespers/Vespers.shader)处理天光、局部光、表面反光和布面摆动。
- 场景已绑定。需重建时在 macOS 工程根目录运行 `sh Tools/C9Vespers/make.sh`，默认采样 48 次。Unity 会自动重导入。重新生成旧场景后，可用 [ATT/P12/Install church lane](../../../Assets/ATTReview/Editor/VespersBuild.cs) 恢复绑定。临时拍摄脚本和试光开关只在审片副本中使用。

## 实机核对范围

Unity 6000.3.28f1，Apple M3，Metal，Mac 独立审片包。改前取自开工时的工作区，包含此前未提交的返修。前后均用游戏相机、高画质、66° 垂直视场角，静帧 1920 × 1080，时刻固定为 5.3 秒。录像左右各 1280 × 720，以相同脚本沿中线前进 16 米，转身贴栏返回，24 帧每秒，无声。画面未做后期调色。

- [主线和带支路路线](../../../Builds/C9Vespers/checks/after.log)均由脚本跑到终点。False 和 True 对应是否走支路，两次均记录 PASS。[定向 EditMode 测试](../../../Builds/C9Vespers/checks/Tests.xml)通过 77 项，覆盖 TideCampaign、ChaptersData、LevelFlowData、BuildScript。
- [短时采样](../../../Builds/C9Vespers/checks/timing.csv)每轮预热 60 帧再取 300 帧。三轮帧时中位数分别为 4.88、4.80、4.41 ms，P95 为 7.42、7.30、6.42 ms。只测了相机离屏渲染时的帧间隔。尚未做三轮各 60 秒的窗口性能验收、真人试玩或全工程回归。
