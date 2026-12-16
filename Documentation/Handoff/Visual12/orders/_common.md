# Visual12 独立工单

用途是复核指定阶段和补齐缺口。先核对本次工作树、[对应阶段](../README.md)、[进度](../STATUS.md)和实际文件。既有实现先验后改。旧包和旧路径仅作历史对照。只处理工单允许的文件，原本要求新建的文件若已存在，保留现有成果，只修任务内已核实的问题。

- 独立工单不启动 Unity、Blender 或游戏计时。正式生成、截图与实机测试留给集成负责人。编译检查可用 Unity 6000.3.28f1 的 `Resources/Scripting/DotNetSdkRoslyn/csc` 或同目录的 csc.dll，引用匹配的 `Library/ScriptAssemblies`、UnityEngine 和 UnityEditor 程序集。独立检查不能替代 Editor 或构建验证。
- 保持谜题、碰撞、Socket 名、存档格式和关卡 JSON。沿用手写 HLSL + URP，不手改场景或 Prefab。不提交、不推送、不发布。用 `git status --short -uall` 核对新增文件，保留其他人的改动。
- 按工单指定路径交一份中文结果。未指定时写在本工作树的 `V12_REPORT.md`。列出文件、确认事实和假设、实跑结果、待执行的命令与机位、回退方法。已有历史记录不覆盖。只读工单遵守它自己的唯一输出范围。
