# NULL SPACE V18 · 从《致牛顿》进入《雪宿》

2026 年 12 月 13 日。基线为 main `da3d5dc0` 的 V17 r2。要复现切章，请[从《致牛顿》开始](../../Builds/Visual18/v18.0-r3/06-致牛顿.command)，走白天结局，在章末选择继续。[直接进《雪宿》](../../Builds/Visual18/v18.0-r3/07-雪宿.command)可核对独立加载，但不会经过房间图预备流程。

[切换指标、查看同机位画面](../../Builds/Visual18/Evidence/handoff-da3d5dc0/Review/index.html) · [原始日志与脚本](../../Builds/Visual18/Evidence/handoff-da3d5dc0/)

## 玩家要等多久

第三轮在同一台 Apple M3 上交替运行 V17 r2、V18 r2 和 V18 r3。每组独立启动六次，下表取后五次的中位数，时间单位为毫秒。首轮和逐次结果见[第三轮数据](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r3/timing.csv)。三组都用 Metal、1920 × 1080、SMAA High、垂直同步和独立存档。计时期间关闭录像，不开 Profiler，不同时跑编辑器测试。

| 指标 | V17 r2 | V18 r2 | V18 r3 |
|---|---:|---:|---:|
| 点击继续到雪宿首帧结束 | 673.1 | 622.9 | 619.0 |
| 请求加载到首次接受移动输入 | 631.4 | 586.8 | 581.1 |
| 入口最长帧 | 183.24 | 166.68 | 166.67 |
| 入口 P95 | 17.13 | 17.54 | 17.63 |
| 请求激活到卸载旧场景 | 497.8 | 485.1 | 485.1 |
| 卸载到新场景加载完成 | 58.2 | 33.2 | 33.0 |
| 加载完成到主相机开始渲染 | 113.1 | 99.2 | 97.9 |

r3 六次首帧等待都比同轮 V17 短。两组中位数相差 54.1 毫秒，约 8%。入口最长帧仍有 166.67 毫秒，P95 略升。r3 第四、五次的入口 P95 都在 33 毫秒左右，进门仍能察觉停顿。各阶段分别统计，不能直接相加，也不能把整段收益都归给某一个改动。

## 三次试验

**r1 先建房间图。** V12 批量预编译 Mono 方法曾引起崩溃和卡死。这次只在点继续、异步加载已经开始后，把与雪宿场景相同的 JSON 字符串交给一个后台任务，执行原有的解析、校验、建图和门牌命名。主线程仍负责绑定场景对象。任务尚未完成、输入不符、直接进关或场景带额外平台时，都走原流程。结果只取一次，主线程不等后台任务。

[第一轮](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r1/timing.csv)用同一个 r1 包比较 `-noinnprep` 和默认设置。卸载至加载完成从 57.4 降到 33.3 毫秒，点击到首帧从 654.8 降到 631.9 毫秒。入口最长帧分别为 183.23 和 183.24 毫秒。

**r2 把融冰特效分到多帧。** 进门时先保留四块冰的外观、碰撞、规则和蒸汽出口。淡入开始约 0.15 秒后，每帧为一块冰创建裂纹、滴水、雾气和碎片。提前恢复融冰进度或触发融化时，先补齐相应特效。沙盒保留原先的初始化顺序。

[第二轮](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r2/timing.csv)中，r2 与同包的 `-eagerinnfx` 相比，入口最长帧从 183.36 降到 166.69 毫秒，但入口 P95 从 17.34 升到 32.68 毫秒。以首次门内景捕获为第 0 帧，六次都在第 9 到 11 帧之间出现超过 25 毫秒的帧。

**r3 提前生成蒸汽图集。** 第一块冰原本要现场算四张 96 × 96 的雾团。现在场景生成器调用原来的像素算法，把一张 192 × 192 的 RGBA32 图集交给四块冰共用。生成物在已忽略的材质目录内。缺少贴图时仍能现场生成。蒸汽出口、音乐和冰面着色器没有改动。

第三轮交替复跑时，r2 在第 9 到 11 帧的停顿重现了 6/6 次，r3 为 0/6。r3 在第 2、4、6 帧等位置仍有慢帧。入口只有约 60 个样本，几个慢帧就能改变 P95，不能据此推算整关的流畅度。

## 到场检查与计时边界

