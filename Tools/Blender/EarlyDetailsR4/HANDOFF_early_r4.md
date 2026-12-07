# Early R4 · 布兔与木尺交接

独立 worktree `~/Dev/NullSpace-art-early-r4`，分支 `art/early-details-r4-graybox`，基线 `77d8c0f2`。这里只交 lead 已批准的两件正式模型。石托保留在旧灰盒文件和截图里，不进正式场景或提交。未推送、未合入 main。

| 资产 | 摆放与实机效果 | 预算 |
|---|---|---|
| C3 坐姿布兔 | Two Tickets 的 Room_H 西墙长凳。软体连成一体，保留一长一弯的耳朵、贴合耳里的布面、墨色眼鼻。近看读布偶形体，5.27 m 仍能辨识双耳。不用纹理、红色或发光。 | 1,020/1,200 tris，3 槽，178×152×278 mm |
| C4 木三角尺与直尺 | School 的 Room_501 第一张靠西课桌。真实三角孔、薄板倒角、顺料木纹、边角磨损和无字刻线。玩家走近分得开两把尺，5.26 m 只需看到桌上有一组小物。实机首轮木色过深，修正纹理色彩空间后复拍。 | 108/900 tris，1 槽，241×163×5 mm |

## 自检与限制

1. Blender QA 对最终 .blend / FBX 回读通过。布兔故意按 C3 漫画方向平涂，不接 UV2；该项的纯色提示为允许的章节例外。木尺独立 512² sRGB 颜色图，AO 边缘暗化写进颜色，粗糙度与 AO 数据图为 Non-Color 并随源另存。FBX 不嵌入贴图。木尺 UV2 有 7 个岛，512² 最窄岛距 15.51 px，面积加权密度 p95/p05 1.0375，叠岛面积 0。
2. `python3 Tools/art_check.py --staged` 校验所有暂存引用。
3. `LevelSceneFingerprint.GenerateAndDumpBatch` 对比提交 `77d8c0f2` 对应的 R1 后置基线与 R4 场景，91 关卡、13,383 条 `Collision/` 记录零差异。全场景生成通过；最后仅改侧边 UV，之后又实机生成并复拍。没有重跑完整 EditMode 测试。
4. `Screenshots/art_shots/early_r4_release_verified/` 有四张最终 Unity 三联图，按原场景 → 正式模型 → 第 5 章参考。近景检查长凳和桌板接触；远景遮挡和通路不变。在 R2、R3 用过的两张相似课桌分别在 Room_303、Room_302，与本轮 Room_501 不是同一张桌。
5. 木尺在 Unity 走 base map 和统一反光参数；每像素粗糙度图仅供 Blender 源使用，不声称已重烘关卡光影。全套源脚本与模型在本目录 `Production/`；重新运行 `build_early_r4.py`，再运行 `install_r4.py`（仅本分支）。

无外部资产、无文字网格、无碰撞或玩法改动。未修改 R2/R3。R5 候选与灰盒在独立分支，不在本次提交。
