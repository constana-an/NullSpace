# 歌剧院 M4 · 幕间与后台

按[资产流程](../Blender_Asset_Pipeline.md)核实本轮版本、授权和审阅记录。旧交接仅作对照，沿用仍有效的验收结果。先在下方分工占位处填好本轮房间及前缀，再执行。

~~~text
/goal 交 M4 幕间及后台支线本线房间。沿用 M2 的文件归属与验收及 M3 的活动件规则，逐间核对编译成果与运行时装饰没有重叠。
按 Documentation/ArtBible/briefs/C7_Art_M2_prompt.md 的并行规则、可写文件、质量线、验收和禁止项换用 M4 前缀。沿用 C7_Art_M3_prompt.md 的活动件规则。活动件最低位落在地面时，以地面为支撑面，不挖槽。仅在四周和上方留 0.10 m 净空。
在分配的独立工作树交编译产物和中文 HANDOFF，不合入、不推送。只交 Blender 成果时标明引擎内待验。
按照当前指派填写本线的房间和前缀。缺分工时只核实已有材料，不动公共文件。
按 Documentation/ArtBible/briefs/C7_Art_M4_prompt.md 核对范围、验收和证据位置。只补本轮缺项，验收后停止。
~~~

## 规格与原始对照

~~~plain
已认可的引擎内效果：Screenshots/c7_m2_engine/**、Screenshots/c7_m3_engine/**（只读）。后台（M3 机械线：FLY / WINGL / WINGR）的砖墙、工作灯、橡木台板是幕间房间的直接邻居，材料要接得上；前台风格（壁布、胡桃木）只在和前台相连的过渡处出现。

{{LANE}}

【运行时外观】这些房间里还有 lead 的运行时装饰代码（只读）：Assets/_Project/Scripts/Editor/OperaBackstage*.cs、C7GreyboxDressing.cs。编译件不要和它们生成的东西重叠；有重叠在 HANDOFF 列出要 lead 关掉哪些运行时渲染器（按名字）。
~~~
