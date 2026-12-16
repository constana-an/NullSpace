# G3　小屋天际线补丁复核

按[共用边界](_common.md)和 [05 方案](../README.md)复核 `Level_C1M_02_ShedHall`。核实本轮工作树里实际生效的代码。历史补丁在 `Builds/Visual12/Evidence/05-shed/work/v12-05-shed.patch`，不要重复应用。仅可修正 `Scripts/Editor/ArtVista.cs`、`FirstLight.cs` 和 `Tests/EditMode/ExteriorArtTests.cs` 内与本任务相关的问题。

用匹配的 Unity csc 和程序集检查编译。复算顶点数与地标方位，核对默认 Spire、Cornices 和 Bridge 三个方案。指出共面、悬空、穿插、近远明度和门楣半轮太阳遮挡问题。能证实的小问题可直接修，说明选择依据。

验收要求其他关卡生成逐字节不变，新随机数独立播种。保留四个远景渲染器、地面、28 m 净空和近楼单材质槽。不得增加 GameObject、实时灯或碰撞体。`ExteriorArtTests` 的网格顶点数必须小于 8192。

交 `V12_REPORT.md`，附实测、未测和补丁差异。按 `Tools/BuildTour/v12_shed_views.json` 列出需要负责人复拍的机位，验证回头能认出地标，且门楣仍是焦点。
