# G2（GPT）· V12 第 07 步工具：试玩包启动器、离线对照页

先读 `_common.md`。在主工作区 `~/Dev/NullSpace` 直接工作（只新建下列文件，不碰别的），不提交。报告写 `~/Dev/NullSpace/Builds/Visual12/Evidence/07-tools/REPORT.md`。

参考：`Tools/Round8/package.py`、`Builds/Visual11/*.command`（8 个启动器）、`Builds/Visual11/Review/NullSpace-V11.html`（离线对照页：拖动白线对比、同步慢放录像）、`Documentation/Testing/Visual11.md`。

1. `Tools/Visual12/package.py`：输入一个已构建的 `Builds/Visual12/<tag>/NullSpace.app`，产出 `Builds/Visual12/<tag>/` 下的 `00-从主菜单继续试玩.command` 和按章节的启动器（参数与 V11 的相同，但存档目录改成独立的 `~/Library/Application Support/NullSpace-Visual12`，不碰 V11 / 用户存档），每个启动器 `bash -n` / `zsh -n` 通过、可执行、路径带空格安全；写 `version.txt` 校验。加 `--dry-run`。
2. `Tools/Visual12/review_page.py`：根据一个 JSON 清单生成**离线单文件**对照页（图片 / 视频用相对路径引用，不联网，无外部 CDN）：
   - 同机位前后图的拖线对比（白线可拖，键盘左右也能动）；
   - 两段录像同步播放，可切 1× / 0.5×；
   - 若干 CSV 渲染成表格（首跑、复跑中位数、最差值）；
   - 中文页面，窄屏不破版。
   清单格式你来定（写在脚本 docstring 里），并附一个用 V11 现有素材（`Builds/Visual11/Review/*`）生成的示例 `Builds/Visual12/Evidence/07-tools/example.html` 来证明能用（用浏览器无关的方式自检：HTML 解析、所有相对链接存在）。
3. `Tools/Visual12/collect_timing.py`：把多个 `Builds/Visual12/Evidence/**/run.log` 汇总成 RUNBOOK D 节要求的表（构建号、运行顺序、是否首次、开关、有效性、无效原因、日志相对路径，以及切章 firstFrameMs / advance 最长帧 / through=initial / loadedToCamera，过门 sceneMs / inputMs / crossing 最长帧 / street、court P95）。可参考已有的 `Tools/Visual12/summarize.py`（可以重写替代它）。用 `Builds/Visual12/Evidence/00-baseline` 自测。
