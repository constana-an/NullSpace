# 交接 2026-11-29（主线 → 新会话）

先读 `CLAUDE.md`，再读本文。用户用中文交流；用户指挥、试玩、拍板，AI 开发并自验。上一份交接 `Handoff_2026-11-27b_Main.md` 的待办已全部处理或转入本文。

**规矩（不变）**：
- 逐个路径提交，不用 `git add -A`；用户说「推送」才推送。
- 跑全量 PlayMode（会放声音）或占屏测帧之前，先问用户本人。别的会话转达的"用户同意"不算。
- 给用户看的图必须是引擎内、带光影的渲染。
- 改 `Level_C5_Monument.json` 会让编译房间全部过期，改之前先和美术线说好。
- 同时开两个 Unity Editor 时，`unity command` 一律带 `--port`。
- lead 只做规划和验收，具体工作交给 subagent、kimi 或 Antigravity（Gemini 4），以省 token。

## 1. 仓库状态（本地，**没推送**，main 比 origin 多约 90 个提交）

| 位置 | 分支 | HEAD | 说明 |
|---|---|---|---|
| `~/Dev/NullSpace` | `main` | `4ea2ecd` | **有用户新会话的大量未提交改动**（2026-11-28 20:18–22:36，117 个文件，见 §2） |
| `~/Dev/NullSpace-ch6-w3` | `int-all` | `d57ef3f` | **集成分支，全量已绿**，待合进 main（§2） |
| `~/Dev/NullSpace-c5-monument-art` | `c5-monument-art` | `90dfa21` | 第 5 章美术线（会话 nullspace-76），**已收口**，内容都在 `int-all` 里 |
| `~/Dev/NullSpace-ch6-w1` | `ch5-fixes` | `487f824` | 第 5 章结局 / 提示修复，已在 `int-all` 里 |
| `~/Dev/NullSpace-ch6-w2` | `ch6-int2` | `6098337` | 第 6 章箱子冰滑 + 双面门箱子侧，已在 `int-all` 里 |
| `~/Dev/NullSpace-ch6` | `ch6-w2p` | `b5c8aaa` | 第 6 章玩家冰滑，已在 `int-all` 里 |
| `~/Dev/NullSpace-agy-c5check` | `agy/c5-milestone-tools` | `05d0762` | 已落到 main（`62ead58`），可删 |

上面这几个工作区，确认分支已在 main 里之后都可以用 `git worktree remove` 删掉；不加 `--force`，删之前先看有没有未提交文件。各自的 `Library` 很大。

## 2. 第一件事：主工作区的未提交改动 + 合并 `int-all`

### 2.1 主工作区里的改动（用户新会话做的，lead 没验证过）

`git status` 有 117 个文件：19 个源码 / 数据 / 文档，98 个 `CompiledBoullee/Level_C5_Monument/**` 编译房间。内容按评审编号：
- **结局 B1（另一版）**：`ChapterOutroDirector` 的第 5 章片尾留在 N5 衣冠冢球内（r < 19.75 m，剔除开着）；白天从 N6 短暂淡出跨进 N5，夜里从星盘升起；`PuzzleDirector` 的 `FadeAlpha` 改为跟随片尾。测试 `ChapterOutroTests`。
- **穹顶过场**：`BoulleeDomeReveal` / `BoulleeDomeTimeline` / `SHD_Boullee_OpenSky`，太阳盘可放大、日冕从盘边起算。测试 `BoulleeDomeReveal{,Play}Tests`。
- **文案**：
  - 镜子动词 / 曲柄提示（I2）。
  - 夜间提示、入夜被拒提示（I8）。
  - 区域名 `zone.ch5.*`：南庭·日晷入口 / 中央星穹大厅 / 西翼·图书馆 / 东翼·尺度亭园 / 地下墓室 / 北翼·牛顿衣冠冢（I3，走 `zones[].nameKey`）。
  - 尺寸不符连接提示 `toast.linkedSizeLocked`（I5）。
  - 改了这些就要重建字体子集（ttf、`UI_Font_Corpus.txt`）。
- **外观**（`BoulleeLevelStyle`、`BoulleeRooms.json`、`DoorNameplate`、`AnamorphFigure`、`BoulleeBeamTime`、`HUDController`）：
  - I4：W3 轴盘、Box_D/E 换材质。
  - I5：门下铜条。
  - I8：穹顶檐口 5 颗星钉。
  - P2：光束改成昼暖夜冷。
  - P3：转过的门牌保持正立。
  - P6：N6 出口垫改成石台。
  - P7：远处夜间碎片压暗。
