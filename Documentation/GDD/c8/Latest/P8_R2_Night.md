# 借景 P8 第 2 轮 · 夜园门墙 / 镜湖广场（正式件）

2026-12-18。用户说“做完这个之后直接按推荐去做第三轮”，本块按推荐直接做到正式件，白模不单独送批。只改表现，不动玩法和碰撞。

## 现状（改前）

![改前六个机位](img/P8R2_night_before.jpg)

- **门墙**：从湖岛看东侧门墙，两扇铜门之间夹着一块素面石墩（`East abutment` 中段，面 x 91.82），像没做完。借来的 F 梯正好落在这里，玩家会盯着看。
- **湖岛铺地**：10.8 × 6 m 同色石板，屏风和月盘之间没有中心，俯看是一片灰。
- 夜园（N05/N06 机位）和湖面广场（N03）已经有足够的灯、窗和倒影，这轮不动。

## 做法

Blender 源 `Tools/Blender/ch8/garden/P8/study.py`，导出到 `Assets/_Project/Art/GardenP8/`，由 `C8CampaignArt.ReturnPassage()` 放到 yard 下（与 PavPodium / PavShaft 同一批）。

- **NightGate**：素石墩改成一扇石门：
  - 须弥座、门框和檐口。
  - 框内凹 5 cm 的深色门心。
  - 门心中间是铜质十六段圆环、米字棂和宝珠，和左右两扇铜门的八角铜饰呼应。
  - 所有件离墙面不超过 12 cm，F 梯的踏面和走线都不碰。
  - 门墙后的两根灯柱从岛上看不到，不改。
- **IslandCourt**：
  - 岛面三边铺深色压边带。
  - 屏风和月盘之间加一个“镜湖”圆章：铜圈、八瓣石花、中心铜钮。
  - 所有件高出地面 4–7 mm，比台阶缝还低，不影响行走手感。
  - 各层错开至少 1 mm，避免共面。

![改前 / 改后：门墙正面、门墙斜看、岛面](img/P8R2_night_formal.jpg)

## 验证

- 资产检查：NightGate 1,364 / IslandCourt 1,628 三角面，ALL PASS。前三轮报出的问题都已改掉：门饰悬空和共面、压边带悬空、圆环段方向反了。
- 碰撞指纹：98 关中只有 `Level_C8_BorrowedScenery` 变化，新增 8 个渲染节点，碰撞行 0 变化（基线是只去掉这两组的同一工作树）。
- `C8P5PlayTests.CampaignMeshesFollowWindowTransactionsAndKeepTheGap` 加了检查：这两组存在，各自超过 2 个渲染件，且没有碰撞体。
- 机位：`Tools/ArtShots/C8_R2_night.json`（N01–N06）。
- `verify.sh auto`：EditMode 4737/4737；PlayMode 1116 例失败 0（跳过 129），上面那条检查通过。退出码 4 为既有无关项：opera-113 回归跳过、sanctuary-r7 用例缺失、ch5 慢用例审计。
- 未做：成品包巡游（留到本轮结束时统一跑），Windows 目标机、真人试玩。
