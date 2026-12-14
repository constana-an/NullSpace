# 《借景》P5.1 独立试玩包

2026 年 12 月 14 日。开发基线为《借景》P5 正式美术提交 `dfa4f1bc`，Unity 6000.3.28f1。打包和测试使用本地隔离副本，未带入共享工作区里尚未提交的其他改动。

- [Mac 试玩包](../../../Builds/C8P51/Borrowed-Garden-P5.1-Mac.zip) · [玩家说明](../../../Builds/C8P51/玩家说明.txt)
- [首次试玩流程](C8_P51_TRIAL.md) · [离线观察页](C8_P51_OBSERVER.html) · [空白观察表](C8_P51_OBSERVATIONS.csv)
- [换档菜单](../../../Logs/C8P51/profiles.jpg) · [暂停菜单](../../../Logs/C8P51/pause.jpg) · [门楼](../../../Logs/C8P51/entry.jpg) · [塔前回望](../../../Logs/C8P51/tower.jpg)

## 场景和存档

[生成器](../../../Assets/_Project/Scripts/Editor/C8P0aBuilder.cs)从正式 JSON 生成 `C8_P51`，复用正式园林、A 至 H 窗、玩家预制体和塔坪判定。场景只在独立包内使用，不加入战役章节表。保留 `C8.1-d0b6f509c9b8edf03524faeb318772c1` 布局标识。P4.1 灰盒和原存档不变。

[独立试玩存档](../../../Assets/_Project/Scripts/Playtests/C8TrialProfiles.cs)保存在 `~/Library/Application Support/com.nullspace.c8p51/Playtests/`。每次选「新试玩」生成一个完整编号，保存为同名 JSON。暂停菜单显示前 8 位。「保存并换人」成功写入后才回到开场菜单，默认选中「新试玩」。有多份存档时，可点「切换存档」轮流选择，再点「继续试玩」。文件名、内容编号或布局不匹配时停用该档的继续按钮，保留原件。第一次写入若只留下完整的临时文件，下次可以从它恢复。

每次开局或续玩写一份 19 列的本机 TSV，文件名以完整编号结尾。可用[汇总脚本](../../../Tools/c8_trial_report.py)合并续玩段。在工程根目录执行以下任意一条。第三条读的是本轮自动走查样本。

```sh
python3 Tools/c8_trial_report.py --p51 > /tmp/c8-p51-runs.csv
python3 Tools/c8_trial_report.py --p51 --notes "$HOME/Downloads/C8-P51-观察记录.csv" > /tmp/c8-p51-observed.csv
python3 Tools/c8_trial_report.py Logs/C8P51/sample
```

不给目录和 `--p51` 时仍读 P4。用其他 Mac 的日志时，可以把 `--p51` 换成日志目录。按完整编号合并日志，按菜单编号匹配现场记录。缺号、重号或一份记录对应多个存档时停止合并。导出前请先核对菜单编号。

游戏计时截止首次到塔，不计暂停。各区按最近一次站稳的安全点累计，走在借来的桥上仍计入出发一侧。塔坪秒数在首次到达时为零。预览及切换次数包括进入取景和更改选项。同一次还景只计已生效的操作，不重复计回扣日志。提示时长按打开与关闭的实际时间差统计，缺少关闭事件的时长不计入。现场记录的推理、迷路和求助来自观察者，脚本不按停留时间推断。

## 夜园修改

原来从高廊斜看，夜园的深色墙只露出一条薄边。现在给夜楼加了侧墙、木格、基座、两翼和瓦顶。墙面改用专用的哑光外观材质，夜园的路面改用石铺地，水下镜像同步更新，倒景关闭投影。未新增相机、碰撞和固定通路。战役与试玩包共用[这轮美术修改](../../../Assets/_Project/Scripts/Editor/C8GardenArt.cs)。此前交付的 P5 战役压缩包未重打。

| 镜湖东岸 | 夜园侧面 | 高廊 |
| --- | --- | --- |
| [修改前](../../../Logs/C8P51/before/shore.jpg) · [修改后](../../../Logs/C8P51/plaster/shore.jpg) | [修改前](../../../Logs/C8P51/before/side.jpg) · [修改后](../../../Logs/C8P51/plaster/side.jpg) | [从东向西](../../../Logs/C8P51/plaster/high.jpg) · [从西向东](../../../Logs/C8P51/plaster/west.jpg) |

## 复测

Unity 菜单选 NULL SPACE → Levels → C8 P5.1 → Build Mac。也可以在没有其他进程占用该工程的情况下，从工程根目录执行以下命令。

