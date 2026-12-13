# NULL SPACE V16 · 《致牛顿》夜厅与穹顶

[试玩《致牛顿》](../../Builds/Visual16/v16.0-r2/06-致牛顿.command) · [13 组同机位对照和两段同步录像](../../Builds/Visual16/Evidence/dome-fb42d44b/Review/index.html)

从镜台转身，两排黄铜刻度指向南门。刻度止于桥头，石缝旁的冷光延伸到门前平台。月门在左侧，门旁有三道锁印。r2 还修复了自动抬头时夜空突然变白的问题。

**闪光提示**　对照页默认显示转身回望。第二段的旧版画面有大面积明暗闪烁，对闪光敏感请跳过。

## 夜空为什么会变白

月门通往夜厅，南门预览的是白天的大厅。更新门内画面时，游戏临时把大厅切成白天。旧版结束预览时先恢复穹顶，穹顶按当时的白天状态设置天空和环境光，随后大厅才切回夜晚。预览每帧拍一个面，连续六帧就可能看见一整段白天的天空。游戏时钟仍在夜晚。

r2 在同一帧先还原大厅，再还原穹顶。开顶前也恢复天光。新增 PlayMode 测试在等待和播放中分别拍一次南门预览，核对预览里的白天、玩家的夜晚和预览结束当帧的天光。

| 实机版本 | 抬头前 28 帧亮闪 | 动画内 294 帧亮闪 | 动画内最大相邻帧亮度差 |
| --- | ---: | ---: | ---: |
| [V15 画面基线](../../Builds/Visual16/Evidence/dome-fb42d44b/base-luma.csv) | 1 | 23 | 219.25 |
| [r1 局部反光](../../Builds/Visual16/Evidence/dome-fb42d44b/r1-luma.csv) | 6 | 24 | 218.71 |
| [r2 同帧恢复](../../Builds/Visual16/Evidence/dome-fb42d44b/r2-luma.csv) | 0 | 0 | 5.90 |

[取样脚本](../../Builds/Visual16/Evidence/dome-fb42d44b/flash.py)以相机接管时刻乘 30 并取整，检查随后 9.8 秒。按原始 JPEG 的 1/8 尺寸读取 240 × 135 灰度图，取横向 [12, 228)、纵向 [6, 88) 的均值，超过 135 计一帧。脚本检查每一帧，另抽看亮闪位置的原图。这个阈值只用于这条路线。抬头与回望[分别对齐](../../Builds/Visual16/Evidence/dome-fb42d44b/alignment.json)，只裁片头片尾，原始逐帧录像留在各版的 `*-film/movie`。

## 回望南桥

只给 H1 夜间的南桥、入口和地面黄铜增加反光。桥宽和桥头位置取自固定桥，门框取南门与月门的位置。没有加灯、改曝光或改动谜题光路。镜台上的摇柄、坑壁刻度和穹顶保留原材质亮度。

| 回望取样区 | 基线 | r2 | 35% 模拟基线 | 35% 模拟 r2 |
| --- | ---: | ---: | ---: | ---: |
| 桥沿 | 42.38 | 80.12 | 22.40 | 46.76 |
| 黄铜刻度 | 82.84 | 145.16 | 48.52 | 88.76 |
| 中缝旁 | 44.09 | 55.72 | 23.50 | 31.01 |
| 南门内缘 | 110.78 | 118.22 | 66.56 | 71.36 |
| 深坑 | 1.00 | 1.00 | 0.35 | 0.35 |
| 右墙 | 19.59 | 19.59 | 7.83 | 7.83 |

[区域数据](../../Builds/Visual16/Evidence/dome-fb42d44b/regions.csv)和[坐标](../../Builds/Visual16/Evidence/dome-fb42d44b/measure.py)使用同一组像素。黄铜按基线颜色选取。逐像素把 sRGB 转为线性值，按 0.2126、0.7152、0.0722 加权，再转回 0–255 取中位数。低亮度模拟先在线性空间乘 0.35。未改系统亮度，仍待玩家在低亮度实屏上找路。

[固定机位](../../Builds/Visual16/Evidence/dome-fb42d44b/frames.csv)中，仰视穹顶取样区中位数均为 40.34。白天回望和入夜后再回到白天的回望，整帧每通道平均绝对差分别为 0.0013 和 0.0002。共用着色器的《双票》五个机位有四个逐像素相同，另一个平均差 0.19。

## 分段计时

Apple M3，Metal，Unity 6000.3.28f1，macOS Release，1920 × 1080，SMAA High，vSync=1。以本地 main `fb42d44b` 为起点。原版缺少分段计时和夜厅快照指令，另打 `v16.0-base`，只加了[采集指令及测试](../../Builds/Visual16/Evidence/dome-fb42d44b/instrument.patch)。原 V15 r2 也单独跑了白天截图和[整条夜线](../../Builds/Visual16/Evidence/dome-fb42d44b/v15-auto/run.log)。

[路线](../../Builds/Visual16/Evidence/dome-fb42d44b/bench.json)恢复三把锁后从 D1 按 W 进月门。进厅后定点触发穹顶，原地停留，转头看镜，按 E 握住摇柄，按 D 转动，再按 E 松手。回望后移到 E3，放大到两倍，通过房间图连接 E3 和 E4，最后从 S4 按 W 经南门回到白天。连接段不含选门界面。完整自动通关另跑，不用快照代替解题。

