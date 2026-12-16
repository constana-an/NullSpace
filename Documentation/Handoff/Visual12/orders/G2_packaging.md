# G2　启动器、离线对照和计时表

按[共用边界](_common.md)复核 `Tools/Visual12/` 下的三个工具。原参考为 `Tools/Round8/package.py`、Visual11 的八个启动器和离线对照页。只处理下列工具及指定示例与报告。不启动真实游戏，不发布。

## 启动器

`package.py` 接收 `Builds/Visual12/<tag>/NullSpace.app`。校验版本与 `version.txt`，生成 `00-从主菜单继续试玩.command` 及七个分章入口。参数与 V11 一致，存档限制在 `~/Library/Application Support/NullSpace-Visual12`，菜单续玩、分章新档互不覆盖。V11 和玩家原档不变。

用 `python3 Tools/Visual12/package.py --selftest` 验证带空格路径、参数转发和重复生成。确认 `--dry-run` 不写文件。各启动器可执行并通过对应 shell 的语法检查。模拟程序结果与正式包启动分开记录。

## 离线对照

`review_page.py` 按脚本说明读取 JSON 清单，生成中文单页。媒体用相对路径，无外网或 CDN。白色分隔线支持拖动和方向键，录像能同步以 1×、0.5× 播放，CSV 给首次、复跑中位数和最差值。核对窄屏布局。

用可追溯的 V11 素材生成 `Builds/Visual12/Evidence/07-tools/example.html`，运行 `review_page.py --check` 验证 HTML 及相对链接。旧媒体缺失可用临时样本单测工具，标明未复核原版本。

## 计时表

`collect_timing.py` 读取 `Builds/Visual12/Evidence/**/run.log`。按 [RUNBOOK D](../RUNBOOK.md) 保留构建号、运行顺序、首次标记、路线哈希、开关、有效性、失效原因和相对路径。汇总切章 firstFrameMs、advance 最长帧、through=initial、loadedToCamera 及过门 sceneMs、inputMs、crossing 最长帧、street / court P95。无效样本保留但不计入统计。

原始 00-baseline 日志与 summary.csv 齐全时跑 `--selftest` 逐值比对。另用已知首次值、中位数和最差值检查失效样本不会污染结果。交 `Builds/Visual12/Evidence/07-tools/REPORT.md`，列出实际执行的检查和仍需用最终包复验的项目。
