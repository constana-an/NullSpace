# 雪宿 · 缘侧回廊模块

共九个原创模块，按《Chapter6_SnowInn_Direction》的 1.80 m 柱距、2.40 m 长押和 2.20 m 方门净空制作。Blender 文件的首个场景是六格 L 形拼装示例，每个单件另有独立场景。雪地底台和之前的树、石堆只用于展示，不在本包 FBX 内。

| FBX | 使用方式 | 三角面 |
|---|---|---:|
| `SM_EN_Deck_180` | 1.80 × 1.80 m 木缘侧，完成面 z=0，原点在格子中心。 | 596 |
| `SM_EN_PierPost` | 带石柱脚的杉木柱，原点在柱脚中心（完成面）。可沿两侧以 1.80 m 重复。 | 288 |
| `SM_EN_ShojiBay_180` | 双叶障子面板；按 1.80 m 布置。偏移到木地板后缘，保持通道宽度。 | 1232 |
| `SM_EN_PlasterBay_180` | 石灰泥和木护墙面板。与障子面板共用 2.40 m 长押，可交替使用。 | 880 |
| `SM_EN_Rail_180` | 可重复的回廊栏杆。开口与石阶处留出空位，不把栏杆当成物理碰撞。 | 620 |
| `SM_EN_EavesStraight_180` | 直线屋檐带积雪，1.80 m 轴向节距，外挑方向 −Y。 | 280 |
| `SM_EN_EavesHip90_180` | 90° 阳角斜屋面。西端接未旋转直檐，北端接沿 +Z 旋转 90° 的直檐。不要镜像缩放；要另一边时可复制后应用镜像并重算面法线。 | 476 |
| `SM_EN_PortalTrim_Clear220` | 装饰门框，顶部占两格（3.60 m），框内净空 2.20 × 2.20 m。若包覆现有传送门，请保留原来的门膜和碰撞。它本身不是可重连门。 | 456 |
| `SM_EN_StairApproach_180` | 宽 1.80 m，完成面落差 0.48 m，3×0.16 m 踢面 / 0.30 m 踏步，原点为顶端对接线中点。 | 232 |

## 接入

九件 FBX 与 `Materials.json` 放在 `Assets/_Project/Art/Models/Parts/SnowInnEngawaKit/`。使用项目现有的雪宿 FBX 轴向约定，米制、比例 1。**原点是回廊完成面，不是网格包围盒底面**。视觉模型禁用 Generate Colliders；接入正式场景时仍由关卡生成器配置地面、栏杆、台阶和门洞碰撞。不要手改生成的 .unity 文件。

`AssemblyAndSnap_QA.json` 有 L 形演示的所有实例坐标、转角与接缝检查。坐标是 **Blender XYZ，Z 向上**，不是 Unity 坐标。按照走道轮廓安装，特别注意屋檐内外方向和门框净空。材质槽使用命名纯色，未依赖贴图；如需 lightmap，在 Unity 生成 UV。

全部九件已用 Blender 5.2.3 导出并逐件回读，核对网格、三角面、尺寸、材质槽。转角的木屋面与雪壳两端边线都能与直檐对齐；装饰门框通过 357 条净空抽样射线。尚未在 Unity 放置或试玩；未改现有场景、ArtParts 和碰撞。

重建：`/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch6/EngawaModularKit/build_engawa.py`
