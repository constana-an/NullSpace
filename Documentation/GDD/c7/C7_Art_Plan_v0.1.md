# 第七章正式美术计划 v0.1（2026-12-10，用户批准）

## 已定

- **现在开工**，不等四人首测。舞台、画中门这两处的精细打磨排在首测之后。
- **范围是整章**：歌剧院 `Level_C7_Opera` 全部 35 间房，加上夜街和悖论圣殿。
- **不做低配**：包厢 LOGE04–12 也要完整做室内。
- **Blender 交给 Codex**，用它装好的 `blender-agent-skills`。lead 负责 Unity 端、装配、验收，以及给 Codex 写工单。
- 质量线只对照第 5 章 Boullée（`Blender_Asset_Pipeline.md`）。

## 做法

按房间编译 OperaReference：`Opera_v1` 风格，每间房一份 Shell、光照图集和 manifest，过期的房间退回灰盒，碰撞不变。接口见 `Documentation/Architecture/C7_Opera_Compiled_Contract.md`。

不能把整张 FBX 直接叠上去，因为 `CUBE` 会旋转，`LOGE13`、`LCORRX` 在空间上不连续，门膜要采集画面，房间剔除也要按房间算。

2026-12-10 收拢：main 里没提交的章节候选版（d907f073）、参考地图 v-next（4be4f295）、圣殿 V10.3 美术（76bccda1）都已提交，Codex 的前厅和门槛两个分支也已合并（d112cbb0）。从此 `C7_OperaReference.blend` 冻结为只读源，要改就在 `Tools/Blender/ch7/opera/` 里写补丁脚本。

## 阶段

| 阶段 | 房间 / 内容 | 谁做 | 关口 |
|---|---|---|---|
| M1 管线 + 样板间 | `compile_level.sh`、`ohash.py`、对齐报告；样板间 LOGE13（新房间）、LCORR1（地图上的走廊）、LOGE02（加宽后的包厢）。Unity 端同时做 `OperaLevelStyle` 和 `SHD_C7_Compiled` | Codex + lead | 三联图对照第 5 章，**用户批准** |
| M2 序曲 + 第一幕 | FOYER、MEZZ、WCORR、CLOAK、STALLS + 穹顶、LCORR1、USHER、GALLERY、LOGE01–12 | Codex | 按幕截图给用户看 |
| M3 舞台区 | STAGE、PIT、WINGL、WINGR、FLY、FLYST、LOGE13、LCORRX、UNDER；并入现有换景美术；换景完成（GO）后重新采集门膜 | Codex + lead | 两次过门同机位的改前改后对照 |
| M4 幕间 + 支线 | XCORR、STORE、CUBE、GREEN、ALCOVE、STREET；四条剧院支线 | Codex | 同上 |
| M5 收口 | `culling: true`、帧率、反射探针和体积雾、第七章菜单背景、章末镜头、夜街接缝、章节表风格改为 `Opera_v1` | lead | 帧率达标，`art_check` 通过 |
| M6 夜街 + 圣殿 | 对照第 5 章逐段评审现有圣殿美术，不达标的段落重做 | Codex | 用户看 |
| M7 验收 | `EXHAUSTIVE=<ch7>`、`SOLVER=1 full`、构建后跑 `-autoplay`、资深玩家代理试玩，最后用户试玩 | lead | 里程碑 |

M2 之后可以并行：每个阶段内的房间可以拆给多个 Codex worktree，前提是各自写的文件不重叠。按房间编译的产物天然不重叠，唯一共享的是 `Tools/Blender/ch7/opera/` 下的公共脚本，规定只能由一个 worktree 改。

## 风险

- 首测之后改布局会让对应房间返工：一改布局哈希就变，那几间要重编。
- 参考地图和关卡碰撞对不上（池座斜坡、包厢加宽、楼层高度）：以关卡为准，对齐报告逐条列出。
- 池座和穹顶的面数：同屏预算 3M，靠房间剔除。
- 左右翻转（`lateralSign`）：M1 对齐报告要用碰撞叠图证明方向正确。
