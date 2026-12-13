# 《借景》P0c 独立试玩

2026-12-13 · Unity 6000.3.28f1 · `gameplay/c8-p0c` · 基于 `6a7307b1`

本机项目位于 `/Users/shijiean/Dev/NullSpace-c8-p0c`。构建和日志路径均相对于该目录。

**工程验证和真人试玩分开记录。** 两段录像由程序驱动真实角色完成。尚无新玩家的观察结果，暂时不能判断玩家能否自己发现还景。

## 给试玩组织者

把 `Builds/C8P0c/Borrowed-Scenery-P0c-Mac.zip` 解压，只给参与者打开里面的 `Borrowed Scenery.app`。先不要展示录像、验证记录或下文的路线。只说一句话。

> 请走到楼上的出口。

每位参与者从新进度开始。同一台 Mac 上换人前，先保存上一位的观察记录，按住 Backspace 或手柄左摇杆键 0.6 秒，等两扇窗清空、角色回到近岸后再交给下一位。重新启动会继续上次进度。取景时短按重试键只会收起预览。Esc 或 Start 暂停，暂停菜单可以继续、切换中英文或退出。

用[四人观察表](C8_P0c_OBSERVATIONS.csv)记录每位参与者的实际操作、求助和原话。若参与者没有说出选择依据，结束后再问“刚才为什么换成它？”和“哪一步让上面的路重新出现了？”分别记录独立完成、反复试出、得到提示后完成和未完成。

按[玩法计划第 04 节](C8_Gameplay_Plan_v0.2.md)，建议至少 3 人能独立通关并解释选景和还景的原因，再进入 P1。若看不懂来源，先调整取景构图。若必须经人提醒才还桥，先改桥檐与横廊的关系。根据试玩结果重估后续工期。

## 存档与记录

- 独立试玩包只包含 `Assets/_Project/Scenes/C8_P0c.unity`。本机实测存档目录为 `~/Library/Application Support/com.nullspace.c8p0c/`。自动存档名为 `C8-P0c.json`。编辑器另用其数据目录内的 `C8-P0c-editor.json`。均不读写战役进度、战役检查点和 M9 存档。
- 只保存已确认的借景和上次借入记录。P0 两件原物都是静态的，倍率固定为 1，朝向固定为 +x，布局版本和配置指纹限定这些参数。预览、取消和拒绝均不改变窗口记录。重开时先恢复两个落窗，再把玩家放到近岸、对岸、固定石台或出口。借景上和空中不设复活点。
- 写入使用 `SafeFile` 原子替换。保存失败会提示并每隔 3 秒重试，保留上次成功写入的文件。损坏、版本不符或窗口记录不一致时，从空窗和近岸开始。重试只重置这间庭院。
- 试玩包在本机目录写入 `trial-*.tsv`。各列依次为本次启动后的游戏秒数、事件、安全区、A 当前借景、B 当前借景、是否到达过出口。文件名使用 UTC 时间。开场、恢复、重试、预览选择和状态提交都有记录。一次启动内用 `reset` 区分多轮，换人时从该行重新计时。仅从日志无法判断玩家看见了什么或为什么这么做，需结合观察表。

## 验证结果

| 中断时机 | 重启位置 | A 窗 | B 窗 |
|---|---|---|---|
| 过桥后 | 对岸 | 桥 | 空，无记录 |
| 在 B 窗预览楼梯 | 对岸 | 桥 | 空，无记录 |
| 借梯登台后 | 石台 | 桥 | 梯 |
| 在石台还桥后 | 石台 | 空，可重借桥 | 梯 |

四组均在独立 QA 进程里中断并重启，核对恢复的记录。PlayMode 另测了实际脚下碰撞、出口恢复、双桥双梯、两窗空置后的重借、撤掉脚下支撑被拒、短按和长按、暂停后用手柄重试、损坏存档、临时文件恢复和写入失败重试。

**专项测试**　P0a 8/8、P0b 15/15、P0c 6/6。P0c 连续生成两次，构建列表未变。打包后核对了章节表、默认参数、玩家预制体和动作表。开发工具关闭，录制代码只编入 QA 包。

**自动回归**　EditMode 4,700 项通过。PlayMode 899 项通过、130 项跳过、0 项失败。跳过的有 116 项慢档和 14 项采集或探针用例。再次核对了 29 项 C8 专项、8 项旧场景输入和 11 项玩家移动，均通过。审计标出第 5 章旧用例 `WellLanding_ThirtySixtyAndOneTwenty_StraightOffsetAndStop` 耗时 117 秒。

### 录像与自动操作记录

| 文件 | 实际过程 | 结果 |
|---|---|---|
| `Evidence/run.mp4` | 正常过沟登台，在石台还桥 | 1,076 帧，35.87 秒，游戏时钟 33.53 秒到达 |
| `Evidence/detour.mp4` | 先在近岸借错楼梯，走到末级后原路退回换桥，再通关 | 1,359 帧，45.30 秒，游戏时钟 42.97 秒到达 |

两段均在 `Builds/C8P0c/` 下，附同名 TSV。使用 QA 包、虚拟键盘和脚本转头，按 30 Hz 固定时钟连续采集游戏画面和 UI，1600 × 900，无剪辑、无音轨。录像时长包含结尾停留。批处理下无法读取有效画面，交付录像均由窗口模式重录。帧数与源序列一致。录像速度不能用于估计正常渲染帧率或玩家耗时。

本机记录在 `Logs/C8P0c/`。查看 `baseline.xml`、`first.xml`、`auto.log`、`auto-EditMode.xml`、`auto-PlayMode.xml`、`relaunch.txt`、`build-mac.log` 和 `build-qa.log`。正式包在 Apple Silicon 上核对启动、包标识和解压后的临时签名，含 x86_64 与 arm64 两种架构。未在 Intel Mac、实体手柄或另一台 Mac 上实测，未做公证和外部分发。

## 复现

在 Unity 选 **NULL SPACE → Levels → C8 P0c → Generate and Open**，点 Play。选同级 **Build Mac** 生成独立试玩包。先关掉该工作树的编辑器，再从项目根目录运行下列命令。批处理只用于构建和测试，录制时要打开窗口。

```sh
BASE=6a7307b1 SHARDS=1 EXHAUSTIVE='C8P0' Tools/verify.sh auto
UNITY=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
"$UNITY" -batchmode -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.C8TrialBuild.BuildMac -logFile "$PWD/Logs/build-P0c.log"
"$UNITY" -batchmode -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.C8TrialBuild.BuildCapture -logFile "$PWD/Logs/build-P0c-QA.log"
QA="$PWD/Builds/C8P0c/QA/C8 Trial Capture.app/Contents/MacOS/C8 Trial Capture"
for wrong in 0 1; do
    out=$(mktemp -d "$PWD/Logs/C8-trial-$wrong.XXXXXX")
    C8_RECORD_DIR="$out" C8_WRONG="$wrong" "$QA" -popupwindow -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$out/player.log"
    ffmpeg -framerate 30 -i "$out/%05d.jpg" -c:v libx264 -crf 16 -pix_fmt yuv420p -movflags +faststart "$out/route.mp4"
done
```
