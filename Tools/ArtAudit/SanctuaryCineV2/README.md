# 悖论圣殿 v2 评审工具

计划：`Documentation/GDD/c7/Sanctuary_Cinematic_Plan_v2.md`。外观数据：`Assets/_Project/Resources/Sanctuary/Look.json`。

| 命令 | 作用 |
|---|---|
| `build_review.sh <tag>` | 持 `Logs/.verify.lock` 打歌剧院+圣殿评审包到 `Builds/SanctuaryCineV2/<tag>/Sanctuary.app`；标签已存在会拒绝 |
| `capture.sh <tag> <shots.json> <out> [参数]` | 1280×720、SMAA High、独立存档目录跑镜头表，输出 PNG 与 run.log |
| `compare.py out.jpg dirA dirB -- 名称…` | 左右对照拼图 |

镜头表：`Tools/BuildTour/c7_cine_v2_chapter.json`（52 镜）、`c7_cine_v2_key.json`（29 镜）、`c7_cine_v2_perf.json`（8 机位各 6 s 帧时间）。

播放器参数（只在圣殿战役场景生效）：
- `-sanctuaryLook <json>` 用指定外观数据（不重打包就能调参）；`-sanctuaryLook off` 退回原版，用于同包对照。
- `-sanctuaryLookProbe x,y,z[;x,y,z]` 把包围盒包含该点的渲染器、材质和着色器写进日志。
- `-sanctuaryLookUncapped` 每帧关垂直同步、不限帧率（不改存档设置），给帧时间对照用。

## 帧时间对照（2026-12-17，p1-perf2，开发机 macOS 窗口 1280×720，非目标机）

开/关交替各两轮，中位数 / p95（ms）：

| 机位 | 开 1 | 关 1 | 开 2 | 关 2 |
|---|---|---|---|---|
| 01 夜街 | 10.0 / 119 | 3.8 / 60 | 8.3 / 109 | 8.2 / 83 |
| 05 水庭 | 1.9 / 37 | 4.6 / 31 | 2.5 / 45 | 4.8 / 29 |
| 08 长梯 | 2.9 / 32 | 2.8 / 11 | 3.9 / 37 | 2.9 / 27 |
| 21 | 2.1 / 29 | 4.8 / 28 | 5.6 / 30 | 5.0 / 30 |
| 25 | 2.6 / 10 | 2.1 / 10 | 3.3 / 13 | 3.3 / 18 |
| 31 | 4.9 / 28 | 4.3 / 24 | 5.3 / 30 | 5.7 / 28 |
| 42 水庭底 | 4.7 / 28 | 4.6 / 28 | 5.2 / 30 | 6.4 / 18 |
| 47 | 5.6 / 29 | 5.9 / 30 | 5.9 / 31 | 8.0 / 20 |

结论：中位数开关差在两轮波动之内，看不出新外观的稳定开销；p95 两边都有 ~30 ms 尖峰，是窗口模式不锁帧的节奏问题。锁 60 Hz 时两边全部机位中位数 16.7 ms、p95 ≈ 17.6 ms（夜街 25 ms，开关相同）。**Windows 中端目标机尚未实测。**

## 走动录像

`Tools/BuildTour/c7_cine_v2_walk_court.json` 用原玩家走位，从夜街穿门洞，经平台和长梯下到水庭地面，再环视两侧拱廊。播放器加 `-record <目录>/video -recordFps 30` 按固定步长存帧，再用 ffmpeg 编码。

- 新外观：`Builds/SanctuaryCineV2/walk/court_walk_v2.mp4`
- 原版和新外观左右对照：`court_walk_pair.mp4`。原版按帧数比例压到同样的 32 s，没有逐段对齐，个别段落左右会有相位差。
- 录像没有声音，也不代表运行性能。