```sh
set -eu
mkdir -p Logs
mkdir Logs/.verify.lock
trap 'rmdir Logs/.verify.lock' EXIT
/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" \
  -executeMethod NullSpace.EditorTools.C8TrialBuild.BuildArtTrial -logFile "$PWD/Logs/c8p51-build.log"
rmdir Logs/.verify.lock
trap - EXIT
python3 Tools/tests/test_c8_trial_report.py
SHARDS=1 FILTER='^NullSpace\.Tests\.PlayMode\.C8P51PlayTests\.' Tools/verify.sh play-only
```

## 验收

[构建日志](../../../Logs/C8P51/build.log)记录了独立场景 `C8_P51`。应用标识为 `com.nullspace.c8p51`，包含 arm64 和 x86_64。压缩包通过完整性检查，应用解压前后均通过本机签名验证。[SHA-256](../../../Logs/C8P51/sha256.txt) 为 `143ab2e9b1a8240688ef0e1e03d88e2de5fce59fd3465654f2f878a78a7d5ce6`。用解压后的成品带 `-autoplay` [无窗口启动](../../../Logs/C8P51/startup.log)，调试工具关闭，未启动自动走查，也没有写入试玩进度。检查后结束该进程。

[战役生成结果](../../../Logs/C8P51/campaign.tsv)、[试玩场景](../../../Logs/C8P51/trial.tsv)、[成品包](../../../Logs/C8P51/release.tsv)和 [QA 包](../../../Logs/C8P51/qa.tsv)的 792 个 BoxCollider 逐行一致，碰撞清单与 [P5](C8_P5_ART_RESULTS.md) 的 SHA-256 一致。

[QA 包](../../../Logs/C8P51/qa.log)单独加入键盘走查和截图，另用临时目录。先建两份存档，分别放梯、放桥，切回第一份确认梯子恢复。第三份从雨庭门外走到塔坪，经过 8 次借景、2 次还景和 1 次转向。第 107.17 游戏秒还亭，第 166.95 游戏秒到塔。[日志](../../../Logs/C8P51/route.log)记录到塔成功，保存未报错。[逐人报告样例](../../../Logs/C8P51/example.csv)来自加速自动输入，不能估算真人用时。

- [首次自动回归](../../../Logs/C8P51/auto.log)按 `BASE=dfa4f1bc SHARDS=3 EXHAUSTIVE=C8 Tools/verify.sh auto` 运行。初版菜单使用的“记”字不在内置字体中，[首轮 EditMode](../../../Logs/C8P51/initial/EditMode.xml) 因此失败。修正说明后重新构建，重跑[完整 EditMode](../../../Logs/C8P51/edit.xml)，4,707 项全部通过。[字体和双语复测](../../../Logs/C8P51/font.xml) 7 项也都通过。
- PlayMode [第一组](../../../Logs/C8P51/PlayMode-shard1.xml)、[第二组](../../../Logs/C8P51/PlayMode-shard2.xml)、[第三组](../../../Logs/C8P51/PlayMode-shard3.xml)共 1,063 项，934 项通过，0 项失败。C8 的 64 项全部通过。跳过的 129 项包括 116 项其他章节的慢测和 13 项需要额外指定输出的取证或截图用例。第 5 章井口测试通过，但用时 126 秒，超出[耗时审计](../../../Logs/C8P51/audit.log)的 20 秒标准，未调整该章测试分组。审计另提示两处圣殿测试引用的关卡没有同名 JSON。
- 三组 PlayMode 使用改字前的版本。改字后单独重跑 [P5.1 两项测试](../../../Logs/C8P51/profiles.xml)，全部通过。三份存档分别保留桥、梯和空窗，重载后逐一恢复语言与景物，战役进度文件和检查点内容不变。另测了仅留下临时文件及文件编号不匹配的情况。没有重跑整套自动回归。
- [报告脚本的 4 项测试](../../../Logs/C8P51/report-tests.log)通过。用 Playwright 检查[观察页](../../../Logs/C8P51/observer.png)的桌面及窄屏布局、切换人员、暂停计时、重复编号提醒、刷新和导出。另用两条模拟记录对照三份 QA 存档，确认能按编号匹配，未匹配的存档保留空白现场字段。

## 仍待验证

尚未有新玩家用这版独立试玩包完成观察。下一轮先看雨庭和竹院能否独立通过，再判断还亭和认路是否需要调整。塔坪回望时左侧还能看见远处方形体块和部分建筑底面，列入后续美术精修。没有调整谜题、提示强度或音效，未重新烘焙静态光照。本次未复测性能、Intel 真机和手柄，未做苹果公证。
