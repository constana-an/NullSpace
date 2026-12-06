# 雪宿 · 山道与玄关陈设

第二批原创环境资产。继续用第一批的蓝紫雪、火山石、深杉木和靛蓝。不用朱红或发光色，不会被误读为可重连门、旋转轴或石灯交互。木牌上的山形是装饰图案，不表示当前关卡地图。屈松、岩组可反复摆放；清水钵和柴架都是静态陈设。

| FBX | 建议摆放 | 宽 × 高 × 深 (m) | 三角面 |
|---|---|---:|---:|
| `SM_ITD_TrailMapBoard` | 山门的迎客侧，避开红门和石灯 | 1.35 × 1.80 × 0.56 | 780 |
| `SM_ITD_WindBentPine` | 石阶临坡一侧或山门剪影，避免遮挡回望暖窗 | 1.88 × 2.56 × 1.13 | 996 |
| `SM_ITD_SplitBasaltCluster` | 转弯外侧、低墙端点、冰槽外缘 | 1.50 × 1.01 × 0.91 | 696 |
| `SM_ITD_GenkanBench` | 玄关内靠墙，留开门和推箱通道 | 1.32 × 0.58 × 0.45 | 924 |
| `SM_ITD_CedarFirewoodRack` | 浴栋后檐、储物间外墙 | 1.39 × 1.32 × 0.71 | 1540 |
| `SM_ITD_TsukubaiBasin` | 玄关外檐边角，离开 A/B 池和阀门 | 0.95 × 0.68 × 0.87 | 834 |

模型及材质配方位于 `Assets/_Project/Art/Models/Parts/SnowInnThresholdDressing/`。以米为单位，原点校准到模型底面，跟随雪宿现有 FBX 轴向和材质绑定做法。使用命名的纯色材质槽，不依赖贴图；如需烘焙光照，请在 Unity 导入时生成光照 UV。请勿生成模型碰撞，用现有关卡碰撞。展示底台、踏石和灯光仅位于 Blender 预览场景，不导入关卡。

Blender 5.2.3 网格校验及六件 FBX 回读均通过，详见 `MeshAndFBX_QA.json`。模型保留静态组合件有意相交的隐藏表面。未修改场景、ArtParts 或碰撞；还没有 Unity 内的摆放/试玩验收。

重新生成：`/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch6/InnThresholdDressing/build_threshold_dressing.py`
