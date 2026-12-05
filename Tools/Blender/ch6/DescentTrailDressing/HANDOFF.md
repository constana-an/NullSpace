# 雪宿 · 后山石阶小道具

一套原创的静态装饰，沿用第六章的冷雪、火山石、杉木和靛蓝。没有朱红、发光材质或交互提示，不和 CONNECT 门框、石灯或支线机关抢识别。展示底台和散落踏石只在 Blender 预览场景中。

| FBX | 建议摆放 | 尺寸（宽 × 高 × 深，米） | 三角面 |
|---|---|---:|---:|
| `SM_TD_DescentCairn` | `Room_LEDGE` 平台外沿，或下山弯外侧 | 0.91 × 0.66 × 0.64 | 384 |
| `SM_TD_CedarWaymarker` | `Room_DESCENT` 末段拐角，正面朝来路，箭头指向续行方向 | 0.69 × 1.31 × 0.37 | 400 |
| `SM_TD_SnowRopeFence` | 山道临空侧，与已有碰撞边界对齐；不要摆到踏面上 | 2.09 × 0.85 × 0.33 | 1136 |

FBX 在 `Assets/_Project/Art/Models/Parts/SnowInnTrailDressing/`，同目录的 `Materials.json` 提供命名材质配方。每件底面原点在地面，用米制。导出沿用 Blender −Y 正面、FBX Y up；摆入现有雪宿样板时用现有道具的导入轴向和 1× 比例。材质纯色，不依赖贴图；如以后使用烘焙光照，另生成光照 UV。关闭 Generate Colliders；绳栏是装饰，不是新增的物理边界。

Blender 5.2.3 已完成材质渲染、线框检查和三个 FBX 的重新导入检查。回读尺寸、三角面数量、材质槽一致；未测到开口边或零面积面。道具内部接合用独立封闭体，并保留有意重叠的隐藏接合面。未改 `ArtParts.json`、现有场景或碰撞；尚未运行 Unity 内的摆放/试玩验收。

重新生成：`/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch6/DescentTrailDressing/build_trail_dressing.py`
