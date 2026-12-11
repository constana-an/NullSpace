# 第七章歌剧院 M2b 移交

## 前厅吊灯

双层吊灯移至房间局部 `(2.0, 4.0, 3.7)` m，中轴的正式灯已移除。吊坠底部实测 Y = 4.000 m，吊杆接到 9.90 m 高的顶棚。灯体缩至原来的 73%，最大直径约 2.14 m。两盏烘焙面光随灯移位，暖光落在验票台右侧和地毯边，北墙柱式与暗顶仍有明暗差。

从出生点眼高 1.60 m 向验票台台面发出 9 条射线，均避开吊灯。在 101 门洞中轴、距前厅内墙面 2.00 m 的位置，以同样眼高检查，吊坠和下层灯环都能从门洞看到。这次按编译房间几何检查视线。第二幕画门的实际取景由 lead 装配后复核。

- **编译。** Blender 5.2.3 LTS 用 Cycles Metal 重烘焙。图集 4096 × 4096，密度 30.1 texels/m，曝光 1.00。复跑 `compile_level.sh Level_C7_Opera Room_FOYER` 返回 `FRESH`。[`manifest.json`](../../../../Assets/_Project/Art/CompiledOpera/Level_C7_Opera/Room_FOYER/manifest.json)
- **AssetQA。** 歌剧院角色检查 0 ERROR。通用检查的两条浮空记录来自契约要求的定位轴标。UV0 有重复铺贴，重合顶点和背贴面位于封口与线脚接合处。两片内衬包在石板里，地板板底低于房间原点。[AssetQA](AssetQA_m2b_foyer.json)
- **站立面与洞口。** 0.25 m 步距检查 3,672 个站立点，最大高度差 0.019009 m，低于 0.03 m。1,133 条门窗射线全畅通。[走面与洞口报告](WalkableQA_m2b_foyer.json)
- **LightUV。** 第二 UV 通道的重叠、零面积、越界和缺图均为 0。EXR RGB 像素均为有限值。[LightUV](LightUVQA_m2b_foyer.json)
- **预算。** 62,136 三角面、17 个材质槽，低于 A 档房间上限 600,000。

保留原 ArtShots 四个机位，左图为重拍结果，右图为第五章参照。[入场](../../../../Screenshots/c7_m2b/foyer/foyer_01_arrival_compare.jpg) · [西梯](../../../../Screenshots/c7_m2b/foyer/foyer_02_west_flight_compare.jpg) · [横轴](../../../../Screenshots/c7_m2b/foyer/foyer_03_cross_axis_compare.jpg) · [平台](../../../../Screenshots/c7_m2b/foyer/foyer_04_landing_compare.jpg)

Unity 装配时，lead 只关闭 `C7_Foyer_Chandelier` 下原灰盒吊灯的网格渲染器，让编译件显示正式灯。保留节点和 `C7_Foyer_ChandelierLight` 实时点光。

## 可交互追光灯

造型按 1920 年代剧院追光灯制作。黑漆灯筒后段有 12 片铸铁散热鳍，前端有上下两片遮光板和黄铜压圈，侧面为铆接的无字黄铜铭牌。铸铁叉架与底座合成 `Base`，镜片单独成网格。三个网格共用转轴原点。

[追光灯 FBX 与贴图](../../../../Assets/_Project/Art/Chapter7/OperaKit/m2b) · [正面](../../../../Screenshots/c7_m2b/followspot/01_front.jpg) · [铭牌侧](../../../../Screenshots/c7_m2b/followspot/02_plate.jpg) · [后面](../../../../Screenshots/c7_m2b/followspot/03_rear.jpg) · [叉架侧](../../../../Screenshots/c7_m2b/followspot/04_yoke.jpg)

`Base` 和 `Lamp` 共用一套 2048 × 2048 PBR 贴图。Unity 用 URP Lit 的 Metallic 工作流。`_Base.png` 接 Base Map（sRGB），`_N.png` 接 Normal Map（OpenGL Y+，看样强度 0.5），`_Mask.png` 接 Metallic Map（线性、R 金属度、A 光滑度，Smoothness Source 选 Metallic Alpha，滑条设 1）。镜片由 lead 绑定运行时发光材质。

### 装配

`Room_LOGE13`、`Room_GALLERY` 和 `Room_WINGL` 共用一个 FBX。`Base` 放在 `FollowSpot_<id>` 原点，`Lamp` 和 `Lens` 都放在 `_Head` 原点，各部件局部缩放设为 1。替换旧 `_Base`、`_Lamp`、`_Lens` 渲染器时，以挂载节点为准，局部位置和旋转设为零。旧网格的局部偏移已包含在新网格的顶点坐标中。保留玩法物件、碰撞盒、吊杆和滤片口黄铜框。

### 导出与自检

按 blender-export-pipelines 的 Unity FBX 静态预设导出，单位米。Blender 与独立 Unity 6000.3.28f1 工程分别重导入最终 FBX，确认 Unity 坐标为 +Y 上、灯口朝 +Z。三个网格的局部枢轴都是 `(0, 0, 0)`，缩放均为 `(1, 1, 1)`。下表为 Unity 实测的局部包围盒。

| 网格 | min (X, Y, Z)，m | max (X, Y, Z)，m | 三角面 |
| --- | --- | --- | ---: |
| `Base` | (−0.1455, −0.2495, −0.1385) | (0.1455, −0.0730, 0.1385) | 840 |
| `Lamp` | (−0.1060, −0.1080, −0.2100) | (0.1060, 0.1080, 0.2100) | 4,392 |
| `Lens` | (−0.0798, −0.0798, 0.1990) | (0.0798, 0.0798, 0.2187) | 668 |
| 合计 | | | 5,900 |

三个网格都在原碰撞盒的 ±0.25 m 内。灯头绕 Y 轴旋转的最大水平半径为 0.2272 m。三台追光灯的 9 个预设朝向包含俯仰，旋转后灯头的顶点坐标绝对值最大为 0.2406 m。灯筒和镜片与固定底座、叉架均无交叉，中央轴销按机械接合处理。

Blender 源网格和重导入网格的 AssetQA 均为 0 ERROR。已错开共面的螺钉和底板面，将镜片嵌进镜筒，并为俯仰留出叉架净空。质检唯一警告是底面低于 Z=0，模型原点按运行时接口放在灯头转轴。已看随机着色、线框和四向材质图。Unity 同时确认三张贴图的尺寸与颜色空间，遮罩保留 Alpha，法线纹理保留 Y+。[Blender AssetQA](AssetQA_m2b_followspot.json) · [Unity 导入报告](UnityImport_m2b_followspot.json)

## 许可与公共脚本

本轮无下载。追光灯的模型和三张纹理均为本轮自制。前厅沿用 M2 前厅材质，其中胡桃木沿用已登记的 Wood Table 001（CC0 1.0）。[项目许可登记](../../../../Documentation/ThirdPartyLicenses/README.md#第七章-m1b-木纹)

无公共脚本请求。