- [r3 到场检查](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r3/check.log)与正式计时分开。脚本在首帧结束后的下一次更新开始观察。默认设置下，蒸汽表现组件已就绪，四块冰都保持碰撞，第 13 帧检测到四套滴水组件，用时 225.5 毫秒。第 16 帧测得背景音乐源正在播放且音量大于 0.002，用时 277.4 毫秒。同时加 `-noinnprep -eagerinnfx` 时，滴水组件一开始就在，音乐检测为 246.8 毫秒。两组各一次，只检查组件状态，未测扬声器实际出声时刻。
- [默认进门画面](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r3-check-on/arrival.png)与[关闭两项后的画面](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r3-check-off/arrival.png)都保留了门内景和章节标题。庭院和浴池另走固定机位，浴池的脚本直接定位会触发目标不可达提示。该镜头只看窗影和蒸汽。
- 全部三轮共 54 次计时。每轮每组独立启动六次，覆盖三组配置的六种运行顺序。以 `[Tour] transition` 记录点击到首帧结束，用 `Room_GATE` 区间的最大帧时间核对入口停顿。[r1 第四次](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r1-on-04/run.log)的长帧在门内景捕获后第二帧才上报，`advance` 只记到 33.33 毫秒，入口实测 166.71 毫秒。[r2 第四次仅预备房间图](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r2-graph-04/run.log)也晚报了一帧。两次都保留原始读数。GPU 计时不可用。

## 开发包定位

[第一次](../../Builds/Visual18/Evidence/handoff-da3d5dc0/profiler3/warm.txt)和[第二次](../../Builds/Visual18/Evidence/handoff-da3d5dc0/profiler3/trace.txt)分别取 r3 的第 401、402 帧。按首次门内景捕获定位，记录主线程耗时。下表单位为毫秒，父项包含子项。开发包的绝对耗时不能代替上面的发行包计时。

| 调用 | V17 两次 | V18 r3 两次 |
|---|---:|---:|
| 场景整合 | 84.0 / 84.2 | 57.3 / 56.9 |
| 其中 RoomGraphManager.Awake | 31.1 / 30.4 | 4.1 / 2.0 |
| 其中卸载旧场景 | 22.1 / 22.0 | 21.2 / 22.0 |
| ScriptRunDelayedStartupFrame | 61.9 / 66.7 | 47.1 / 51.8 |
| 其中 PuzzleDirector.Start | 17.5 / 21.0 | 15.7 / 22.2 |
| 其中 SteamSystem.Start | 15.7 / 16.4 | 2.3 / 2.3 |
| 其中 SnowSystem.Start | 8.5 / 10.2 | 8.0 / 8.4 |

[r2 的第一次](../../Builds/Visual18/Evidence/handoff-da3d5dc0/profiler/warm-25.txt)与[第二次](../../Builds/Visual18/Evidence/handoff-da3d5dc0/profiler/trace-25.txt)采样中，创建第一块冰的特效分别用了 13.5 和 13.3 毫秒。r3 按 25 毫秒筛选整帧，第一次未命中这一帧，第二次仍有一帧用时 25.5 毫秒，其中特效创建占 4.5 毫秒。这个结果只说明开销降低，不能保证每次都赶得上刷新。

解谜控制器启动时仍会添加音乐组件，r3 两次 `SnowInnMusicDirector.Awake` 分别用了 5.4、14.4 毫秒。本轮保留原播放时序。下一轮建议先拆开量音源创建、音乐合成任务入队和首个片段上传，再看门内景连续捕获的时间。两者分开试，复查入场后第一秒的慢帧和音乐起点。

## 交付检查

- r1、r2、r3 均由 Unity 6000.3.28f1 在本机构建并通过签名校验。r3 包含 52 个场景，构建零警告、零错误。8 个启动器通过打包自检，使用独立的 `NullSpace-Visual18` 存档目录。另用 [07 启动器](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r3-en-fixed/run.log)实跑英文、高对比度、减少动态和性能画质。
- [r3 自动回归](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r3/auto.log)通过 4,699 项 EditMode 和 878 项 PlayMode，零失败。PlayMode 另有 119 项按慢测或取证条件跳过。三份分片结果在同目录，临时工程副本已清理。
- [r3 专项](../../Builds/Visual18/Evidence/handoff-da3d5dc0/r3/focused.xml)共 9 个类、39 项，全部通过，覆盖白天结局连续点两次继续、房间图连接、提早融冰和复冻、蒸汽与音乐、黄昏到天亮的主线和支线。新测试还检查四块冰共用同一贴图，并逐像素比对原算法输出。专项与自动回归有重叠，未累加。
- 对照页 17 个本地引用已校验。浏览器实测五项计时、截图切换和拖动，见[手机宽度](../../Builds/Visual18/Evidence/handoff-da3d5dc0/output/playwright/chart.png)与[桌面宽度](../../Builds/Visual18/Evidence/handoff-da3d5dc0/output/playwright/desktop.png)。
- 如需复核统计，可在本机工程根目录重读实测日志。脚本和前后证据均保留在 Builds 下，不纳入 Git。

```sh
O=Builds/Visual18/Evidence/handoff-da3d5dc0
python3 "$O/stats.py" r1
python3 "$O/stats2.py" r2
python3 "$O/stats3.py" r3
python3 "$O/review.py"
python3 Tools/Visual12/review_page.py --check "$O/Review/index.html"
```
