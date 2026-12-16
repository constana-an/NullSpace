# K1　渲染管线预热校验

按[共用边界](_common.md)检查 `PsoWarmup`。只处理 `Assets/_Project/Tests/EditMode/PsoWarmupTests.cs` 和 `Tools/Visual12/pso_check.py`，报告写到 `Builds/Visual12/Evidence/01-pso-trace/REPORT_K1.md`。运行时代码和资源只读。

对照 `Assets/_Project/Scripts/Rendering/PsoWarmup.cs`、`Scripts/Puzzles/LevelFlowDirector.cs` 及实际 `Resources/PSO/*.graphicsstate` 文件。确认两套检查采用相同规则。

- 文件名为 `<levelId>_<GraphicsDeviceType>.graphicsstate`，设备后缀合法，关卡存在。通常查 `Assets/_Project/Data/Levels/<levelId>.json`。独立场景 `Level_ParadoxSanctuary` 按现有显式映射检查实际 .unity 文件，不放宽其他名称。
- JSON 的 `m_VariantInfoMap` 非空。核对每项状态集合，输出各文件变体数和状态数。在临时样本验证未知关卡、错误设备、空集合或损坏输入不能通过。
- EditMode 用 NUnit 与公开 API 覆盖 `ResourcePath`、`Prewarm(null)`、空字符串不抛错及编辑器内 `Disabled` 为真。

运行 `python3 Tools/Visual12/pso_check.py`。有效输入退出 0，缺文件或无效输入退出 1。报告写实测文件数、结果和待跑的 EditMode 类，正式 Unity 验证交负责人。