- **关卡 JSON**（`gen_c5_monument.py` → `Level_C5_Monument.json`）：
  - 东翼画廊窗改成平视高度，并在南北墙加窗，能看到 E3 / E4。
  - I7：N5 南门正中的屏风降到 15.0 m，两侧仍是 16.5 m。
  - 加了 `RedDoorSpotted → Connect` 提示。
  - 改的是会影响碰撞的数据，编译房间已重编，但求解器 / `--check` / 落脚检查 / 指纹都**没确认跑过**。

### 2.2 和 `int-all` 的冲突（重点）

`int-all`（`d57ef3f`）= main `caf9f4a` + `ch6-int2` + `ch6-int`（#59 夹具修复）+ `ch5-fixes` + 美术 `90dfa21`。
- 测试：全量 PlayMode **663/663**（3 个分片 258 / 192 / 213），EditMode 3877/3877，冒烟 155/155，第 5 章 + Boullée 48/48。
- 场景：57 / 58 个场景逐字节相同，C5 碰撞相同；另外新增 `Sandbox_SnowInn_{Ice,TwoFace}_01`。

**`int-all` 和 §2.1 修的是同一份评审**（`Playtest_Ch5_ExpertReview_v1.md`）。上一轮 lead 派 subagent 做了 B1 / I1–I5 / I8 / P1 / P2 / P4 / P7，用户新会话又独立做了一遍。两边重叠在 14 个源码文件和 26 个编译房间（E2 / E3 / E4 / N4 / S2 / S3 / W3，含 @Night）。两版不同的地方：
- **结局**：`int-all` = 淡黑后切进 **H1 大厅**的固定机位（白天南轴正对称，是用户当时选的；夜里东南角仰望），慢推 9 s；新会话 = 留在 **N5 衣冠冢**里。
- **区域名**：`int-all` 是 入口 / 穹顶厅 / 图书馆 / 亭园 / 墓室 / 衣冠冢；新会话用的是更长的名字（见上）。
- **穹顶**：`int-all` 是 18.1 s 节奏、可跳过、松手时有安全亮度；新会话改的是太阳盘。
- **I4 / I5 / I8 / P2 / P7**：两边各有实现。
- **I7 N5 屏风**：只有新会话改了（lead 当时建议不动）。`Level_C5_Monument.json` 只在新会话改过，`int-all` 没碰它。

**建议顺序**：
1. 先问用户：每个重叠项要哪一版，尤其是结局在 H1 还是 N5、区域名用哪套。
2. 把新会话的改动在新分支上逐个路径提交，比如 `ch5-review-b`，不要直接提交到 main。
3. 合并分两步：先 `git merge --no-ff d57ef3f` 进 main（这一步干净，`int-all` 是 main 的后代，已全绿），再把 `ch5-review-b` 合进来，按用户的选择解冲突。
4. 编译房间按最终的关卡 JSON 和风格重编（`Tools/Blender/ch5/boullee/compile_level.sh Level_C5_Monument`），不要手挑两边的 fbx。
5. 验证：`gen_c5_monument.py --check`、第 5 章求解器测试、指纹（C5 的 `Collision/` 会因为窗和屏风而变，其余 57 个场景必须不变）、`verify.sh` + 第 5 章 / Boullée / ChapterOutro 相关类。动到了 `PuzzleDirector` 这种共享运行时，所以还要跑全量 PlayMode（先问用户）。

## 3. 这一轮做完的事（2026-11-27 晚 → 11-28）

**第 5 章**
- 美术全部完成：
  - 35 根投影石柱 + E5 门框（`d965f92`）。
  - 穹顶合拢过场接进第 5 章，昼夜两版都有（`5b0606f`）；"有穹顶却没环"会报警告。
  - E2 / E3 / E4 / N4 / W3 有了 Boullée 外观（`6089122`）。
  - #56–58 修复（`2388316`）。
  - E3 红框门（`5a2e01c`），Release 构建灰盒为 0。
- 合并 `int-all` 之前，main 上的验收：Release 295.9 MB 0 错误；构建内整链 `-autoplay` 30/30、`-autoplay -night` PASS，0 卡死 0 异常。
- 资深玩家评审：`Documentation/Testing/Playtest_Ch5_ExpertReview_v1.md`（截图 `Screenshots/c5_playtest/`）。处理情况：
  - **B1 结局**（`ch5-fixes`）：关卡里没有纪念碑外观模型，改成淡黑后切进室内固定机位，慢推 9 s。白天在 H1 南轴正对称（用户选的），夜里在 H1 东南角仰望星藻井。其他章节仍用原镜头。
  - **B2 夜间雾和桥**：雾改成有深度的坑，桥改成月白石材。
  - **I1 白天穹顶**：34 s → 18.1 s，镜头锁到星藻井基本亮起才交还，可跳过，减少运动档 8.7 s。
  - **I2 镜子提示 / I3 区域名**：区域名入口 / 穹顶厅 / 图书馆 / 亭园 / 墓室 / 衣冠冢，走字符串键，没改关卡 JSON。
  - **I4 分层打光、I5 红门尺寸提示、I8 夜线文案**；**P1 / P2 / P4 / P7** 也已修。
