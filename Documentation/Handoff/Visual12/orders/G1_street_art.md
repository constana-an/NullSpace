# G1　夜街与水庭美术样段

按[共用边界](_common.md)交能在同一机位比较的两版街角轮廓和接入差异。先核对 [Visual12 第 04 节](../README.md)、[剧院编译契约](../../../Architecture/C7_Opera_Compiled_Contract.md)、[美术流程](../../../ArtBible/Blender_Asset_Pipeline.md)、[V11 记录](../../../Testing/Visual11.md)及[审图意见](A1_art_notes.md)。实际打开可用的 Street.png、Court.png，注明缺失或换版。

从 `Level_C7_Opera` 第二次换景的 113 号门到 `Level_ParadoxSanctuary`，玩家应能靠街角、桥和圆顶认路。查清几何、陈设、碰撞和灯光来源。核对 `ParadoxWalkTestBuilder`、`ParadoxCampaignScene.Build`、`OperaStreetLight`、`OperaStreetLighting.asset` 和 `SHD_OperaMasonry.shader`，不要凭旧 FBX 文件名推断当前来源。

- 按 `Tools/BuildTour/c7_street_round2.json`、`c7_round1_views.json` 和 `BuildTourShots.cs` 的格式给五个正式可达机位。覆盖 113 门前、刚跨门、两灯间、桥前、桥上回望。桥面不可达时标明等效回望点。
- 用编辑器生成代码和合并网格试两种轮廓，常量切换。选一侧做剧院侧门、票窗或封闭店面，对侧留暗。装饰门不可误导交互。由负责人同机位比较门牌、来路、拱门和圆顶，选定后精修湿石与积水、灯脚接触、拱门与石柱受光、圆顶和瀑布剪影。可另试局部间接光与粗糙度，记录开关。
- 按源场景到战役的生成链接入，不改碰撞和通路。优先复用石材和一个材质槽，不新增实时灯或反射相机。报告新增三角面、材质和渲染器。原目标为夜街、水庭各自 P95 ≤ 18 ms，实际计时由负责人完成。

只允许处理 `Scripts/Editor/` 下的 V12StreetCorner.cs、ParadoxWalkTestBuilder.cs、ParadoxCampaignScene.cs、`Assets/_Project/Art/Chapter7/` 必需的新材质及 `Tools/BuildTour/v12_street_views.json`。第 02 步交还归属后，可小改 OperaStreetLight.cs 的光照参数。其余只读。交工作树根目录的 `V12_REPORT.md`。
