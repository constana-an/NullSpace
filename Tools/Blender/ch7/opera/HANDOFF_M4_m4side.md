# 第七章 M4 幕间支线移交

## 房间

**演员休息室 `Room_GREEN`。** 西门接前厅，门边留灰橄榄壁布和胡桃木护墙，进屋换成后台的石灰砖、灰绿油漆和橡木地板。压低顶棚亮度，用镜台双灯和壁装工作灯分别照亮戏服、节目单托架和沙发旁的茶具。梳妆台留着粉盒和刷子，戏服挂在同一根杆上，茶壶和两只杯子放在低几上。东墙画板退到三排运行时符号后方。镜面用编译材质和房间反射探针。三层节目单托架、一件节目单和通往壁龛的 112 门沿用关卡设置。**16,048 三角面，21 个材质槽，2048 × 2048 图集，40.0 texels/m，曝光 1.00。**

**小壁龛 `Room_ALCOVE`。** 112 门后的 2.50 × 2.70 × 2.80 m 空间做成一人用的临时缝补间。工作灯从侧上方照到线轴、裁布剪和叠放的布料，门口有来自休息室的偏冷反光。石灰砖、灰绿墙裙和橡木地板从休息室延续进来。矮柜托住原有谱页插槽，裁剪用的小搁板靠南侧，手能从矮柜正面够到谱页。**5,312 三角面，13 个材质槽，2048 × 2048 图集，43.0 texels/m，曝光 1.00。**

**旋转景片仓 `Room_CUBE`。** 四个轮流朝下的面共用橡木拼板和齐平的铁接缝。东西端沿 X 轴每转 90° 重复一组贴墙工作灯和捆好的备用景片，灯光随壳转。中央留给海报和轴盘，南门和北侧高门按关卡开洞，高门翻下来就是地面舱口。壳体包围盒收在 8 m 立方体以内。两端共八盏工作灯，灯光在拼板和砖面上分成八处亮区。**11,220 三角面，12 个材质槽，2048 × 2048 图集，39.0 texels/m，曝光 1.00。**

## 看样

- [CUBE 三张灰模构图](../../../../Screenshots/c7_m4_m4side/blockout)
- [九张 Blender 原图和第 5 章并排图](../../../../Screenshots/c7_m4_m4side/blender) · [机位配置](../../../ArtShots/c7_m4_m4side.json)

机位眼高 1.60 m，竖直视野 60°，原图 1600 × 900。对照 −0.5、0、+0.5 EV 后，三间都取 0 EV。原图取重导入的 FBX 和同批 Light.exr，GREEN 与 ALCOVE 的门后反弹面只参与 Blender 烘焙和看样。CUBE 看样含初始、X+ 及三次 X+ 三种姿态，四面站立高度均做了射线检查。Unity 装配时加回门框、门膜、门牌、节目单符号、海报和旋转标记。引擎内三联图和同屏 3M 预算由 lead 验收。

## 自检

- **编译和预算。** Blender 5.2.3 LTS 通过 `compile_level.sh` 使用 Cycles Metal 烘焙。三份 manifest 与 ohash 一致，复跑均为 `FRESH`。三间合计 32,580 三角面，各低于 250,000。[预算和哈希报告](m4side_budget.json)
- **AssetQA。** FBX 重导入后的歌剧院角色检查 ERROR 为 0。通用门禁的浮空项来自定位轴标。UV0 的重叠用于平铺。板底低于原点，重合点和背贴面留在墙板、线脚和封口的接合处。GREEN 的四处镜台脚套和六处托架固定钉埋在支撑件内，ALCOVE 的一枚定位轴标在柜体内。已核对三间房的随机着色和线框。[AssetQA 报告](m4side_asset_qa.json)
- **站立面和洞口。** 按 0.25 m 步距检查 1,516 个站立点，最大偏差 0.013 m，限值 0.03 m。605 条门窗射线全部畅通。CUBE 四个姿态另查 3,906 个站立点，按关卡跳过落在门洞内的点，最大偏差约 0.0016 m。[站立面报告](m4side_walkable.json) · [CUBE 旋转报告](m4side_clearance.json)
- **LightUV。** 三间第二套 UV 的重叠、零面积和越界均为 0，清单缺图为 0。三份线性 HDR EXR 的 RGB 均为有限值。[图集报告](m4side_light_uv.json)
- **玩法净空。** 三间外包围盒均在关卡七个活动件外扩 0.10 m 的扫掠盒之外。GREEN 三处节目单槽和 ALCOVE 的谱页槽四周与上方各留 0.10 m，托架或柜面承托底板。画板前的三排符号、四张海报和两端轴盘的运行时占位与编译网格无交叉。[净空报告](m4side_clearance.json)

## 运行时装配

- GREEN 的 manifest 停用 `Fixture_Settee`、`Fixture_HolderLedge_1`、`Fixture_HolderLedge_2` 和 `Fixture_HolderLedge_3` 的渲染器。保留各碰撞，保留 `ItemSlot_Holder_1` 至 `ItemSlot_Holder_3` 及槽底座、`Programme`、三排符号和 `Socket_GR_P`。
- ALCOVE 的 manifest 停用 `Fixture_AlcoveShelf` 的渲染器，保留碰撞、`ItemSlot_Shelf_A` 及槽底座和 `Page_Door`。
- CUBE 的旧 `Geometry/Lamp` 由 `OperaLevelStyle.Replaced` 停用。保留 `Playbill_AEROSTATO`、`Playbill_IL TRAGHETTO`、`Playbill_NOTTURNO`、`Playbill_L'ACQUEDOTTO`、`Geometry/SafetyBand`、`AxisDisc_Pos` 和 `AxisDisc_Neg`。这些运行时渲染器无需额外停用。

## 素材许可和公共脚本

本轮无外部下载。2K 砖墙和橡木复用 M3 机械线，前厅入口的 2K 壁布复用 M2 池座，胡桃木复用 M1b 已登记的 Wood Table 001。新做的 2K 绒布底色由库内 SalonVelvet 转为中性基底，补了织纹、OpenGL Y+ 法线和 URP 光滑度遮罩，两套布色由材质色调控制。 [项目许可登记](../../../../Documentation/ThirdPartyLicenses/README.md#第七章-m1b-木纹)

无公共脚本请求。
