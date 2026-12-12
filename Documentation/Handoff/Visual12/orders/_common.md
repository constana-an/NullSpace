# V12 外部代理通用规则（每张工单都适用）

- 项目：NULL SPACE，Unity 6000.3.28f1 URP 第一人称空间解谜。先读仓库根 `CLAUDE.md`，再读 `Documentation/Handoff/Visual12/README.md` 中与你工单编号对应的一节，以及 `STATUS.md`。
- **Unity / Blender**：你在 codex 沙箱（workspace-write）里运行，**不能启动 Unity 或 Blender**（Metal 被沙箱拦截）。需要 Unity 生成、测试、截图的，由主 agent 在你交付后运行；需要的命令写进报告。C# 用 csc 做编译检查（见下）。
- 只改工单列出的文件；其他只读。不改谜题规则、碰撞、Socket 名、存档格式、关卡 JSON。手写 HLSL + URP，不用 Shader Graph；不手改 `.unity` / `.prefab`。
- 不推送、不发布。`~/.gitconfig` 隐藏未跟踪文件：用 `git status --short -uall`。
- 不许用内置 Python 或自写 FBX 解析冒充 Blender 结果。
- 编译检查（可选）：`/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/Resources/Scripting/DotNetSdkRoslyn/csc`（或同目录下的 csc.dll 用 dotnet 运行），引用 `Library/ScriptAssemblies/*.dll` 和 `/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/Managed/UnityEngine/*.dll`、`UnityEditor.dll`。编不过要在报告里写明。
- 交付报告（中文、简洁）写到工单指定的 `REPORT.md`：改动文件、事实与假设分开、你跑过的检查和结果、主 agent 需要跑的命令（生成 / 测试 / 截图机位）、撤销方法。

- **worktree**：主 agent 已为你建好 git worktree（路径见工单），你的沙箱只能写它和 /tmp。不要 `git commit`（共享 .git 在沙箱外）；完成后在 worktree 根目录写 `V12_REPORT.md`（列出所有改动和新建文件）；差异由主 agent 用 git 收取。
