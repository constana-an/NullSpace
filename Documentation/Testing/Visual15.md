# NULL SPACE V15 · 《折痕》的票角与裁口

[试玩《双票》](../../Builds/Visual15/v15.0-r2/04-双票.command) · [试玩《光路剪切》](../../Builds/Visual15/v15.0-r2/05-光路剪切.command) · [看 17 组实机对照和两段录像](../../Builds/Visual15/Evidence/paper-75775e1c/Review/index.html)

2026 年 12 月 13 日，从 `main` 的 `75775e1c` 开始。保留 V14 r1 和 V15 r1 的实机证据，本轮候选为 V15 r2。远处的票面虚线闪动减轻，近看能分清折起的纸角和纸背。剪开后，两侧都留下连续的切边。开口和穿门时仍有长帧。

## 双票

[走近纸门、折开再回头，约 13 秒](../../Builds/Visual15/Evidence/paper-75775e1c/Review/r2-film.mp4) · [纸角近景](../../Builds/Visual15/Evidence/paper-75775e1c/Review/r2-ticket-detail.png) · [票孔计数](../../Builds/Visual15/Evidence/paper-75775e1c/holes.csv)

票面保留印刷黑边和原有配色。折角的两端仍贴着纸面，尖端抬起，内侧露出暖色纸背。票下方加一条窄阴影。每个房间的票面仍合用一张网格和一种材质。

用正面、斜看、折后回望、两孔、三孔和四孔六个机位看左右两张票。三版的深色轮廓计数均与设定一致。斜看时，较远的票孔在 1080p 画面中仅宽 9 像素。三孔票位于高处，对照页用站在地面仰视的镜头，另存的悬空机位没有用于计数。录像中脚本直接配对折门，随后按 W 穿门，确认抵达 Room_R，再把镜头对准门口。这组检查不涉及新玩家能否独立解谜。

### 远处慢转

在同一站位从 177° 开始，每帧向右转 0.06°。按项目 `measure-detail.py` 的方法找出连续转动的帧，再按视角位移追踪左右两条虚线。每条取 13 × 64 像素，共 88 组三帧。若中间帧比前后两帧都亮或都暗超过 20 级，就计为一次孤立亮暗变化。表中亮度按 0 至 255 计。

| 版本 | 虚线 | 相邻帧平均绝对误差 | 相邻帧相差超过 30 级 | 孤立亮暗变化 |
| --- | --- | ---: | ---: | ---: |
| [V14 r1](../../Builds/Visual15/Evidence/paper-75775e1c/v14-pan.csv) | 6 段 | 6.49 | 8.80% | 4.78% |
| [V15 r1](../../Builds/Visual15/Evidence/paper-75775e1c/r1-pan.csv) | 4 段，加宽 | 6.86 | 8.94% | 4.21% |
| [V15 r2](../../Builds/Visual15/Evidence/paper-75775e1c/r2-pan.csv) | 4 段，保留实色中心，边缘渐变到纸色 | 3.79 | 0.80% | 1.04% |

r1 的平均误差上升，因此没有采用。与 r1 相比，r2 只改虚线，用顶点颜色做边缘过渡。数据来自固定 30 fps 的 JPEG 录像，包含压缩和重采样误差，适用范围限于[这段转身](../../Builds/Visual15/Evidence/paper-75775e1c/film.json)和[这两块取样区域](../../Builds/Visual15/Evidence/paper-75775e1c/pan.py)。其他距离和分辨率仍可能出现闪动。

## 光路剪切

[走近、按住、剪开，约 16 秒](../../Builds/Visual15/Evidence/paper-75775e1c/Review/r2-motion.mp4) · [剪开后斜看](../../Builds/Visual15/Evidence/paper-75775e1c/Review/r2-edge-side.png) · [从另一侧回看](../../Builds/Visual15/Evidence/paper-75775e1c/Review/r2-edge-reverse.png)

- 首次看到虚线纸板时，底部提醒剪开后无法撤销。对准后，中心显示当前绑定的按键和 0.8 秒的按住时长，进度环留在准星旁。松手取消时，虚线恢复。完成剪切后，首次提醒消失。另等 18 秒让提醒到期，确认[中心仍有不可撤销的提示](../../Builds/Visual15/Evidence/paper-75775e1c/Review/r2-timeout-expired.png)。
- 《光路剪切》的两道墙面开口各有两侧，沿上方和左右两边补上纸背、黑边与窄投影。裁口随剪开和重置一起切换。没有在门槛、地板和天花板上加纸条。用 E 中途松开，再按住剪开，按 W 走到 Room_G，检查两侧。
- 《折痕》中另一处首次提示在 `Level_C3_C1_MeasureTwice`。低头对准地板时，[中心按键文字会短暂盖住一小段虚线](../../Builds/Visual15/Evidence/paper-75775e1c/Review/r2-hatch-held.png)。该机位已验证松手取消。其他章节沿用原有提示。

