# Early R2/R3 第 3 章正式件：眼镜盒 + 鸭舌帽（分支 art/early-details-r235-ch3）

依据：`Documentation/ArtBible/briefs/Early_Details_R235_Placement.md`（用户 2026-12-07 批准的摆位与「正式件要做到」）、
`Early_Details_R2to5_Review_prompt.md`、`Blender_Asset_Pipeline.md` §7、`Chapter3_Comic_Direction.md`。
灰盒代理行（`EarlyR2Proxy_Glasses`、`EarlyR3Proxy_Cap`）本分支本来就没有（代理未入库）；安装脚本仍会顺手删掉它们。

## 件

| 件 | 位置（房间局部） | 尺寸 / 面数 / 槽 | 说明 |
|---|---|---|---|
| `SM_EarlyR235_C3_GlassesCase` | T3 `Room_V` 南窗台 (0.30, 0.80, −4.05)，yaw 8 | 17 × 7.7 × 6.8 cm（盖开时），876 三角，3 槽 Navy `#27406F` / Cream `#F3E6C4` / Ink `#1D1B20` | 真实硬壳眼镜盒 16×6×4 cm 放大约 5%。藏蓝外壳、奶白绒衬，盖子绕后沿铰链开 34°，开口朝屋内；里面一副折起的圆框眼镜（墨色），一根镜腿搭出前沿。和奶白窗台明度拉开 |
| `SM_EarlyR235_C3_Cap` | T3 `Room_X` 柜顶 (−3.35, 1.60, −3.40)，yaw 140 | 23 × 37 × 15 cm，688 三角，2 槽 Ochre `#E3A94B` / Navy `#27406F` | 六片帽：真实帽冠约 18–19 cm、帽檐 7 cm；本件整体 ×1.2（漫画夸张），帽檐深约 12 cm、下垂 4.8 cm。前片高、后片低、顶扣藏蓝。按真实落桌姿态摆：后沿和帽檐尖同时着地（后仰 9°）。帽檐朝东南，与近 / 远两个机位视线约成 85–95°，平视读侧影 |

- 相对批准摆位的微调：眼镜盒 x 0.35→0.30（离窗棂远一点）、z −4.06→−4.05（盖子后沿离玻璃室内面 −4.11 约 1 cm）；帽子 yaw 35→140（侧影朝向）。
- 柜顶高度：`Crates_X` Block 顶 = 1.60 m（`cprops.crates` 的木顶板正好到 Block 顶），1 m 特写确认帽子贴实、不浮不穿。
- 坐标约定：Blender +Y（件的正面 / 帽檐方向）= Unity 局部 +Z。

## 做法（第 3 章平涂漫画）

- `build_r235_ch3.py`（bpy 无界面）：参数化网格，所有壳体焊成闭合体，法线朝外；圆面平滑，夹角 > 48° 的边才是硬边（盒沿、帽檐边）。无贴图、无 UV2（只有一套 UV0，不读）；颜色走 ArtParts `colors`。帽冠六片接缝处有 2% 的浅凹，只让暗步略有起伏。
- `install_r235_ch3.py`：复制 FBX、生成 .meta（以布兔 meta 为模板，不导碰撞 `addColliders: 0`，guid 用 uuid5 固定），重写自己的两行 ArtParts。
- 重建：`/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/EarlyDetailsR235Ch3/build_r235_ch3.py` 然后在仓库根 `python3 Tools/Blender/EarlyDetailsR235Ch3/install_r235_ch3.py`。

## QA

`Tools/Blender/qa/nullspace_asset_qa.py --max-tris 900`：两件均 PASS（插件检查已跑，无错误）。唯一警告「flat colour only」是第 3 章预期（方向文档：不加纹理）。结果 `AssetQA_C3_GlassesCase.json`、`AssetQA_C3_Cap.json`。

## 画面（引擎内，`Tools/art_shots.sh Tools/ArtShots/early_details_r235_ch3.json --before '^EarlyDetailsR235Ch3'`）

`Screenshots/art_shots/early_details_r235_ch3/`（被 git 忽略，在本 worktree）：
- `C3_GlassesSill_{near,far,close1m,sideCheck}_compare.jpg`
- `C3_CapCrates_{near,far,close1m}_compare.jpg`
近 / 远机位沿用灰盒的 `early_details_r235_graybox.json`；`close1m` 是约 1 m 特写；`GlassesSill_sideCheck` 是 1.0 m 低机位沿窗台看玻璃间隙的检查图（不是玩家眼高）。参照 `img/c3_comic/G_1.jpg`。

## 自评 / 没做完

- **帽子**：1 m 和近景（约 2 m）读得出是帽子：赭黄帽冠 + 藏蓝下垂帽檐的侧影，不再是圆面包。**远景（约 7 m）只有约 10×5 px**：读得出「柜顶上有个黄色的东西，左边拖一条深色檐」，但说不上清楚。再大就不像一顶帽子了；要远景更清楚只能把帽檐伸出柜沿，或换一个更低 / 更近的远机位，请 lead 判断。
- **眼镜盒**：近景和 1 m 读得清（藏蓝盒、奶白衬、墨色圆框）。远景机位（约 5.5 m，窗台在画面里很小）基本看不到，和灰盒时一样——这是近景件。盒内有盖子投下的阶梯状硬阴影，1 m 特写里内衬显得有点花；这是本章阴影阈值化的统一表现，没有为单件改。
- 和已收件比：布兔、仙人掌、陶鸟都在长凳高度、离路线近，读得比这两件清楚；本轮两件的弱点主要是摆位本身（窗台深处、1.6 m 柜顶平视），造型本身不掉档。
- 碰撞指纹没有单独跑：两件 FBX 不导碰撞、ArtParts 也不加碰撞体（`PresentationContractTests` 覆盖）。

## 验证

`BASE=main Tools/verify.sh auto`（提交 a821a3a6 之后）：**退出码 0，全绿**。art_check ok（383 处摆放）；生成 ok；EditMode 4515/4515；PlayMode 冒烟 + SnowInnArtPartsBucket/Water（14 类）全过，墙钟 665 s。audit 报 2 条与本轮无关的旧慢测试（`ChaptersV2PlayTests.MainMenu_…` 82 s、`SnowInnArtPartsWaterPlayTests.InletLever_…` 28 s 应标 `[Exhaustive]`）。本 worktree 没有 24 h 内的绿灯 full（DAILY FULL DUE）。

Unity 导入时改写的约 90 个 `.meta` 和 `Tools/test_timings.json` 已 `git restore`，未提交。
