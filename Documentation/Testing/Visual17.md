# NULL SPACE V17 · 《雪宿》雪路与窗影

2026 年 12 月 13 日。基线为 main `080fcb2e` 的 V16 r2。[从雪宿试玩](../../Builds/Visual17/v17.0-r2/07-雪宿.command) · [拖动对照并同步看录像](../../Builds/Visual17/Evidence/inn-080fcb2e/Review/index.html) · [原始证据](../../Builds/Visual17/Evidence/inn-080fcb2e/)

## 庭院里的旧印，支路上的新印

庭院原来有 13 块深色斑，重叠的地方看起来像一条宽带。现在用两片贴地的雪面分开画冰道两侧，距冰界各留 1 厘米。旧脚印左右错开，走到门前向东弯。五盏石灯脚下多了一圈暖光，墙根和灯座旁的积雪靠明暗表现厚薄。地面高度和碰撞都没改。

[改前](../../Builds/Visual17/Evidence/inn-080fcb2e/base-fixed/track.png) · [改后](../../Builds/Visual17/Evidence/inn-080fcb2e/r2-fixed/track.png) · [灯下](../../Builds/Visual17/Evidence/inn-080fcb2e/r2-fixed/lamp.png)

[支路脚印](../../Builds/Visual17/Evidence/inn-080fcb2e/r2-steps/marks.png)由角色实际走出。脚本先穿过庭院和大厅，再到支路按住 W 走 1.18 秒，松手回看。普通和[低画质](../../Builds/Visual17/Evidence/inn-080fcb2e/r2-stepslow/marks.png)都能辨认五枚脚印。固定机位里的 `prints.png` 退到了灯座旁，不能用它判断脚印是否生成。

## 浴池里的金斑来自两层画面

[旧版](../../Builds/Visual17/Evidence/inn-080fcb2e/base-fixed/water.png)按 1.17 米重复画亮带。[r1](../../Builds/Visual17/Evidence/inn-080fcb2e/r1-fixed/water.png)按南墙五扇窗的实际位置和 1.5 米间距投影，远处淡出细窗棂，池沿也压暗了一些。水面右侧还漂着几排金斑。它们来自单独绘制的光斑。[r2](../../Builds/Visual17/Evidence/inn-080fcb2e/r2-fixed/water.png)让光斑与窗格共用窗心，只在倒影范围内微微发亮。蒸汽和解谜用的水面逻辑保持原样。

[同机位读数](../../Builds/Visual17/Evidence/inn-080fcb2e/pixels.csv)取自 1920 × 1080 截图，坐标从左上角算起，取样不含右边界和下边界。普通画质下的结果如下。

| 取样 | V16 r2 | V17 r1 | V17 r2 |
|---|---:|---:|---:|
| 池面右侧的暖色像素 | 1,614 | 1,640 | 0 |
| 其中至少 30 像素的连通区域 | 3 | 3 | 0 |
| 石灯下 / 远处雪地的红蓝通道差中位数 | 15 / 15 | 22 / 7 | 22 / 7 |
| 雪路亮度 P10 | 114.70 | 129.66 | 129.64 |

`water` 取 x 1420–1620、y 500–599，统计 R > 100 且 R − B > 15 的像素。低画质下连通区域也是 3、3、0。这个窗口只检查倒影外的金斑。`lamp` 取 y 570–625，分别看 x 910–1010 与 450–550。`track` 取 x 1190–1570、y 560–975，按 0.2126 R + 0.7152 G + 0.0722 B 读取截图明暗。飘雪、蒸汽和步幅随时间变化。

## 冰面闪动的来源