## 帧时

Apple M3，Metal，Unity 6000.3.28f1，macOS Release，1920 × 1080，SMAA High，vSync=1。每版每关六次独立启动，逐组交换先后，全程不录屏、不截图。第 1 次单列，其余五次取中位数。单位为毫秒。

| 路线与指标 | V14 第 1 次 | r2 第 1 次 | V14 复跑 | r2 复跑 | V14 六次最大值 | r2 六次最大值 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 双票 P95 | 6.18 | 6.16 | 6.15 | 6.15 | 6.18 | 6.18 |
| 双票 P99 | 11.18 | 11.15 | 11.12 | 11.13 | 11.18 | 11.15 |
| 双票最长帧 | 44.32 | 44.51 | 44.27 | 44.48 | 64.18 | 45.07 |
| 光路剪切 P95 | 5.69 | 5.85 | 5.67 | 5.71 | 5.95 | 5.85 |
| 光路剪切 P99 | 10.56 | 11.07 | 10.67 | 11.06 | 11.08 | 11.10 |
| 光路剪切最长帧 | 55.65 | 61.19 | 55.62 | 55.59 | 61.01 | 66.72 |

[24 次原始计时](../../Builds/Visual15/Evidence/paper-75775e1c/timing.csv) · [逐次长帧与当时的脚本步骤](../../Builds/Visual15/Evidence/paper-75775e1c/spikes.csv) · [双票路线](../../Builds/Visual15/Evidence/paper-75775e1c/ticket-bench.json) · [光路剪切路线](../../Builds/Visual15/Evidence/paper-75775e1c/cut-bench.json)

《双票》超过 1/30 秒的帧从 14/22,344 变为 12/22,348。两版各有六次折开后的长帧和六次穿门长帧，V14 另有两次出现在回望时。《光路剪切》从 12/21,185 变为 12/21,174，剪开后和穿门时各六次。r2 最长的 66.72 ms 出现在第 5 次剪开后。开口稳定显示时，两版的 P95 中位数分别为 5.63 和 5.62 ms。没有有效 GPU 计时，现有数据无法确定尖峰来自哪一步。后续应分别量剪开动画结束、门内画面首次更新和穿门成本。

## 验证范围

- [r2 构建](../../Builds/Visual15/Evidence/paper-75775e1c/verify/build2.log)包含 52 个场景，构建和严格签名验证通过。8 个启动器通过脚本检查。用 04 和 05 两个入口实测英文、高对比度和减少运动模式。两个入口分别在 `NullSpace-Visual15` 下创建独立存档。
- 三版共 [34 次有效拍摄](../../Builds/Visual15/Evidence/paper-75775e1c/routes.csv)，136 张 1080p 截图，含 B2 折门闪光回归。最初的自动走门脚本在门槛处折返，超时脚本一度载入错误关卡，英文入口脚本一度使用旧目录。无效记录留在 `invalid/`，修正后重跑。
- [四关碰撞记录](../../Builds/Visual15/Evidence/paper-75775e1c/verify/fp-result.log)共 476 行，与 V14 一致。场景指纹中仅 F2 增加四个裁口渲染对象。T3 沿用原物体，网格细节另用实机图和测试核对。
- 项目[自动回归](../../Builds/Visual15/Evidence/paper-75775e1c/verify/auto.log)通过 EditMode 4,695 项、PlayMode 149 项，菜单和其他章节共 4 项慢速测试按配置跳过。另跑[折门和剪切专项](../../Builds/Visual15/Evidence/paper-75775e1c/verify/focused.log) 34 项，全部通过。新增测试[首轮失败](../../Builds/Visual15/Evidence/paper-75775e1c/verify/early/auto.log)，检查时只过了 0.5 秒，纸板动画需 0.6 秒。改为先确认两端剪开，再等两侧裁口出现，最后重置。重跑通过。打包后仅改了这项测试，玩家端代码与 r2 一致。
- [离线对照页](../../Builds/Visual15/Evidence/paper-75775e1c/Review/index.html)的 52 处本地引用通过检查。Chrome 在本机回环地址实测切换、[全屏拖动](../../Builds/Visual15/Evidence/paper-75775e1c/output/playwright/edge.png)、退出、原速与半速同步播放、暂停和 [390 像素窄屏](../../Builds/Visual15/Evidence/paper-75775e1c/output/playwright/mobile.png)。两段录像各抽查一次，同组两版的播放位置相差小于 1 ms。成片只裁掉首尾等待并统一到 1600 × 900，原始帧保留在证据目录。

试玩包、对照页和测试数据均保留在本机 `Builds/Visual15`，没有纳入 Git。V12 稳定版仍为 `v12.0-r8`。
