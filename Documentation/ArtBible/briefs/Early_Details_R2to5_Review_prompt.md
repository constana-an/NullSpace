# 给 dot：前几章细节件 R2–R5 审阅结论与下一步（2026-12-07，lead）

先读 `Documentation/ArtBible/Blender_Asset_Pipeline.md` §7，今天新加了 **§7.2b 摆位**和 §7.5 的**批准记录**一行，第 4 章材质那一格也改了。

**本文件就是 R2–R5 灰盒构图的批准记录。** 下表写「通过」的件，可以按附带的意见做正式件；写「不做」的件停手。以后只认写进审阅文件或 lead brief 的批准，提交信息和 HANDOFF 里不要写「lead 已批准」（R4 正式件提交时仓库里没有批准记录，这次补上，下不为例）。

## 1. 合并顺序

- 你的 R2–R5 分支都建在 R1 `77d8c0f2` 上，R1 还没进 main。**lead 正在单独验收 R1 的 13 件**，结论会另发；在那之前不要往 R1 的件上加改动。
- R1 合进 main 以后，各轮**分别** rebase 到 main，跑 `Tools/verify.sh auto` 全绿，一轮一个分支交付。不要把几轮攒成一个分支。

## 2. 逐件结论

| 件 | 位置 | 结论 | 正式件要做到 |
|---|---|---|---|
| R4 布兔 | C3 T3 Room_H | 接受，小修 | 耳里藏蓝贴片现在只离表面不到 1 mm，近景碎成斑点：改成在主网格上分材质面。三联图参照换成第 3 章本章参照（brief 原定的 `c3_comic/G_1.jpg`），3 m 复拍 |
| R4 木三角尺 + 直尺 | C4 Room_501 | 要修 | 两件分开 3–5 cm、换角度，不能拼成「A / 4」字或箭头；换掉「靠窗第一桌」（见 §3）；远机位里它只占约 9×2 px，要么换一个看得见的远机位，要么在 HANDOFF 里明说是近景件；删掉 UV2（ArtParts 件不烘光，§7.3）；补一张 0.8–1 m 特写证明木纹和磨边看得见 |
| R4 石工木楔 | C5 | 不做 | 删掉 `Assets/_Project/Art/Models/Parts/EarlyR4Proxy/` |
| R2 手套 | C1 WayBack Room_C | 通过 | 一副同色：象牙为主，桃色只用在掌心补片；手指不要像梳齿 |
| R2 眼镜盒 | C3 T3 Room_V | 通过 | 盒子改 navy 或奶白，和橙色长凳拉开明度 |
| R2 算盘 | C4 Room_303 | 通过 | 换位置：讲台边，或课桌抽屉口半露 |
| R3 墙脚补片 | Level_01_Entry Room_B | 不做 | 教学第一关白墙上的带框矩形会被读成检修 / 交互面板 |
| R3 鸭舌帽 | C3 Room_X | 通过 | 帽檐放大、侧向露出，远看不能是一个圆球 |
| R3 搪瓷笔筒 | C4 Room_302 | 通过 | 换桌位（见 §3） |
| R5 洒水壶 | C1M_02 ShedHall Room_Y | 通过 | 壶身和提梁换成 `NullSpacePalette` 里的颜色 |
| R5 挂墙工具卷 | C1M_C1 Conveyor Room_X | 不做 | 空墙中间带钩的短筒，近看像门把手，是交互误读 |
| R5 养护刷与折布 | C5 Room_E1 | 低优先 | 只有和窗台或档案件成组时才做；单放在柱脚不做 |

## 3. 摆位（§7.2b）

- 第 4 章算盘、笔筒、尺子现在都在「靠窗第一张课桌，x≈−1.38，y=0.752」；第 3 章眼镜、帽子、兔子都是 T3 关里「长凳上单放一件」。这样像程序批量摆的。
- 做正式件前，先出一张**摆位表**：每件写「谁在这里做过什么」、和什么成组、离玩家路线多远，同章的几件位置和说法不能重复。表和新的灰盒三联图一起交 lead，**批准后再做正式件**。
- 第 4 章：可以把算盘、笔筒、尺子中的两件放在同一张桌上成组（摊开的作业本 + 尺 + 笔筒），另一件去讲台或窗台。
- 第 3 章：三件不要都在长凳上；至少一件挪到窗台、箱子、门边这类地方，或和别的道具成组。

## 4. 材质（用户 2026-12-07 定）

第 4 章的 ArtParts 件**只用颜色贴图 + 每槽位一个常数光滑度**，引擎不读逐像素粗糙度图。木纹、磨损、掉瓷都要画进颜色贴图里，粗糙度图和 AO 只留在源文件里，不要在 HANDOFF 里当成「引擎已应用」。

## 5. 清理（都不要提交）

- 各 worktree 里 Unity 自动改写的约 98 个 `.meta`、`Tools/test_timings.json`：`git restore` 掉。
- `Assets/**/EarlyR{2..5}Proxy/` 灰盒代理件：正式件提交时不能带进去，不做的件直接删。
- 各 worktree 里 untracked 的旧 `Tools/Blender/EarlyChapterDetails{,2..5}/{export,review,Textures,*_Preview.jpg,qa.py}` 副本：删掉。main 工作区里的原件 lead 已经打包存档并删除了。
- `~/Dev/NullSpace-art-c6-bath` 里和这几轮无关的文件（`Tools/ArtShots/c6_e3b_gate.json`、`Tools/Blender/ch6/inn/briefs/*`、`build_c6_quiet_details.py`、`ch6/inn/props/*`）：不要带进 R2 的提交；如果是别的任务的东西，在 HANDOFF 里列出来。
- 交付前用 `git status --untracked-files=all` 自查，提交时逐个 `git add` 明确路径。

## 6. 交付顺序

1. 先修 R4（布兔小修、木尺按上表），重拍三联图，跑 `Tools/verify.sh auto`，交 lead。
2. 然后出 R2 / R3 / R5 通过件的摆位表和新灰盒，等 lead 批准。
3. 批准后再做正式件，一轮一个分支，每轮带：三联图（近 / 远 / 参照）、QA（带 `--max-tris`）、碰撞指纹无差异、`art_check.py --staged`、`verify.sh auto` 结果。
