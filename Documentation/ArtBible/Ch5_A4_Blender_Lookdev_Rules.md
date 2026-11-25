# 第 5 章 A4：Blender 质感 / 光照 / 质检规则（2026-11-22）

来源：插件 blender-agent-skills 1.3.3 的 `blender-pbr-materials`、`blender-lighting-lookdev`、`blender-asset-qa`，按本项目 Blender **5.2.3**（插件写的是 5.3：不要用 5.3 才有的 Dispersion、`sun_disc` 发光等）和现有 Boullée 管线（`Tools/Blender/ch5/boullee/` 编译 → `Art/CompiledBoullee/` → `SHD_Boullee_Compiled` = 反照率贴图 × 烘焙光照图集）提炼。插件脚本目录：`~/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.3.3/skills/<skill>/scripts/`。

## 1. 材质（pbr-materials）

**反照率 = 无光照的颜色**：贴图里不画阴影 / AO / 高光，这些只进 `_Light` 图集。改了贴图要同步 `_TexMean`。目标值（sRGB 8 位）：

| 材料 | 反照率 | 粗糙度 | 金属度 |
|---|---|---|---|
| 浅石（石灰岩 / 门套 / 踏面） | 195–215，暖 | 0.55–0.75，按块 ±0.1–0.2 起伏 | 0 |
| 中石（立面 / 墙面砌块） | 150–175 | 0.7–0.85 | 0 |
| 暗石（门牌床、坑壁、玄武岩 / 板岩） | 45–70 | 抛光面 0.25–0.4、毛面 0.8 | 0 |
| 青铜 / 黄铜（门牌字、手轮、镜框） | F0 = 黄铜 244,228,173，带铜绿处降到 180–200 | 0.25–0.45，凹处更粗 | 1（铜绿 / 污垢过渡像素取中间值） |
| 铁 / 钢（转轴、铰链） | 196,199,199 | 0.3–0.6 | 1 |

- **金属度只取 0 或 1**；刷漆的金属算电介质。金属的底色亮（≥ 180），永远不暗。
- **质感主要靠粗糙度**：不能整面一个常数。磨损边、手摸处更光，缝里更粗。
- **从程序纹理烘成贴图**：噪声 / Voronoi 斑驳，曲率（Cycles `Pointiness`）和 Bevel 节点法线做边缘磨损，AO 节点做缝里积灰。程序节点进不了引擎，必须烘到贴图集。
- **色彩空间**：底色、自发光用 sRGB；粗糙度、法线、AO、ORM 用 Non-Color。Blender 里在烘焙或导出前设好；Unity 导入器里 `sRGBTexture = false`。贴图边长取 2 的幂；数据图用 PNG，法线不用 JPEG。
- **法线图用 OpenGL（Y+）**，与 Unity 一致。烘焙和导入要用同一切线基（MikkTSpace）和同一三角化。
- **Unity 端**：道具（FBX）用 URP Lit，MetallicSmoothness 贴图 = R 金属度、A 光滑度（= 1 − 粗糙度）。编译壳目前只有底色 × 光照图（`_Sheen` 只作用于地面）：要让浅石、暗石、金属分开，给 `SHD_Boullee_Compiled` 加按贴图 id 的粗糙度 / 镜面项（粗糙度放在底色贴图的 A 通道，取样反射探针 + 主光 GGX），抛光暗石和金属门牌才会有高光。仍是手写 HLSL。
- 一组贴图对应一个材质，避免多一次 draw call。

## 2. 光照与看样（lighting-lookdev）

- **先在中性环境里定材质，再烘焙**：用 `turntable.py -- --objects <门龛部件> --rig studio --backdrop --lens 85`，中灰背景，视图变换 Khronos PBR Neutral。浅石、暗石、金属三种材质要在 2–3 种光照下都站得住，再进烘焙。看样图存 `Screenshots/ch5_art/a4_lookdev/`。
- **室内烘焙**：圆眼 / 天窗处用 Sun（角度 1–2°）+ 洞口 portal 面光（`light.cycles.is_portal = True`），降低烘焙噪点。漫反射反弹 ≥ 4；**深坑用 6–8 次**，让坑的深度渐暗由真实反弹形成，不靠雾层。
- **太阳单位**：AgX 下 3–10 W/m² 比较自然。A3 的 14 能用，但整体亮度要靠曝光统一控制，三间房要一致。
- **影子要接上**：物体接触处必须有接触阴影（门牌在床里、门套与墙、膜在槽口里、坑沿压顶、柱脚）。不能有悬空件，否则烘不出接触阴影。
- **影子桥的半影**：半影宽 ≈ 遮挡体到受影面的距离 × tan(太阳角)。Blender 烘焙里的太阳角、Unity 实时主光的软阴影、`SHD_Boullee_ShadowSurface` 画的桥边，三者用同一个角，并按柱子到坑面的距离算出边缘宽度。这样桥边就是石柱投下的柔和影子，而不是两条等宽的亮线。可走边界改用影子面质感 / 边缘压暗表示，预览用半透明的幽灵影子。
- **看样机位**：环境用 24–35 mm、相机水平；道具近景用 85 mm。最终验收仍以游戏内眼高 1.6 m、默认视野的截图为准。

## 3. 质检门槛（asset-qa，每次改模型都要过）

1. 编译器加一个调试开关，把每间房（和每个道具）在导出前另存一份 `.blend` 到临时目录（用完删掉，不入库），然后运行：
   `Blender -b <room>.blend -P <asset-qa>/scripts/qa_check.py -- --objects <该房间全部部件> --profile game --eps 0.005`
   （大场景 `--eps` 取 0.005；门牌字、铭牌这类小件单独再用 `--eps 0.0005` 查一遍）。
2. **本次重点**：
   - `zfighting`：门牌贴墙、门套贴墙、膜贴门框都容易共面。镶嵌要真的凹进或凸出 ≥ 2–5 mm，或用布尔切出床位。
   - `back_to_back`：盒子贴盒子的隐藏面删掉，否则浪费三角面、烘焙出黑斑。
   - `floating`：镶嵌件必须接触床面。
   - `inside_out_islands` / 法线不一致：穹顶曾经因此整片发黑，导出前重算法线。
   - 未应用的缩放 / 负缩放。
   - 缺 UV / UV 零面积 / UV 重叠（光照图 UV2 不能重叠）。
   - 材质空槽、数据图被标成 sRGB。
3. `errors` 全部修完直到 `"pass": true`；`warnings` 要么修，要么在报告里写明为什么接受。
4. 再用 `review_shots.py -- --objects … --mode random` 和 `--mode wire` 出图，自己看：分离件、拓扑、门龛的剪影。
5. 报告每个物体的三角面数、修了什么、接受了哪些警告。