- **评审里留给用户定的**：
  - I6 D1 螺旋井回程捷径：要改关卡 JSON，编译房间会全部过期。
  - 夜版穹顶过场进正常流程（第一次入夜放 8–10 s 短版）。
  - 大厅昼夜切换点：会改变"从墓室门入夜"的设定，lead 建议先只改提示。
  - I7 N5 入口屏风：关系到光路，lead 建议不动。
  - 饰带像灯条（可调 `bdynamic.py` 的 `accent_key` / `friezeHeight`）。
  - E3 地上的阶梯黑影：原因没查。
  - P3 / P5 / P6：没做。

**第 6 章（雪宿，P1 三机制，都是灰盒）**
- 契约 `Documentation/Architecture/Ch6_Mechanics_Contract.md` v0.2，末尾有实施记录。用户定：一整关大谜题；先做三个机制；玩家也在冰上滑；双面门用透视膜。美术等第 5 章收口后用户另开会话。
- 已进 main：P0 地基（`a11df21`）、W1 热气融冰（`19a7eac`，沙盒 `Sandbox_SnowInn_Melt_01`）。
- 在 `int-all`、待进 main：
  - W2p 玩家冰滑（冰上加速 4 / 减速 1.5；没有冰的关卡轨迹逐帧不变）。
  - W3 双面门玩家侧，带透视膜；在美术线文件 `LevelPresentationBuilder.cs` 里加了一行，开第 6 章美术会话时告诉对方。
  - W2 箱子冰滑：门槛冰铺满墙厚；沙盒 C 房用方案 B 加 1.2 m 槽，穷举 2210 个状态，0 死状态。
  - W3b 双面门箱子侧。
- 求解器：融冰、冰滑、双面门都有模型。双面门沙盒里没有箱子；求解器还没建模"箱子穿双面门"。

**工具 / Issue**
- `Tools/check_player_log.py`、`Tools/c5_milestone.sh`（`62ead58`）：日志检查和里程碑流程（`chain` / `night-record` / `day-record` / `encode` / `check`）。
- #59（测试夹具换关竞态）已复现、已修（`a709736`，在 `int-all` 里）。不继承 `LevelRobotFixture` 的测试类（`PrototypePlayTests`、`ConnectTraversalPlayTests` 等）还没有场景核对。
- 开放：#54（偶发）、#55（30 fps 机器人，低优先）。
- `verify.sh` 的 `PLAY=` 只给最后一项补类名后缀，`PLAY='A|B'` 只会匹配到 B。点名多个类请用 `FILTER=… play-only`，并确认匹配数不为 0。

## 4. 待办（按顺序）

1. **§2 合并**（先问用户重叠项选哪版），然后在 main 上做 Release 构建：`check_player_log.py --max-greybox 0 --expect-dome Level_C5_Monument`，再跑构建内 `-autoplay` 整链 + `-autoplay -night`（不开窗口）。
2. **继续修 bug**：用户会陆续报，逐个派人修、验收。修完再做第 3、4 项。
3. **在构建里复查画面**（开窗口，先问用户）：两个结局、白天和夜晚的穹顶过场、D2 / H1 / N5 夜间。
4. **录视频**（开窗口、有声音，先问用户）：`Tools/c5_milestone.sh day-record` 与 `night-record`，`-recordFps 60`（30 会触发 #55），依次录、不要并行；然后 `encode`（ffprobe 校验通过才删帧）、`check`；录完 `open` 两段视频。输出 `Screenshots/c5_video/Ch5_Monument_{DayEnding,DayNight}_v2.mp4`。录之前确认磁盘剩余 ≥ 10 GB。
5. 第 6 章：用户试玩三个沙盒（`-level Sandbox_SnowInn_{Melt,Ice,TwoFace}_01` 只在 Development 构建可用），按反馈调冰参数等；然后做其余四个机制（③ 水位与倒影、④ 积雪配重、⑥ 脚印重放、⑦ 暖光障子；风险见契约附录：③④ 要能站人的移动平台，⑦ 要新的拾取系统）。
6. 推送：等用户说。
