# 歌剧院 M3 · 舞台区

按[资产流程](../Blender_Asset_Pipeline.md)核实本轮版本、授权和审阅记录。旧交接仅作对照，沿用仍有效的验收结果。先在下方分工占位处填好本轮房间及前缀，再执行。

~~~text
/goal 交 M3 舞台区本线房间。沿用 M2 的文件归属和自检，重点核对所有活动件的完整行程、净空、A 档面数和运行时重叠。
读取 Documentation/ArtBible/briefs/C7_Art_M2_prompt.md 的并行规则、可写文件、质量线、验收和禁止项。用本轮 M3 前缀。参照原 Screenshots/c7_m2_engine/ 机位。对照 aud/stalls_1_south_axis_compare.jpg 从池座检查台口衔接。
在分配的独立工作树交编译产物和中文 HANDOFF，不合入、不推送。只交 Blender 成果时标明引擎内待验。
按照当前指派填写本线的房间和前缀。缺分工时只核实已有材料，不动公共文件。
按 Documentation/ArtBible/briefs/C7_Art_M3_prompt.md 核对范围、验收和证据位置。只补本轮缺项，验收后停止。
~~~

## 规格与原始对照

~~~plain
{{LANE}}

【舞台区额外规则（重要）】
- 舞台区有很多运行时的玩法活动件，编译件不能占它们的行程：在每个活动件的整个行程（所有 stops 之间扫过的体积）外再留 0.10 m 净空。活动件见关卡 JSON 各房间的 "platforms"（Room_STAGE 的 GrandCurtain、Fly_MoonL、Fly_MoonR 沿 Y 升降 5–7 m；Room_PIT 的 PitLift 升 2.8 m；Room_WINGR 的 PromptRoll；Room_WINGL 的 WinchCover），以及 "itemSlots"、"followSpots"。这些件本身是运行时生成的，你不画（大幕、月亮景片的样式由 lead 在 Unity 端处理）。
- 运行时还有画景、换景提示的外观代码：Assets/_Project/Scripts/Editor/OperaStageCueLook.cs、OperaBackstage*.cs、OperaFinaleLook.cs（只读）。编译件不要和它们生成的东西重叠；有重叠就在 HANDOFF 里列出要 lead 关掉哪些运行时渲染器（按名字）。
- 舞台的精细活（画门、换景细节）按计划留到 4 人首测之后，这轮把建筑、灯光、材料、台口、吊杆、侧台工作痕迹做到 M2 的质量线即可。
- 舞台是 A 档（≤600k 三角面）。
~~~
