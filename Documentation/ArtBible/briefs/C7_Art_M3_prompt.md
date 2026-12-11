你在 NULL SPACE 继续做第七章歌剧院正式美术，这一轮是 M3：舞台区。规则和质量线与 M2 完全相同：先读 Documentation/ArtBible/briefs/C7_Art_M2_prompt.md，把其中「M2」换成「M3」、本线前缀换成下面给的前缀，其余（并行规则、能写的文件、质量线、验收、硬性禁止）全部照做。M2 的引擎内效果（用户已认可方向）：~/Dev/NullSpace/Screenshots/c7_m2_engine/**/*_compare.jpg（只读），尤其 aud/stalls_1_south_axis_compare.jpg（台口从池座看过去的样子，舞台必须接得上）。

{{LANE}}

【舞台区额外规则（重要）】
- 舞台区有很多运行时的玩法活动件，编译件不能占它们的行程：在每个活动件的整个行程（所有 stops 之间扫过的体积）外再留 0.10 m 净空。活动件见关卡 JSON 各房间的 "platforms"（Room_STAGE 的 GrandCurtain、Fly_MoonL、Fly_MoonR 沿 Y 升降 5–7 m；Room_PIT 的 PitLift 升 2.8 m；Room_WINGR 的 PromptRoll；Room_WINGL 的 WinchCover），以及 "itemSlots"、"followSpots"。这些件本身是运行时生成的，你不画（大幕、月亮景片的样式由 lead 在 Unity 端处理）。
- 运行时还有画景、换景提示的外观代码：Assets/_Project/Scripts/Editor/OperaStageCueLook.cs、OperaBackstage*.cs、OperaFinaleLook.cs（只读）。编译件不要和它们生成的东西重叠；有重叠就在 HANDOFF 里列出要 lead 关掉哪些运行时渲染器（按名字）。
- 舞台的精细活（画门、换景细节）按计划留到 4 人首测之后，这轮把建筑、灯光、材料、台口、吊杆、侧台工作痕迹做到 M2 的质量线即可。
- 舞台是 A 档（≤600k 三角面）。
