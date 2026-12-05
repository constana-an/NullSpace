# 雪宿 · 露天风吕套件

独立的装饰浴池，不替换现有 A/B 池、水位机关、舱口、倒影或阀门。示例将新石板步道接到上一批 1.80 m 的回廊，并借用了上一批的木凳、松树和岩组。这些参照物、Blender 里的蒸汽与展示地台不在新 FBX 里。

| FBX | 用法 | 宽 × 高 × 深 (m) | 三角面 |
|---|---|---:|---:|
| `SM_RF_BasaltSoakBasin` | 玄武岩泡池壳体。原点在池口中央；池底与池壁是同一封闭网格。 | 3.84 × 0.80 × 2.94 | 1396 |
| `SM_RF_MineralWaterInsert` | 独立水面。与池壳同坐标，面标高 −0.159 m。需要空池时可单独隐藏。 | 2.92 × 0.03 × 2.17 | 140 |
| `SM_RF_SoakInwardSteps` | 入池石阶。原点在上端边线，沿局部 +Y 下行，最低踏步 −0.338 m。 | 0.90 × 0.63 × 0.76 | 424 |
| `SM_RF_PavingBay_180` | 1.80 × 1.80 m 石板步道，可接同节距回廊。 | 1.80 × 0.15 × 1.80 | 384 |
| `SM_RF_DrainCourse_180` | 带木格的浅排水槽，沿 X 拼接；两侧石沿顶面 z=0。 | 1.80 × 0.19 × 0.49 | 468 |
| `SM_RF_SnowBankStraight_180` | 带嵌岩雪堤，每段长 1.80 m。 | 1.80 × 0.62 × 0.86 | 434 |
| `SM_RF_SnowBankCorner_90` | 带嵌岩阳角雪堤；西端接直件，北端直件旋转 90°。 | 1.30 × 0.62 × 1.33 | 598 |
| `SM_RF_WindbreakLattice_180` | 竹格栅挡风墙，石脚和灰泥裙墙，沿 X 按 1.80 m 柱距。 | 1.80 × 1.92 × 0.33 | 1460 |
| `SM_RF_WindbreakJunctionPier` | 挡风墙通用端柱，也可用作转角接柱。 | 0.44 × 1.96 × 0.46 | 352 |
| `SM_RF_WinterBambooPlanter` | 筒形石盆和冬竹，适合步道外侧。 | 1.21 × 1.92 × 0.57 | 2132 |

## Unity 接入

FBX 与命名材质配方在 `Assets/_Project/Art/Models/Parts/SnowInnRotenburoKit/`。保持米制与工程现有 FBX 轴向。铺地和排水槽以步道完成面 z=0 对接。风挡与盆栽以各自脚底为原点，雪堤及浴池可嵌入雪地。请勿用模型直接生成碰撞；回廊、浴池和排水槽是否通行仍由关卡碰撞决定。渲染里的水纹和蒸汽仅是 Blender 效果，在 Unity 用现有水材质和蒸汽粒子，不要让这张装饰水面接管 A/B 池脚本。

`AssemblyAndFit_QA.json` 是示例实例的 Blender 坐标（XYZ，Z 向上）和对接数据。水面与池壳内壁以约 11.7–12.5 mm 覆入石壁，避免水边露缝。直雪堤与 90° 雪堤两侧的接缝轮廓一致。十个 FBX 都用 Blender 5.2.3 回读核对尺寸、网格和材质槽；Unity 内尚未装配试玩。未修改关卡或碰撞。

重新生成：`/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch6/RotenburoModularKit/build_rotenburo.py`
