# 第七章 · 歌剧院视频重建

在 Unity 打开 `Assets/_Project/Scenes/Level_C7_OperaReference.unity` 并按 Play，可用项目现有的第一人称控制器进入剧院。可复用的 Prefab 和 FBX 在 `Assets/_Project/Art/Chapter7/OperaReference/`。

`C7_OperaReference.blend` 按前厅、夹层、池座、包厢、穹顶、舞台和服务空间分区。预览灯光、机位和碰撞体有各自的集合。顶画、舞台月景、绿休息室挂画和墙纸取自获授权的视频画面，已打包到 Blender 文件。其余表面由贴图和几何重建。

## 楼梯转角美术样板

两个楼座入口共用一套红褐大理石、金箔、石膏和石灰岩贴图。柱身的 UV 绕圆周连续展开。门框浅浮雕用法线贴图，光滑度随凹凸变化。柱头叶饰、门框边线、栏杆接头和雕像保留几何。壁灯给斜侧光，Unity 为转角单独烘焙反弹光，两侧各有一个盒体投影反射探针。

运行下方的 Blender 命令时，请按项目要求在 macOS 沙箱外启动 Blender。将生成的三个 FBX、`SceneData.json` 和 `Textures/` 中的贴图放回 `Assets/_Project/Art/Chapter7/OperaReference/`，保留已有的 Unity `.meta` 文件。再运行 `NULL SPACE > Levels > Build C7 Opera Reference`。Unity 会给 `C7_OperaReference_Landings.fbx` 生成光照 UV，并烘焙光照贴图和反射探针。楼梯和门洞的碰撞数据与上一轮一致。

包厢栏板可沿用门框金箔的法线和光滑度通道，改成顺着栏板曲线展开的 UV，保留压线和端头的几何。舞台右幕可沿用分区烘焙和同机位检查的做法。主垂褶用几何，织纹用法线与粗糙度，侧台灯光单独校准。

## 转角雕像与石工精修

原机位一侧的外壁龛使用 `C7_LandingSculpture.blend`。该文件保留形体部件、连成一体的雕像高模、游戏网格和用于检查的侧光。游戏网格有 18,000 个三角面，并使用独立的 UV 和 1536 像素贴图。法线从高模投射，底色和短距离遮蔽直接烘到游戏网格的 UV。卷轴、握姿、袖口和深衣褶保留几何。

`build_reference_opera.py` 从雕像文件读取游戏网格和已打包的贴图。要复现雕像，先在 macOS 沙箱外用 Blender 的 `-b -P build_landing_sculpture.py -- <输出目录>` 生成资产库，将输出的 `C7_LandingSculpture.blend` 放在歌剧院生成脚本旁，再按下文重建场景。主脚本会写出 Unity 用的贴图，无需另从雕像输出目录复制。柱头的翻卷叶尖和柱身的红褐角砾纹随主脚本生成。

## Unity 实机对照

`UnityReview/Comparison.jpg` 的三列依次为视频关键帧、修改前和修改后。三行依次为前厅、包厢和舞台。Unity 两列均使用同一机位、焦距和分辨率，由 Play Mode 的玩家相机在 Metal 和项目的 URP PC 管线下渲染。机位取自对视频构图的估算，参数见 `UnityReview/Cameras.json`。

本轮加了前厅柱脚和铜饰的暖光，校正包厢墙布和壁灯，恢复月景的逐像素自发光，并调整台板、红幕和上方桁架。取自 0:52.2 的红色墙布纹样已记录在 `Reference_Evidence.json`。

## 饰件复拍

`UnityReview/OrnamentPass/Comparison.jpg` 按上一轮的机位复拍。三列依次是原视频、上一轮 Unity 和本轮 Unity。完整截图保存在同一目录。

穹顶彩绘取自 0:32.9 和 0:58.1 可见的人物和外圈金纹。视频外的部分沿穹顶曲面补绘。两层栏板补上卷叶浮雕、深蓝椭圆饰牌和起伏的金边。前厅柱头参考 0:08.2 的近景补了两层叶饰和角部涡卷。舞台右幕参考 2:04.9 和 2:06.1，加了束带、两枚流苏和幕脚的两道金绳。

