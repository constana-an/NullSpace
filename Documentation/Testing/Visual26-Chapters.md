# V26 · 歌剧院、悖论圣殿与借景

2026 年 12 月 14 日。起点为本地 main 的 `19410e5c`。本轮先拆分章节，再核对旧分支。全游戏稳定试玩包仍是 V12 r8。

## 玩家在哪里拉幕

| 选章画面 | 存档标识 | 从哪里开始 | 什么时候记通关 |
|---|---|---|---|
| 第六章　歌剧院 | `ch7` | 剧院序幕 | 最后一次穿过 113 号画门，进入圣殿开场 |
| 第七章　悖论圣殿 | `chSanctuary` | 剧院帷幕内侧 | 走到塔顶，钟声响起 |
| 第八章　借景 | `ch8` | 园林入口 | 沿用借景分支的结算条件 |

从选章进入圣殿或从歌剧院走过来，都会停在门厅。面向大幕，看到“拉开大幕”后按交互键，默认是键盘 E 或手柄左侧面键。拉幕时可以转头，幕开后直接走入夜街。登顶后可留在屋顶、返回菜单或前往借景。单独重玩歌剧院从序幕开始。原有谜题与画门的接线顺序不变。

旧存档在塔顶才记录歌剧院通关。读入时保留歌剧院原纪录，为圣殿补上通关记录和次数。旧总用时无法拆分，圣殿不继承这个成绩。旧版走到半途的存档从原停靠点继续，帷幕已经打开。新版分开计时，拉幕不计入解谜步数。借景沿用原有存档标识。

## 从剧院走到街上

下图来自 Unity PlayMode 的玩家相机，分辨率为 1280 × 720，未合成界面。测试从选章进入，先背对大幕按 E，再走到闭合的幕前，退后拉幕，向前走约 5 米后回望。截图与帧时测量分开，本轮没有给新版过门计时。

| [闭幕](../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/01-closed.png) | [拉幕中](../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/02-pulling.png) |
|---|---|
| ![红绒大幕](../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/01-closed.png) | ![帷幕分开，露出街灯和石拱](../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/02-pulling.png) |
| [走向夜街](../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/03-open.png) | [回看剧院门厅](../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/04-return.png) |
| ![开幕后望向水庭](../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/03-open.png) | ![帷幕收在拱门两侧](../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/04-return.png) |

[第一版回望](../../Builds/Visual26/Evidence/chapters-19410e5c/views1/shots/04-return.png)能看到一个孤立的木框，挡住原来的剧院入口。第二版把起点从街面移入门厅，让帷幕沿原石拱收向两边。保留原有门扇、扇窗和台基。帷幕、拱边共用一份材质，没有新增实时灯和相机。

## 17 条历史分支

以[合并前的分支和提交](../../Builds/Visual26/Evidence/chapters-19410e5c/before-branches)为准。对照旧分支分叉点、改动路径、主线文件和历次合入记录。借景单独合入，其他 16 条的[文件明细](../../Builds/Visual26/Evidence/chapters-19410e5c/audit.json)保留 Git 对象编号。旧分支原样保留。

| 分支 | 核对结果与处理 |
|---|---|
| gameplay/c8-p0c | 合入至 `2598e59a`，含借景玩法、提示、存档和塔顶选项。合并提交为 `1baa27cb`。保留该工作树未提交的改动。此后新增的 P5 报告和美术接入说明随主线 `50ea32a4` 保留。 |
| release/snow-inn-candidate | 取 `27e1e2ca` 的发布场景筛选和测试，改为分别检查歌剧院、圣殿和借景。开发包仍保留全部场景。 |
| fix/snow-inn-final-integration | 货箱复位、员工通道、晨光和验证记录已见 `503e66ff`、`0659b6d0`、`93b9302a`。沿用后续实测过的版本。 |
| fix/c6-post-delivery-staff | 交货后才开放员工通道，已见 `3f1e7e8c`。 |
| art/c6-dawn-descent | 下行段晨光与峡谷调整已见 `f17e4d79`、`088d5dca`。 |
| c7-opera-style | 歌剧院材质、着色器和编译入口已见 `9703e3b2`，保留后续更新。 |
| art/c7-m1b | 样板房、木饰面和座椅已见 `5fbd6de2`。 |
| art/c7-m2-aud | 观众厅已见 `5f43ae59`。保留新版贴图导入设置，另存 19 张图。 |
| art/c7-m2-foh | 前厅已见 `d65ffdc3`，吊灯后来移位并重烘。另存 35 张图。 |
| art/c7-m2-loge | 包厢已见 `26605e73`，另存 27 张图。 |
| art/c7-m2b | 吊灯和追光灯已见 `b6f55b77`，21 个文件与主线一致，另存 12 张图。 |
| art/c7-m3-mach | 舞台机械已见 `2b0dceef`，另存 26 张图。 |
| art/c7-m3-stage | 舞台已见 `401dd7b0`。余下 4 处差异都在导入设置。 |
| art/c7-m4-back | 后台已见 `4bc7aba0`。余下 8 处差异都在导入设置。 |
| art/c7-m4-side | 侧台已见 `891789c5`，另存 21 张图。 |
| fix/c7-zfight | 插槽牌和饰面闪烁修复已见 `101c4431`。 |
| backup/main-before-lfs-fix | `220c1fd5` 与 `14c69eee` 的文件树编号相同，都是 `f9076c2f`。保留备份，避免带回修复前的大文件历史。 |