在 V16 r2 上交叉切换木框霜条亮度和裂纹位移，每种组合录一次。用 `Tools/Visual12/ice_ab.sh` 录制质量 98 的画面，以 `ice_calibrate.py` 对齐平移段，每种组合取 88 个连续三帧样本。[四组数据](../../Builds/Visual17/Evidence/inn-080fcb2e/ice/data/summary.csv) · [近端对比度](../../Builds/Visual17/Evidence/inn-080fcb2e/ice/data/near.csv) · [r2 复测](../../Builds/Visual17/Evidence/inn-080fcb2e/ice/r2data/summary.csv)

| 右段跳变率 | 保留裂纹位移 | 关闭裂纹位移 |
|---|---:|---:|
| 原亮度 | 0.376013% | 0.376013% |
| 调暗霜条 | 0.230843% | 0.230843% |

这组镜头里，调暗霜条后，右段上部从 1.063988% 降到 0.645123%，下部从 0.195241% 降到 0.125521%。但近端最低对比度也从 109.89 降到 31.02，已经测不出可靠的位移。空值不能当成零。V17 保留原冰面，r1 和 r2 的右段都是 0.376013%，近端位移 P95 仍为 0.299 像素。下一次优先试霜条边缘的抗锯齿，保留近端亮度。

## 运行与切章

两版都在 Apple M3 上用 Metal 运行，分辨率为 1920 × 1080，开启 SMAA High 和垂直同步，关闭录像。每轮为场内路线和切章各启动一个新进程，两版交替先跑，共 24 次。首轮数据见[对照页](../../Builds/Visual17/Evidence/inn-080fcb2e/Review/index.html)，下表取后五轮各指标的中位数，单位为毫秒。[所有帧时间](../../Builds/Visual17/Evidence/inn-080fcb2e/timing.csv) · [切章分段](../../Builds/Visual17/Evidence/inn-080fcb2e/handoff.csv)

| 操作 | V16 P95 | V17 P95 | V16 最长帧 | V17 最长帧 |
|---|---:|---:|---:|---:|
| 庭院静止 | 16.72 | 16.74 | 17.68 | 16.90 |
| 庭院转身 | 16.72 | 16.72 | 17.53 | 17.58 |
| 进大厅 | 16.72 | 16.74 | 17.65 | 17.60 |
| 回庭院 | 16.72 | 16.71 | 17.55 | 17.67 |
| 浴池静止 | 17.45 | 17.30 | 17.74 | 17.57 |
| 浴池转身 | 17.53 | 17.44 | 33.34 | 33.32 |
| 切入雪宿 | 33.28 | 17.54 | 199.98 | 200.01 |

浴池转身仍偶有 33 毫秒的帧。切章每轮只采到 28 或 29 帧，第二个慢帧就能明显改变 P95。最长帧仍约 200 毫秒。

从《致牛顿》白天终点选择继续，到《雪宿》首帧结束，V16 用了 660.4 毫秒，V17 用了 651.8 毫秒。六轮范围分别为 633.0–666.8 和 638.5–669.5 毫秒，不能据此判断提速。V17 从请求激活到旧场景卸载用了 483.0 毫秒，再到新场景加载完成用了 56.3 毫秒，随后到主相机开始渲染用了 109.9 毫秒。各段分别取中位数。加载完成到可移动的 74.8 毫秒包含多项初始化，不能全算给脚本的 `Start`。

## 哪些脚本挤在切章长帧里

另建开发包 `v17.0-dev1`，用 Profiler 录两次同一路线。按首次穿门视图的帧号定位到[第 376 帧](../../Builds/Visual17/Evidence/inn-080fcb2e/profiler/warm.txt)与[第 401 帧](../../Builds/Visual17/Evidence/inn-080fcb2e/profiler/trace.txt)。开发包有额外开销，只用来找耗时位置。下表记录主线程耗时，单位为毫秒。父项已包含子项。