[12 次计时](../../Builds/Visual16/Evidence/dome-fb42d44b/timing.csv)按组交换启动顺序，计时期间没有录像或截图。每版首跑单列，复跑取其余五次的中位数。表内每格从左到右为基线、r2，最慢帧覆盖六次。时间单位为毫秒。镜面次数为所有镜面的实际渲染次数除以该段帧数。

| 动作 | 复跑 P95 | 复跑最长帧中位数 | 六次最慢帧 | 复跑每帧镜面次数 |
| --- | ---: | ---: | ---: | ---: |
| 入夜 | 17.44 → 16.99 | 33.35 → 33.36 | 33.67 → 33.37 | 1.95 → 1.95 |
| 穹顶 | 17.34 → 17.12 | 33.36 → 33.33 | 33.43 → 33.55 | 1.03 → 1.03 |
| 原地 | 16.81 → 16.81 | 17.63 → 17.67 | 33.49 → 33.39 | 未计数 |
| 转头看镜 | 16.95 → 16.77 | 17.61 → 17.66 | 33.44 → 33.29 | 1.00 → 1.00 |
| 转动镜柄 | 16.96 → 17.12 | 33.28 → 33.31 | 34.33 → 34.12 | 0.16 → 0.16 |
| 回望 | 17.25 → 17.66 | 17.61 → 17.81 | 17.85 → 17.87 | 未计数 |
| 连接 | 17.60 → 17.60 | 17.87 → 33.30 | 33.48 → 33.39 | 0.00 → 0.00 |
| 回昼 | 16.77 → 16.75 | 49.99 → 50.01 | 50.03 → 66.71 | 2.00 → 1.74 |

房间系统用 `forceRenderingOff` 隐藏镜面后，r2 跳过它的反射渲染，恢复显示时立即刷新。回到白天时每帧少渲染约 13%。入夜时仍接近每帧两次，大厅可见列表里还有下层 D2。转头看镜时维持每帧一次。连接段没有提交镜面渲染，连接后最长帧的复跑中位数从 17.87 增至 33.30 ms。

[第 2 次回昼](../../Builds/Visual16/Evidence/dome-fb42d44b/r2-02/run.log)从 S4 穿入 H1 后，第 2,177 帧用时 66.71 ms。该段观测到的单次镜面提交最多 0.587 ms。这个数只计 CPU 调用，设备未回报 GPU 时间，无法据此判断长帧成因。回昼最长帧的复跑中位数接近 50 ms，不能说停顿已解决。下一次拆开测大厅材质切换、门内预览和穿门当帧的开销。

## 交付检查

- [构建与签名](../../Builds/Visual16/Evidence/dome-fb42d44b/verify2/build2.log)通过。52 个场景，8 个启动器。实际运行 06 入口验证了[英文、高对比度和减少运动](../../Builds/Visual16/Evidence/dome-fb42d44b/r2-en-clear/run.log)，进度放在独立的 `NullSpace-Visual16` 目录。
- 首次构建因墙面标记的光照记录失效而停止。按工程流程运行 `NULLSPACE_GLYPH_FILLS=remeasure Tools/verify.sh edit`。23 个标记只更新了校验键，[昼夜颜色逐项一致](../../Builds/Visual16/Evidence/dome-fb42d44b/verify/glyph.log)。随后构建读回全部 23 条记录。
- [r2 自动回归](../../Builds/Visual16/Evidence/dome-fb42d44b/verify2/auto.log)通过 EditMode 4,698 项和 PlayMode 185 项，零失败。4 项取证工具、2 项其他章节慢档按配置跳过。[同帧恢复和镜面停更测试](../../Builds/Visual16/Evidence/dome-fb42d44b/verify2/PlayMode.xml)都通过。r1 的[专项回归](../../Builds/Visual16/Evidence/dome-fb42d44b/verify/focused.log)另有 36 项通过，耗时审计提醒既有落井测试用了 38 秒。
- 完整日夜路线从白天开始。V15 r2、[V16 r1](../../Builds/Visual16/Evidence/dome-fb42d44b/r1-auto/run.log)、[V16 r2](../../Builds/Visual16/Evidence/dome-fb42d44b/r2-auto/run.log)依次用时 595.7、598.1、602.2 秒，都拿到五颗星、零跌落。通关与回归有并行，V15 还出现过失焦，这些时间只作通关记录。
- [碰撞对比](../../Builds/Visual16/Evidence/dome-fb42d44b/verify2/fp-result.log)与 V15 一致。《致牛顿》762 行，《双票》139 行。对照页[本地引用检查](../../Builds/Visual16/Evidence/dome-fb42d44b/verify2/review-final.log)通过，Chrome 实测了[低亮度全屏](../../Builds/Visual16/Evidence/dome-fb42d44b/output/playwright/dim-final.png)、[窄屏布局](../../Builds/Visual16/Evidence/dome-fb42d44b/output/playwright/mobile-final.png)和[半速同步](../../Builds/Visual16/Evidence/dome-fb42d44b/output/playwright/back.log)。

[实机证据目录](../../Builds/Visual16/Evidence/dome-fb42d44b/)保留本机的构建日志、脚本、原始录像、截图、测试结果和失败记录。构建与证据目录由 Git 忽略。稳定试玩包仍为 V12 r8。
