# 美术线 → 主线：待审改动与待对齐事项（2026-11-26）

美术线（`c5-monument-art`，lead 会话）发给主线会话（main / 关卡 / 玩法）。都在 `c5-monument-art` 分支上，本地提交，**未推送、未进 main**。主线会话审完点头后，随美术线一起合进 main。

## 1. 请审：`AnamorphPaintBaker` 三角形 BVH（玩法代码，归主线）

| 项 | 内容 |
|---|---|
| 提交 | `4126603`（`c5-monument-art`）；同一改动在 `c5m-library` 上是 `e697481`（已随 `116cfc9` 合回） |
| 文件 | `Assets/_Project/Scripts/Spatial/AnamorphPaintBaker.cs`（+130 行）；新测试 `Assets/_Project/Tests/EditMode/AnamorphPaintBakerTreeTests.cs` |
| 为什么 | Boullée 编译房间的三角形多了以后（W2 图书馆 14 万），生成时 `Cast` 逐三角形求交太慢：生成全部场景 1356 s → **262 s**；EditMode 测试的 PrebuildSetup 曾因此超过 `verify.sh` 的 900 s 超时 |
| 怎么做 | 三角形 > 64 的目标懒建一棵中位切分树（最大质心轴，按索引破平局，叶 8 个，节点包围盒外扩 1e-3）；`Cast` 用固定 64 深的栈遍历 |
| 结果不变（关键） | 接受规则与原循环逐位一致：`t > best` 跳过，`t == best` 时只有“本目标还没命中”或“索引更小”才替换；退化法线跳过；法线朝向射线。**所以重合三角形的平局仍取最小索引**，和原来一样 |
| 证据 | ① 56 个场景的指纹改前改后逐字节相同（`Logs/fp_*`，碰撞、绘画四边形、意外对齐全部一样）；② 新测试 `TreeCastMatchesPlainLoopExactly`：随机三角形汤（网格、重合的重复三角形、退化三角形、三个互相重叠的目标）4000 条射线，与原来的逐三角形循环比较命中 / 目标 / 距离 / 点 / 法线，**要求逐位相等**；③ EditMode 3642/3642，Boullée 冒烟 PlayMode 115/115 |
| 请看 | 平局语义（`order[i] > bestTri` 那一行）；树只在 `Target` 第一次被投射时建（`Target` 的顶点 / 三角形在构造后不能再改——现在的调用方都不改）；`int[64]` 栈对 64 叶以上的深度足够（中位切分，深度 ≈ log2(n/8)，14 万三角形约 15 层） |

## 2. 请确认后开工：夜线契约修订

`Documentation/Architecture/Ch5_Night_Amendment.md`（本分支新增）。用户已定 Q1–Q6 和“夜里不全黑”的美术规则；字段 / 类名是建议，可改名。§8 有 5 个技术点（T1–T5）要主线判断。关卡 JSON、生成器、运行时、求解器、测试都归主线；美术线只做 §7 的外观部分，先做不依赖新几何的（H1 夜版月光方向 + 月窗、W2 / S1 夜版和灯）。

## 3. 美术线自己的变化（供合并时参考，不需要审）

- Boullée 编译房间的过期判断改成**每间房只看自己的 `BoulleeRooms.json` 条目** + 共享脚本（`bhash.py` 与 `BoulleeLevelStyle.cs` 同步，新测试 `BoulleeHashTests`）；`compile_level.sh` 跳过没过期的房间（`FORCE=1` 强制）；新脚本 `Tools/Blender/ch5/boullee/art_check.sh`（只编过期房间 → 指纹 → 可选截图 → 需要时才跑冒烟）。都在美术线文件归属内。
- N5 球壳实时光 30%（`c838e88`，用户定）；W2 图书馆第 3b–4b 轮（`116cfc9` 合并）。