[140 张原图](../../Builds/Visual26/Evidence/chapters-19410e5c/reviews/)已从本机 LFS 还原，按分支分目录存放。逐张比对字节数和 [SHA-256](../../Builds/Visual26/Evidence/chapters-19410e5c/reviews.sha256)。在工程根目录运行 `python3 Builds/Visual26/Evidence/chapters-19410e5c/verify_history.py` 可复核。

## 验证范围

[最终回归](../../Builds/Visual26/Evidence/chapters-19410e5c/auto3/run.log)使用集成提交 `153f2879`。Unity 6000.3.28f1 在独立工程运行 `Tools/verify.sh auto`，附加 `EXHAUSTIVE='Opera|Paradox|C8|Chapter|Sanctuary'`。脚本选中 PlayMode。求解器已另跑，这次指定 `SOLVER=0`。

| 检查 | 通过 | 失败 | 跳过 |
|---|---:|---:|---:|
| EditMode | 4,706 | 0 | 0 |
| PlayMode 三个分片 | 935 | 0 | 124 |

[测试结果](../../Builds/Visual26/Evidence/chapters-19410e5c/auto3/FrameProject/TestResults/)以 EditMode.xml 和 PlayMode-shard1 至 shard3 为准。另有 5 项常规测试耗时告警。圣殿有独立场景，不从关卡 JSON 生成，因此审计会列出两条缺少同名 JSON 的提示。检查过门与登顶的专项测试均通过。

### 之前遇到的问题

- [首轮专项](../../Builds/Visual26/Evidence/chapters-19410e5c/focus1/run.log)共 16 项，13 项通过。两项在卸载场景时访问了已经销毁的舞台，已补上对象检查。另一项 113 号门测试超过 180 秒，编辑器当时在等着色器编译。保留原超时上限。
- [拱门版](../../Builds/Visual26/Evidence/chapters-19410e5c/views2/run.log)共 18 项，全部通过。包括转身误按、闭幕碰撞、走出门厅、旧档从蓄水池入口续玩、重玩歌剧院和登顶后按选择进入借景。游戏内时间和测试耗时不能混用。
- [第一轮自动生成](../../Builds/Visual26/Evidence/chapters-19410e5c/auto1/stop.txt)在发现卸载错误后停止。[第二轮](../../Builds/Visual26/Evidence/chapters-19410e5c/auto2/run.log)发现内置字库没有“帷”，提示改成“拉开大幕”。旧版 PlayMode 分片已主动停止，没有计入最终通过数。
- [本轮求解器](../../Builds/Visual26/Evidence/chapters-19410e5c/focus1/StudyProject/Logs/solver-tests.log)按项目默认范围独立运行，661 项通过、2 项跳过。未运行三个仅在 `SOLVER=1` 时启用的长测试模块。

[全表导出校验](../../Builds/Visual26/Evidence/chapters-19410e5c/pars.log)在 1-A2 报错。旧求解器的箱子起点仍指向 `Room_H`。比对 `19410e5c` 后确认关卡、辅助表和求解器文件均未改动。[单独导出](../../Builds/Visual26/Evidence/chapters-19410e5c/check_pars.log)核对了圣殿 0 步与借景 11 步。旧表 42 行逐行相同。可在工程根目录运行以下命令复查。

```sh
/opt/miniconda3/bin/python3 -B Tools/LevelSolver/export_pars.py --check
/opt/miniconda3/bin/python3 -B Builds/Visual26/Evidence/chapters-19410e5c/check_pars.py
```

## 整包还差什么

[V25](Visual25.md) 在 M3 上跑过四档画质，六条路线各 90 秒、各测三次。113 到夜街三次峰值仍为 83.36、83.35、83.36 毫秒。上述数字来自拆章前的包。Windows、低配设备、低亮度外屏与陌生玩家首玩仍待测。

V26 还要把已选用的独立样板装入同一候选，重点核对 [V20 外景](Visual20.md) 和 [r9 阶梯教室](Visual25-Lecture-Unity.md)。用同一份包从主菜单走完全程，复测 113 过门、拉幕、读档和塔顶选章，连续运行至少 20 分钟。补齐签名、整包计时、录像和离线对照页后再评估稳定版。
