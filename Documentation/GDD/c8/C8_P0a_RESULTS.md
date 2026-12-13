# 《借景》P0a 单窗灰盒试玩与验证

2026-12-13 · Unity 6000.3.28f1 · `art/c8-v5-m0`

## 打开与试玩

在 `/Users/shijiean/Dev/NullSpace-c8-m0` 打开 Unity，选 **NULL SPACE → Levels → C8 P0a → Generate and Open**。生成后也可以直接打开 [C8_P0a.unity](../../../Assets/_Project/Scenes/C8_P0a.unity)。场景和灰盒材质按项目约定由生成器生成，不入库。

1. 点 Play。面向 A 窗时，左边是缺栏的原桥，右边是缺角的原梯。按 E 取景后松开。画面上方是隔院，红框标出来源，下方显示放置后的样子。
2. 空窗默认选楼梯。左键确认，向左转 90°，沿梯子走到顶，再退回窗前。保持初始朝向也可以按 A 横移上梯，按 D 退回。
3. 对准 A 窗按 E，这次默认预览桥。按右键取消，再走上梯子确认旧路还在。退回窗前重新取景，点左键换桥。过沟后回头，隔院原桥还在，两座桥都能看到缺栏两端的红标。
4. 从桥上走回来，按 E 取景，按 A 或 D 切到“还景”，再确认。桥面、栏柱和伸入横廊的侧檐一起撤去。空窗可以再次取景。落水会回到上一次站稳的岸边。

| 操作 | 默认键鼠 | 默认手柄 |
|---|---|---|
| 取景 | E | X / 西侧键 |
| 切换选项 | A、D 或滚轮 | 左摇杆左右或方向键左右 |
| 确认 | 左键或 R | RT 或 RB |
| 取消 | 右键或 Esc | B 或 Start |
| 普通状态暂停、继续 | Esc | Start |

只有近岸 A 窗可操作。过沟并在对岸站稳就完成本轮试玩，桥会保留。调试改重力和回出生点在这个原型里关闭。

## 实现范围

- [独立配置](../../../Assets/_Project/Data/Prototypes/C8/P0a.json)和[生成器](../../../Assets/_Project/Scripts/Editor/C8P0aBuilder.cs)生成庭院、原物、落点、预览、实体、横廊和石台。没有新增战役关卡、构建列表条目或存档键。
- [C8Window](../../../Assets/_Project/Scripts/Playtests/C8Window.cs)管理本窗的预览、当前实体与上次借入记录。取景只切换显示，确认前用角色支撑和实际碰撞形状检查冲突。两组来源静态，朝向 +x，倍率 1。
- [PlayerInputController](../../../Assets/_Project/Scripts/Player/PlayerInputController.cs)沿用交互射线和动作表，在取景期间独占输入。[C8Courtyard](../../../Assets/_Project/Scripts/Playtests/C8Courtyard.cs)负责回岸、到达判定和 UI Toolkit 提示，文案在[中英字符串表](../../../Assets/_Project/Resources/UiStrings.json)。
- 18 级梯子长 4.8 米、高 3.6 米。首测胶囊在 x = 4.18 米处被末级立面挡住。现在斜坡碰撞在 x ≈ 4.533 米处与末级顶面齐平，末级保留缺角。玩家默认参数不变。

## 验证

[专项测试](../../../Assets/_Project/Tests/PlayMode/C8P0aPlayTests.cs)通过 Unity Editor 的 PlayMode 加载独立场景。主路径用 InputTestFixture 驱动 PF_Player。脚下撤路、碰撞冲突、上层檐梁和跨窗相交用测试调用或临时对象验证。正式灰盒只有 A 窗。

```sh
cd /Users/shijiean/Dev/NullSpace-c8-m0
/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.C8P0aBuilder.Generate -logFile "$PWD/Logs/C8P0a-generate.log"
SHARDS=1 EXHAUSTIVE=C8P0aPlayTests Tools/verify.sh auto
SHARDS=1 C8_SHOTS=1 FILTER='^NullSpace\.Tests\.PlayMode\.C8P0aPlayTests\.' Tools/verify.sh play-only
```

一次只运行一个 Unity 进程。项目验证脚本会重新生成战役构建列表，独立生成命令不会。专项测试的预构建步骤会单独生成 P0a。

**专项结果**　8/8 通过。实走梯顶脚底坐标为 (4.646, 3.610, 0)，过桥后为 (14.506, 0.010, 0)。取消后仍能上梯，替换后旧碰撞当次消失，归还后可以重新借桥。墙后和共线目标、按住不放、同帧确认、手柄、暂停与失焦、六项能力、两岸落水恢复均有断言。

**自动回归**　EditMode 4,707 项通过。PlayMode 878 项通过，130 项跳过，0 项失败。通过的用例包括 P0a 8 项、旧场景输入 8 项和玩家移动 11 项。跳过的用例中有 116 项属于慢档。审计标出两项旧测试耗时超标，详见 `auto.log`。回归后消除了准星目标比较的编译警告，调整了已打开原型时的重复生成，再跑专项 8 项均通过。连续生成两次，每次都是两个根对象，进场只有一个角色和一扇窗。

### 跳跃实测

每档使用真实 PlayerMotor.Simulate，按角色的 1/60 秒最大子步拆分。30 Hz 每步拆两次，60、120 Hz 每步各算一次。下表为模拟步长下的脚底坐标，单位为米。空中最远位置只统计脚底高度仍达到阈值的采样，不能当作落脚点。

| 模拟频率 | 空窗最远着地 x | 错梯最远着地 x | 错梯 y ≥ 3.25 时最远 x | 错梯 y ≥ −0.35 时最远 x |
|---|---:|---:|---:|---:|
| 30 Hz | 0.272 | 5.113 | 9.382 | 11.382 |
| 60 Hz | 0.339 | 5.113 | 9.382 | 11.315 |
| 120 Hz | 0.323 | 5.111 | 9.346 | 11.313 |

每档空窗 36 次、错梯 189 次，共 675 次尝试。覆盖助跑、三条起跑线、正跳与斜跳、18 级起跳、离地后延迟输入和落地连跳。空窗最晚一档有 10 次没能起跳，计入尝试次数。没有落到横廊（x ≥ 10.6）或对岸（x ≥ 13）。另测两侧栏角和石台边缘，贴栏最高着地 y = 0.010。保留桥时横廊受阻，撤桥后能通过。

## 证据和后续

本机记录在工作树的 `Logs/C8P0a/`。查看 `retest.xml`、`retest.log`、`auto.log` 和 `auto-EditMode.xml`、`auto-PlayMode.xml`。相机截图为 `window.png`、`preview-stairs.png`、`preview-bridge.png`、`crossing.png` 和 `lookback.png`，不含叠加的 UI。首轮失败记录保存在 `first.xml`。

手柄使用虚拟设备，未测实体手柄、真实渲染帧率或盲玩。跳跃测试覆盖列出的样本，不能排除所有操作组合。P0b 从现有 A 窗、固定石台与横廊接手，增加 B 窗和远端回扣。独立存档、局部重试和试玩包留到 P0c。