## REA 多机位校准

`UnityReview/LayoutPass/Comparison.jpg` 从左到右是原视频、上轮 Unity 和本轮 Unity。包厢和舞台沿用 `UnityReview/Cameras.json` 的机位，穹顶新增一张仰视图。

- 0:48.7–1:03.3 的连续镜头确认了后排座席和弧形栏板的关系。本轮重做了后部开口、栏板内面和后排座席，上层挑台比下层收得更短。
- 2:00.7 和 2:01.02 的仰视帧保留了穹顶人物、星图和金纹。按仰视轮廓收圆穹顶，再把人物和彩绘校正到曲面。吊灯遮住的中心和画面上沿缺失的外圈按相邻纹样补齐。
- 2:03.5–2:08.7 的近景确认了舞台侧包厢的挑台、支柱、花纹墙和门的位置关系。本轮补齐侧翼轮廓，并缩窄月景布景。

## 吊灯、舞台和前厅复拍

`UnityReview/FinishPass/Comparison.jpg` 从左到右是原视频、上轮 Unity 和本轮 Unity。前厅、包厢、穹顶和舞台都沿用 `UnityReview/LayoutPass/Cameras.json` 的机位，池座原图也保存在本轮目录。

- 0:32.9、0:58.1 和 2:01.02 对照了吊灯侧面与底面。本轮改成分层水晶篮，补了铜骨、晶棱和烛台。
- 2:03.5–2:08.7 对照了舞台桁架、台沿和灯柜。柜面的亮斑取自 2:04.9 的玻璃画面，前景栏杆遮住的下部玻璃用邻近色补齐。
- 0:00.6 和 0:06.2 对照了前厅拱券。补上拱底进深、分格、齿饰、照亮拱底的暖光和楼梯内侧的烛灯。

## 乐池和后台

从池座左侧通道找到 `ORCHESTRA` 门，经楼梯下到乐池。池底比池座低约 2.13 米，横向通道经过指挥台旁边。乐池可以从同一扇门返回观众区。

从舞台后方的横廊进入 `DRESSING ROOM`。化妆间内门通向 `STAGE CALL` 候场区，从候场区回到横廊，再由 `RIGHT WING` 进入右侧台。门洞保持开放，Unity 用现有玩家控制器走通两条新增路线。

