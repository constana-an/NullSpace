# K1（Kimi）· PsoWarmup 测试与数据校验

先读 `_common.md`。在主工作区 `~/Dev/NullSpace` 直接工作，只新建下列文件，不提交。报告写 `~/Dev/NullSpace/Builds/Visual12/Evidence/01-pso-trace/REPORT_K1.md`。

背景：`Assets/_Project/Scripts/Rendering/PsoWarmup.cs`（新）用 `GraphicsStateCollection` 记录 / 预热各关首帧的渲染管线状态；数据文件在 `Assets/_Project/Resources/PSO/<levelId>_<GraphicsDeviceType>.graphicsstate`（JSON 文本）。调用点在 `Scripts/Puzzles/LevelFlowDirector.cs`（搜 `PsoWarmup.Prewarm`）。

1. `Assets/_Project/Tests/EditMode/PsoWarmupTests.cs`（命名空间照其他 EditMode 测试）：`ResourcePath` 格式；每个 `Resources/PSO/*.graphicsstate` 文件名的 levelId 对应 `Assets/_Project/Data/Levels/<levelId>.json` 存在、设备后缀是合法的 `GraphicsDeviceType` 名、内容是含 `m_VariantInfoMap` 的 JSON 且非空；`Prewarm(null/"")` 不抛异常；编辑器里 `Disabled` 为 true。只用 NUnit + UnityEngine/UnityEditor 公开 API。
2. `Tools/Visual12/pso_check.py`：同样的文件校验 + 打印每个文件的变体 / 状态数，作为 verify 之外的快速检查；`python3 Tools/Visual12/pso_check.py` 退出码 0/1。自己运行通过。
