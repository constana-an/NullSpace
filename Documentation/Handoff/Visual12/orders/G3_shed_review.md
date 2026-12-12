# G3（GPT）· V12 第 05 步：小屋天际线补丁复核与编译检查

先读 `_common.md` 和 README 第 05 节。一个 Claude 子代理写了补丁 `~/Dev/NullSpace/Builds/Visual12/Evidence/05-shed/work/v12-05-shed.patch`（改 `Scripts/Editor/ArtVista.cs`、`FirstLight.cs`、`Tests/EditMode/ExteriorArtTests.cs`），设计说明见同目录（若有）和补丁注释；机位文件 `Tools/BuildTour/v12_shed_views.json` 已在主工作区。补丁**从未编译过**。

工作区 `~/Dev/NullSpace-gpt05`（主 agent 已建好并已 apply 补丁）。
1. 用 Unity 的 csc 对 Editor 程序集做编译检查（引用主工作区 `Library/ScriptAssemblies`），修掉所有编译错误。
2. 逐条核对约束：只影响 `Level_C1M_02_ShedHall`（其他关卡生成逐字节不变，新随机用独立种子）；四个远景渲染器、地面、28 m 净空、近楼单材质槽保留；无新 GameObject / 实时灯 / 碰撞体；`ExteriorArtTests` 顶点预算 < 8192。找出逻辑问题（共面、悬空、穿插、遮挡门楣半轮太阳）并修。可以用 python 复算顶点数和地标方位。
3. 设计上：三套方案（Spire 缺省 / Cornices / Bridge）是否真的让一处轮廓在回身时可认、远近明度分层是否成立；如有明显更好的小改动可以做，写理由。
4. 交付：worktree 根目录 `V12_REPORT.md`。