原视频没拍清楚乐池和后台。这些空间参考维也纳国家歌剧院的[观众厅与乐池](https://www.wiener-staatsoper.at/en/architecture/auditorium/)和[后台](https://www.wiener-staatsoper.at/en/architecture/backstage/)，按游戏现有尺度布置。镜面使用带金属反光的材质。

`UnityReview/BackstagePass/Comparison.jpg` 左列是上轮 Unity，右列是本轮。沿用前厅、包厢、穹顶、舞台和池座机位。`NewSpaces.jpg` 展示乐池、入口和后台内部。

## 观众配套空间

从前厅左侧的 `CLOAKROOM / WASHROOM` 拱门进入西侧走廊。右手依次是衣帽间柜台和洗手间，直走经 `SIDE EXIT` 到室外石平台。前厅、包厢层和上层楼座设有座区导视。

衣帽间有编号寄存格、衣架和柜台。洗手间有洗手台和两个隔间。衣帽间的位置参考[维也纳国家歌剧院楼层图](https://www.wiener-staatsoper.at/en/building-plan/)，平面和尺寸按本地图的前厅与楼梯布置。

`UnityReview/PublicAmenitiesPass/NewSpaces.jpg` 展示前厅入口、走廊、衣帽间、洗手间、侧门和室外平台。同目录保存了五张原机位复拍，`FoyerComparison.jpg` 为前厅修改前后对照。

## 美术完善与复拍

1. 西侧立面补上石墙、拱窗、窗楣和檐口。从西侧出口经三阶石梯下到侧院，院内有石围墙、花钵和铁门。
2. 舞台月景的背面加了木骨架、斜撑和固定件。两侧新增备用景片、配重导轨、滑轮和检修走道。高处检修走道作为舞台布景。
3. 按 0:00.6 和 0:57.6 校正前厅和包厢的比例。双楼梯加宽并调整内侧灯柱，地面罗盘移向前厅深处，下层包厢栏板加深了向池座挑出的弧线。
4. 乐池换上无扶手乐手椅，增加谱架夹灯和乐器盒。衣帽间补了寄存牌、登记簿和服务铃，化妆间补了镜框金边、分格抽屉和台面道具。

`UnityReview/ArtPolishPass/ArtDetails.jpg` 展示侧院、侧台及三个近看空间。`ProportionsComparison.jpg` 上排是前厅，下排是包厢。三列依次为原视频、上轮 Unity 和本轮 Unity。同目录保留前厅、包厢、舞台、池座和穹顶的原机位复拍及机位参数。

Unity Play Mode 使用项目的 `PlayerMotor` 复走 14 条路线，涵盖前厅双楼梯、两侧包厢、舞台两翼、乐池、后台及西侧配套空间。新增路线从西侧出口下到侧院，再原路返回。检查记录见 `Verification.txt`。

## 前厅、观众厅与侧院精修

前厅双梯的下段朝大厅开口，再转向夹层。弧形踏步、石质梯帮和入口短柱随楼梯重做。下层包厢栏板调整了后段弧线，内侧扶手下增加一圈深色金属压边。

前厅柱身大理石、包厢浮雕和金属线脚分开调了色泽与高光。补在侧面的暖光照出楼梯和栏板的凹凸，舞台右侧灯柜调低了亮度。侧院地面和围墙换了颗粒更细的石纹。隔着铁门能看到石路、灯柱和对街亮窗，街景是从侧院观看的布景。

`UnityReview/ArtFinishPass/ArchitectureComparison.jpg` 按原机位复拍前厅和包厢，三列依次为原视频、上轮 Unity 和本轮 Unity。`LightAndStreetComparison.jpg` 左右对照舞台和侧院，另有一张从院中隔门看街巷的截图。同目录保留完整实机截图和参数。

## 主厅与过渡空间验收

收回池座上方挑台的中央下缘。入场时能看见舞台拱口、红绒垂幔和两层侧包厢。过道铺了带团花和织边的红毯，临近座位补上黄铜号牌。舞台口新增竖琴徽章、拱边雕饰和带金线的弧形幕额。

前厅钟下重新做了青铜格栅和中心山花，补了主门拱底及壁龛石像细节。西侧走廊接上地面镶边和天花分格，绿休息室用镶饰、木线和织物衬托原画，右侧台工作门补了护墙与暖光。

`UnityReview/ArtAcceptancePass/MainSpaces.jpg` 展示前厅、池座和包厢，三列依次为原视频、上轮 Unity 和本轮 Unity。`Transitions.jpg` 左右对照西廊、绿休息室和右侧台入口。同目录保存 17 张 Unity Play Mode 实机图和相机参数。玩家控制器复走了 14 条路线，包括池座、两侧包厢、乐池和侧院。

## 东侧观众用房与景片周转室

从前厅右侧的 `BOX OFFICE / BUFFET` 拱门进入东侧走廊，售票厅、洗手间和幕间酒水厅都从这条走廊进入。售票厅设售票和取票两个窗口，柜台后留工作人员走道。洗手间有两座洗手台和两个隔间。酒水厅有吧台、靠墙长椅和站桌。西侧走廊的衣帽间与洗手间继续使用原入口。

后台横廊新增 `SCENERY STORE`。宽门通向景片架、周转木箱和推车的暂放区。门口和室内通道与舞台同标高。布置参考维也纳国家歌剧院的[观众楼层图](https://www.wiener-staatsoper.at/en/building-plan/)与[舞台物流说明](https://www.wiener-staatsoper.at/en/architecture/backstage/)，洗手间的分布参考其[楼层导览](https://www.wiener-staatsoper.at/files/Produktionen/Sonderveranstaltungen/Tag_der_offenen_Tuer/Folder_TdoT_100x210_Stand_2024_EN_Online.pdf#page=2)。

`UnityReview/OperaFacilitiesPass/NewRooms.jpg` 展示四个新房间。同目录还保存东侧走廊和原机位复拍。Unity 使用玩家控制器走通 18 条路线，包括两个东侧洗手间隔间及景片周转室往返后台。

## 包厢前室与上层引座处

走前厅右侧主楼梯上包厢层，穿过拱门后沿侧廊到 `BOX ANTEROOM`。这是几间包厢共用的前室，约 11.5 平方米，有衣帽柜、镜子和长凳。

沿原楼梯上到上层楼座，再沿侧廊走向后端，可以看到面积约 5 平方米的开放引座区。靠墙布置座区示意、窄台和短凳。两处都使用既有楼板，保留楼梯落脚位置和主通道。前室的设置参考维也纳国家歌剧院的[包厢前室](https://www.wiener-staatsoper.at/en/building-plan/)。

`UnityReview/GalleryFacilitiesPass/GallerySpaces.jpg` 展示两处新空间，`BoxAnteroomCorridor.png` 可查看前室入口与包厢层通道。同目录保留原机位复拍。Unity 使用玩家控制器验证了 20 条路线，覆盖两个新空间的进出和原有楼座通道。

## 楼座配套精修

前室补齐胡桃木柜门、分格护墙、拱形铜边镜和地毯织边。挂衣重新做了肩线、袖筒和衣摆褶皱，长凳配了车木腿与红绒包边。

引座凹位以灰绿色衬板托出座区图，引座台加了细桌腿、抽屉和登记簿。座区图按现有上层楼板轮廓绘制，标出舞台、两侧楼梯和当前位置。前室外的门牌与护墙用低位补光照亮，保留侧廊通过宽度。

`UnityReview/GalleryFinishPass/GalleryFinishComparison.jpg` 左列为修改前，右列为同机位复拍。三行依次为前室、引座凹位和包厢侧廊。`GalleryDetails.jpg` 是衣柜和座区图的近照。Unity Play Mode 复走 20 条路线，包括原楼梯和两处楼座配套空间。

## 通道美术验收

包厢层和上层楼座的侧廊加了分格护墙、局部壁布和沿路壁灯。包厢层天花收进楼梯起步处，暖光照到踏步，上楼方向设有座区牌。东侧走廊尽头加了剧目展示框和壁灯，售票厅、洗手间与酒水厅沿用现有入口。

`UnityReview/CirculationFinishPass/CirculationComparison.jpg` 左列是修改前，右列是同机位复拍。上排为包厢侧廊，下排为东侧走廊。`CirculationDetails.jpg` 为上楼入口与东侧走廊尽头实机图。玩家控制器复走 20 条路线，包括两侧上楼楼梯、包厢前室、引座凹位和东侧配套空间。

## 视频依据

| 视频时间 | 校准内容 |
| --- | --- |
| 0:00.6、0:10.8、2:35.4 | 前厅正面、双楼梯回转、深色柱、中心钟、窗扇和地面图案 |
| 0:04.1、0:06.3 | 前厅顶画和天花收边 |
| 0:32.9、0:48.7、0:57.6、1:56.5 | 两层包厢、回转栏板、穹顶、吊灯及池座 |
| 1:44.8 | 绿休息室的挂画、墙纸和沙发 |
| 2:04.9 | 舞台月景、栏杆、幕布收束和侧翼道具 |

`Reference_Evidence.json` 记录抽帧使用的 REA Evidence ID、视频时间和 SHA-256。场景按画面比例估算，再用米制玩家胶囊校准通行。外墙、屋顶、后台横廊和镜头未覆盖的包厢出口按可行路线补齐。图案、雕花和灯光经过近似重建。

从项目根目录运行以下命令可重新生成 Blender 和 FBX。运行 Blender 时遵守项目的沙箱外执行要求。

```sh
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
  -P Tools/Blender/ch7/OperaReference/build_reference_opera.py -- /absolute/output/path \
  Assets/_Project/Art/Chapter7/OperaReference/Textures
```

Unity 用 `NULL SPACE > Levels > Build C7 Opera Reference` 重建场景、材质和 Prefab。场景按项目的 Git 规则作为生成文件保存。本次交付用于地图检视和后续关卡制作。

网格检查通过。报告中的提示来自平盖的多边面、模块接缝的重复顶点、隐藏贴合面和零标高以下的地坪厚度。FBX 导出时已三角化。