| 主线程调用 | 第一次 | 第二次 |
|---|---:|---:|
| 整帧 | 242.0 | 228.6 |
| 场景整合 | 84.0 | 84.2 |
| 其中 RoomGraphManager.Awake | 31.1 | 30.4 |
| 其中旧场景卸载 | 22.1 | 22.0 |
| ScriptRunDelayedStartupFrame | 61.9 | 66.7 |
| 其中 PuzzleDirector.Start | 17.5 | 21.0 |
| 其中 SteamSystem.Start | 15.7 | 16.4 |
| 其中 SnowSystem.Start | 8.5 | 10.2 |

房间图初始化两次都触发 162 次 Mono 即时编译，用了 14.4 和 14.2 毫秒。解谜控制器启动时会添加音乐组件，仅 `SnowInnMusicDirector.Awake` 就用了 8.2 和 11.1 毫秒。蒸汽系统启动里的即时编译两次都用了 5.6 毫秒。下一轮先对照房间图相关方法的预热前后，再分别测音乐和蒸汽初始化。同步检查进门第一帧能否操作、声音何时响起、蒸汽何时可见。

## 复核与复现

- r1 和 r2 都经 Unity 构建并通过签名校验，均为零错误、零警告。r2 的 8 个启动器用独立的 `NullSpace-Visual17` 存档目录。用 [07 启动器实跑](../../Builds/Visual17/Evidence/inn-080fcb2e/r2-en-fixed/run.log)，同时打开英文、高对比度、减少动态和低画质。
- [r1 自动测试](../../Builds/Visual17/Evidence/inn-080fcb2e/verify/auto.log)通过 4,699 项 EditMode、121 项 PlayMode，跳过 77 项。另跑 65 项雪宿专项，全部通过。r1 筛选时用了文件名，漏掉文件内拆分的两个美术测试类，r2 已按类名补测。
- [r2 自动测试](../../Builds/Visual17/Evidence/inn-080fcb2e/verify2/auto.log)通过 4,699 项 EditMode、111 项 PlayMode。章节选择和菜单分组两项慢测不在本次范围内。[专项](../../Builds/Visual17/Evidence/inn-080fcb2e/verify2/focused.xml)覆盖 11 个类，83 项全部通过，包含黄昏至天亮的主线、支路、三幕光照、水桶、水面、落雪、冰道和脚印。自动测试和专项有重叠，未累加。
- [碰撞比对](../../Builds/Visual17/Evidence/inn-080fcb2e/fp2/)逐行检查雪宿主关 1,022 条、水面沙盒 46 条、脚印沙盒 31 条。r1、r2 与 V16 r2 均无差异。
- [固定镜头](../../Builds/Visual17/Evidence/inn-080fcb2e/fixed.json)和浴池录像直接将角色放到池边，绕过机关，日志出现目标不可达的提示。录像用 `-recordClean` 隐藏界面，只看画面。旧版带提示的原片留在 `base-bath`，对照页用同样隐藏界面的 `base-clean`。庭院取 239 帧、浴池取 308 帧，每秒 30 帧。[对齐记录](../../Builds/Visual17/Evidence/inn-080fcb2e/alignment.json)保留起始帧。两组录像都在浏览器实测半速同步播放，[390 像素宽的页面](../../Builds/Visual17/Evidence/inn-080fcb2e/output/playwright/mobile.png)无横向溢出。
- 初次试走时，脚本切到浴池后，系统仍判定角色在庭院，该次记录留在 `invalid/base-bench-ice`。正式路线回到庭院后再穿门进大厅，站稳后才切换浴池机位。
- 本机证据目录保留了 `bench.json`、`take.zsh`、`bench.zsh`、`profile.zsh` 和逐次日志。要重新汇总已有数据，在项目根目录运行以下命令。取样需安装 OpenCV 和 NumPy。

```sh
O=Builds/Visual17/Evidence/inn-080fcb2e
python3 "$O/stats.py" r2
python3 "$O/measure.py" "$O" base r1 r2
python3 "$O/review.py" r2
python3 Tools/Visual12/review_page.py --check "$O/Review/index.html"
```
