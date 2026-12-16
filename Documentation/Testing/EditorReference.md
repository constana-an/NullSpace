# Unity Editor 与批处理参考

仅在需要直接操作 Editor 或独立构建时使用。常规测试和互斥要求见[验证手册](Verification.md)。在工程根目录执行，`run_unity_with_timeout` 只供下面示例使用。遇到超时查进程、实际日志和产物，不能仅凭命令返回值判断通过。

```bash
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
run_unity_with_timeout(){ perl -e 'alarm shift; exec @ARGV or die "exec failed: $!"' "$@" </dev/null; }   # 用法：run_unity_with_timeout 60 unity status
```

> zsh 不做变量分词：不要把 `"editors --installed"` 这样的整串放进变量再展开。

## macOS 构建

先关闭本工作树的 Editor 并独占 `Logs/.verify.lock`。构建完成后检查 `totalErrors` 并实际启动验证。

```bash
unity build "$PWD" --target StandaloneOSX --execute-method NullSpace.EditorTools.BuildScript.BuildMacOS --log-file Logs/build-macos.log
```

### 驱动正在运行的 Editor（Pipeline 包 com.unity.pipeline，端口 7800）

PlayMode 测试在 live Editor 里必须异步：`test run --mode playmode --filter NullSpace --async-tests true`，然后轮询 `test status` 直到 `status: completed`（同步调用会因进入 Play 模式的 domain reload 而断开）。

```bash
run_unity_with_timeout 60  unity open "$PWD"                       # 启动 Editor
run_unity_with_timeout 600 unity status --until-ready              # 等待 state=ready
run_unity_with_timeout 30  unity command editor set_auto_tick --enabled true   # 注意是 --enabled（skill 文档写的 --enable 是错的）
run_unity_with_timeout 60  unity command script recompile
run_unity_with_timeout 20 unity command script recompile_status   # 轮询到 completed
run_unity_with_timeout 30  unity command console status            # groundTruth.consoleErrors 必须为 0
run_unity_with_timeout 120 unity command script eval --code 'NullSpace.EditorTools.LevelSceneGenerator.GenerateAllMenu(); return 0;'
run_unity_with_timeout 600 unity command test run --mode editor    # editor | playmode | all
run_unity_with_timeout 60  unity command scene open --path Assets/_Project/Scenes/Sandbox_Greybox_01.unity
run_unity_with_timeout 30  unity command editor.playmode start
run_unity_with_timeout 60  unity command capture game_view --width 1280 --height 720 --output-path Screenshots/game-view.png   # 打开截图核对
run_unity_with_timeout 30  unity command editor.playmode stop
run_unity_with_timeout 120 unity projects close "$PWD" --timeout 90   # 关闭 Editor（约 30 秒）
```

批量构建内容或 Play 模式探针用 `unity command script run --file AgentScripts/X.cs --entry X.Main`（文件放在 Assets 之外，避免触发导入）。例如 Play 模式下 `Teleport` 玩家、`SetPitch`、改重力，再截图验证。
