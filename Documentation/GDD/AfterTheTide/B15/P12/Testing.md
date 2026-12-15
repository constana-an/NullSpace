# B15 复测

## 本轮结果

|环境|通过项|记录|
|---|---|---|
|Unity 编辑器|177 / 177，含旧通关档、章节顺序、解锁和进度|[EditMode.xml](QA/EditMode.xml)|
|Unity PlayMode，Metal|4 / 4，含庭院按钮转场、旧档恢复和新游戏确认|[PlayMode.xml.gz](QA/PlayMode.xml.gz)|
|解压后的 Mac 程序，Apple M3|8 / 8，每项重新启动程序|[Mac.log](QA/Mac.log)|
|窗口模式，1600 × 900|3 次启动，共 7 张实机截图|[实机画面](Notes.md)|
|通关成绩|先走主线，再走支线，累计 2 次通关，最佳 38 次操作|[Record.json](QA/Record.json)|

[构建记录](QA/Build.log)对应的 Mac 包包含 arm64 和 x86_64。解压后逐文件对照构建目录，并通过本地签名校验。Intel Mac 尚未实测。无图形模式下有一项旧档测试因渲染纹理初始化失败而中断，表中 PlayMode 结果取自启用 Metal 后的完整复跑。

本轮构建和测试使用独立工程副本。构建期间主工程另有《借景》的桥梁改动。同步时保留了新增测试，B15 包和表中结果只覆盖创建副本时的庭院版本。

## 手动检查

1. 用全新的 B15 普通档打开标题画面。在章节列表查看《退潮之后》，确认未通过《借景》时不能进入。
2. 通过《借景》后先回标题画面。查看第九章再返回，点“继续”，应回到庭院。在暂停菜单选“下一章 · 退潮之后”，应从住宅出发。
3. 到咖啡馆放下海墙，等操作结束。暂停，按 B 回标题画面，关闭游戏。再次打开后点“继续”，应回到咖啡馆，海墙保持放下的状态。
4. 完成双塔对光，拉闸后走过海床，推开红门回到正午。按 B 返回，查看第九章成绩。再次点“继续”应回到结局，通关次数不变。
5. 按 F6 回到拉闸前，看一次退潮。按 F5，主线仍在正午咖啡馆。回到标题画面，从章节列表重新进入，确认回到住宅，旧成绩保留。
6. 单独测试 F9。记下普通档的“继续”位置，在标题画面按 F9。推进到另一个检查点，退出整个应用。再次打开，普通档的“继续”位置应不变。

## 工程复测

使用 Unity 6000.3.28f1。请在与 B15 对应的 NullSpace 工程副本中复测。源码包按工程根目录排列，含章节和本轮修改的主游戏文件，不包含完整主游戏。源码清单见 [Files.txt](QA/Files.txt)，其中 `Assets/ATTReview/P12` 包含场景和脚本。

- 在 Test Runner 的 EditMode 中运行 [编辑器记录](QA/EditMode.xml)列出的测试。新测例在 `TideCampaignTests`。
- PlayMode 测例 `GardenOffersTideAfterWinAndOnlyChangesCheckpointOnSubmit` 直接调用庭院机关，再向暂停菜单里的下一章按钮发送提交事件，检查当前场景、暂停状态和存档。测试会调用关卡生成器，需要保留工程的 Tools 目录。
- 在一次性工程副本中运行编辑器参数 `-batchmode -nographics -quit -executeMethod NullSpace.EditorTools.TideReviewBuild.Build`。需要先生成前面各章的场景。验收包使用 `ATT_P12_REVIEW`，包含完整主菜单和章节列表。仅该构建会按《借景》的实际用材过滤部分 Metal 雾效变体。正式构建不应用这项筛选。
- `B14_Originals.zip` 保存了 25 个文件的改动前版本。需要对照差异时，另存一份再解压。新建的场景和脚本不在原件包中。

## Mac 独立程序

在新的临时目录中按下面的顺序运行。每一项都启动一个新进程。自动测试使用临时文件，禁止把参数指向玩家的存档目录。

```sh
set -eu
player="NULL SPACE B15.app/Contents/MacOS/NULL SPACE B15"
work=$(mktemp -d)
for mode in entry cafe finish recover complete repeat preview rehearsal
do
  folder="$work/main"
  if [ "$mode" = preview ] || [ "$mode" = rehearsal ]; then folder="$work/$mode"; fi
  if [ "$mode" = recover ]; then
    cp "$folder/before-win.json" "$folder/progress-test.json"
  fi
  "$player" -batchmode -force-metal -screen-fullscreen 0 -screen-width 1600 -screen-height 900 \
    -attP12 "$folder" "$mode" -logFile "$work/$mode.log"
  grep "^ATT_P12_PASS $mode" "$work/$mode.log"
done
```

`entry` 用测试档设置前八章的完成状态，检查锁定、解锁、选章和首个检查点。`cafe` 从标题画面的“继续”恢复咖啡馆。`finish` 从住宅重开并跑完主线。`recover` 将进度文件恢复成通关前的版本，保留结局检查点，模拟两次写入之间发生中断。`complete` 再次读取结局，检查回放前后两个文件的内容。`repeat` 重新选章，走支线并通关。`preview` 检查直接载入场景不会写入主线。`rehearsal` 通过与 F9 相同的入口切换到体验档，检查普通档原文件不变。

窗口截图另用 `-attP12Capture` 替换 `-batchmode`，保留 `-attP12` 和临时目录。在一个空目录中依次运行 `entry`、`cafe`、`finish`。

主线和支线测试直接驱动移动与机关逻辑，没有模拟完整的实体键鼠操作。标题画面和通关页的图片来自测试档。前八章的完成标记由测试写入，不能据此推断前八章已做全流程复测。
