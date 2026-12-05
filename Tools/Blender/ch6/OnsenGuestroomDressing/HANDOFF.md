# 雪宿 · 温泉与客房陈设

第三批静态陈设，沿用雪宿的木构、靛蓝、亚麻色和陶瓷釉色。不添加朱红、发光或声音，不与门框、阀门和支线道具使用同一套交互提示。展示地台及榻榻米样板仅用于 Blender 渲染，不随 FBX 导出。

| FBX | 推荐摆放 | 宽 × 高 × 深 (m) | 三角面 |
|---|---|---:|---:|
| `SM_OG_HinokiPrivacyScreen` | 杉木格栅隔屏。浴区与更衣区交界，留开玩家通道。 | 1.42 × 1.60 × 0.42 | 1224 |
| `SM_OG_PoolsideLinenStand` | 三层毛巾架。更衣区或浴池墙边，不挡住阀门。 | 0.90 × 1.06 × 0.44 | 1556 |
| `SM_OG_RinseStationSet` | 冲洗木凳、套碗和刷子。浴池前的冲洗带。 | 0.92 × 0.32 × 0.57 | 1208 |
| `SM_OG_BathAmenityTray` | 三只带盖陶罐和木托盘。更衣柜面或浴区壁龛。 | 0.98 × 0.50 × 0.37 | 1848 |
| `SM_OG_TatamiFuton` | 靛蓝被褥和枕头。榻榻米客房靠墙，远离旋转时必经的面。 | 1.01 × 0.30 × 1.98 | 748 |
| `SM_OG_ChabudaiTeaSet` | 矮茶桌、茶壶和杯。离客房门槛及解谜移动路线留出距离。 | 1.07 × 0.63 × 0.65 | 1664 |
| `SM_OG_TansuLatticeCabinet` | 木格栅收纳柜。客房侧墙，非可开家具。 | 1.37 × 1.14 × 0.60 | 1936 |
| `SM_OG_TokonomaPanel` | 带山纹挂轴和插枝花瓶的床之间陈设。客房背景墙，不做交互。 | 1.31 × 1.82 × 0.46 | 900 |

FBX 和 `Materials.json` 在 `Assets/_Project/Art/Models/Parts/SnowInnOnsenGuestroom/`。每件底面校准至原点，单位为米。各件均为静态装饰，关闭 Generate Colliders；需要阻挡时使用项目已有碰撞。材质用命名纯色槽，无需贴图，做光照烘焙时另生成 UV。陶罐、茶具和木凳组可在 Blender 编辑模式按分离部件选取。

Blender 5.2.3 检查了网格和 FBX 回读后的尺寸、三角面、材质槽；材质预览和线框预览在同目录。未改动关卡、ArtParts 或碰撞，也未做 Unity 内的摆放验收。

重新生成：`/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch6/OnsenGuestroomDressing/build_onsen_guestroom.py`
