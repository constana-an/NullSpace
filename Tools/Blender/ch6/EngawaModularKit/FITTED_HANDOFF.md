# 雪宿回廊 · 第六章实际关卡适配

本轮在原项目的 `ArtParts.json` 登记，走原场景生成器；没有改 `Level_C6_SnowInn.json`、游戏玩法代码、碰撞、门膜或水位。Unity 6.3 验收以同一关卡 JSON 在独立本地副本生成并取景；取景时只展示目标房间，沿用本关的黄昏灯光和后处理，不改运行时可见性。截图在 `Screenshots/ch6_art/engawa_fit_2026-12-04/`。

| 房间 / 碰撞 | 长 × 深 (m) | 地板完成面，室内局部 Y (m) | 格数 / 节距 (m) |
|---|---:|---:|---:|
| SIDE / Veranda_SIDE | 14 × 2 | 0.10 | 8 / 1.75 |
| BYARD / Veranda_BYARD | 16 × 2 | 0.10 | 9 / 1.777778 |
| POND / Gallery | 5 × 2.5 | 2.50 | 3 / 1.666667 |

脚位原点是成品通行面，厚度独立。地板按 `round(L / 1.8)` 均分，连续顶面无浮层或原样板台阶。POND 保留池边挡板、原门框和灯笼；西边旧檐由同剖面补齐。沿用实际门框的 Signal Red/Navy，装饰浅木门框未上关卡，未遮盖门框。钉纹、檐口、椽头、后脊、斜收边和雪舌都只参与渲染。

- 625 条碰撞记录改前改后完全一致；三个回廊各 90 条碰撞采样，导入后的地板边界/顶高与原碰撞吻合。
- 调用原游戏 PlayerMotor 逐段走过约 5.05 / 5.00 / 4.15 m，支撑对象始终来自原回廊的碰撞；这是局部验收，不是全章通关。
- 三个区域的门框渲染状态及红/藏青材质与改前记录一致。
- 前四个道具包（不计这套回廊的九个组件）共 27 件经轴向整理并回读；13 件通过尺寸、落地和留通道检查，已放入实际关卡。14 件未找到不干扰现有玩法的放置点而保留。独立露天池没有替换 A/B 池。逐件决定见 `C6_PlacementAudit.json`。
- Blender 的源文件是 `SnowInn_Engawa_Fitted.blend`，成品位于 `Assets/_Project/Art/Models/Parts/SnowInnEngawaFitted/`。原模型及材质配方仍在各自目录，导入轴向修正版在该文件夹的 `Normalized/`。

## 重建

同一目录下 `build_fitted_engawa.py` 默认读取正式关卡 JSON。也可传 `-- --length 7.3 --depth 2.15 --floor-height .23 --thickness .10 --name Probe --out /tmp/engawa-probe`；这组自定义尺寸已运行过回读验证。

`normalize_prop_axes.py` 写出轴向烘进网格的回读版。运行 `python3 Tools/Blender/ch6/EngawaModularKit/apply_c6_fits.py --apply` 更新摆件项；不带 `--apply` 只核对，不写配置。用现有 `LevelSceneGenerator.GenerateOne("Level_C6_SnowInn")` 生成第六章。
