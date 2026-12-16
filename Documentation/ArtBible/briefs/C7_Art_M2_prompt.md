# 歌剧院 M2 · 序曲和第一幕

按[资产流程](../Blender_Asset_Pipeline.md)核实本轮版本、授权和审阅记录。旧交接仅作对照，沿用仍有效的验收结果。先在下方分工占位处填好本轮房间及前缀，再执行。

~~~text
/goal 交序曲和第一幕分配到本线的房间。沿用 M1b 样板，逐房交编译、预算、哈希和画面证据，公共脚本保持不变。
按 M1b 已批准的 LOGE13、LCORR1、LOGE02 三间样板核对。
在分配的独立工作树交编译产物和中文 HANDOFF，不合入、不推送。只交 Blender 成果时标明引擎内待验。
按照当前指派填写本线的房间和前缀。缺分工时只核实已有材料，不动公共文件。
按 Documentation/ArtBible/briefs/C7_Art_M2_prompt.md 核对范围、验收和证据位置。只补本轮缺项，验收后停止。
~~~

## 规格与原始对照

~~~plain
原任务按三条线分配。将下方占位符替换成本轮明确分配的房间及前缀，只做本线。

{{LANE}}

按本线分批提交。无法写入共享仓库时保留差异，已提交内容可另存独立命名的 bundle。

【必读】
- Tools/Blender/ch7/opera/HANDOFF_M1.md、HANDOFF_M1b.md（样板房怎么做的）
- Documentation/Architecture/C7_Opera_Compiled_Contract.md（冻结接口）
- Documentation/ArtBible/Ch5_A4_Blender_Lookdev_Rules.md
- Documentation/GDD/c7/C7_Art_Plan_v0.1.md
- 用户批准的引擎内样板：Screenshots/c7_m1/engine3/*_compare.jpg（只读，中间一格是批准的效果）

【并行规则：哪些文件你能写】
三条线同时改同一批公共脚本会互相冲突，而且公共脚本的指纹进每间房的哈希，改一次全章都要重编。所以：
- **公共脚本只读**：Tools/Blender/ch7/opera/ 下的 ohash.py、compile_level.sh、compile_opera_room.py、geometry.py、interiors.py、uv_atlas.py、check_*.py、sets/__init__.py。
- 本线的造型代码写成房间专属模块 `Tools/Blender/ch7/opera/sets/<本线前缀>_*.py`，每个模块提供 `build(buffers, room, config, origin, sources)`：buffers 是 dict（shell / glow / vista / environment / obscured，都是 geometry.Mesh），room 是关卡 JSON 里这间房，config 是 rooms/<id>.json，origin 是房间世界原点，sources 是参考 .blend 里的对象。可以 import geometry、interiors 里现成的函数（sconce、chair、rail 等），不要 import 别的线的模块。在 rooms/<id>.json 里写 `"sets": ["<模块名>"]` 启用；模块文件由 ohash 自动计入这间房的指纹，不用写进 extraSources。
- 现有 rooms/<id>.json 里的键（finish、sconces、lights、materials 覆盖、vista、context、bake 等）照常用。新材质用 materials 覆盖：`"M_C7R_<新名>": {"source": "<SceneData 里已有的材质>", "baseMap": …, "normalMap": …, "maskMap": …}`，贴图放 Assets/_Project/Art/Chapter7/OperaKit/<本线前缀>/，并把贴图路径写进 extraSources。
- 真的需要改公共脚本时，不要改，在 HANDOFF 里写「公共脚本请求」：要改什么、为什么、对样板房有没有影响。lead 统一处理。
- 你能写：本线房间的 rooms/<id>.json、sets/<本线前缀>_*.py、Art/Chapter7/OperaKit/<本线前缀>/**、Art/CompiledOpera/Level_C7_Opera/<本线房间>/**、Tools/ArtShots/c7_m2_<本线前缀>.json、Screenshots/c7_m2_<本线前缀>/**、Tools/Blender/ch7/opera/HANDOFF_M2_<本线前缀>.md 和本线的 QA 报告 json（文件名带本线前缀）、Documentation/ThirdPartyLicenses/README.md（只能在末尾追加行）。
- Blender 编译全机共用一把锁（compile_level.sh 里的 lockf），三条线会排队；草稿迭代用 `--draft`，不要整夜占锁跑同一间房。

【质量线（用户批准的 M1b 做法，逐间做到）】
1. 光：一束主光或成排壁灯在墙上打出光晕，灯与灯之间暗下去；顶棚比墙暗一档；地面 / 地毯有亮的落点；有窗的一侧要有从池座或舞台来的冷 / 暖反光，背光侧压暗。曝光在 Blender 定好，manifest exposure 尽量 1.00。
2. 料：木纹、石材、壁布用 ≥2048 的 PBR 贴图，UV0 按实际尺寸铺（木约 1 m 一次，壁布约 1.2 m），同一面墙同一原点展开，没有接缝和比例突变；可见棱角倒角。
3. 色：壁布 / 丝绒是深酒红、暗金、灰橄榄，饱和度和明度都低于 Signal Red（#E34E5B）。Signal Red 只给可重连门（门框是运行时生成的，你不画）。剧场丝绒是牛血红。
4. 每间房至少一处「讲得出谁在这里做过什么」的小组合（无文字），大房间按区域各一处。
5. 不能低配：LOGE04–12 这类不可进入、只从窗外看见的包厢也要完整内景（用户明确要求），但三角面按预算。
6. 大房间先做构图：每个大房间先在 Blender 里出 2–3 张粗模构图图（灰模 + 主光），放 Screenshots/c7_m2_<本线前缀>/blockout/，然后直接往下做（lead 会异步看，有意见再发下一轮）。

【验收（你自己做完才交）】
- 本线每间房 compile_level.sh 编译通过，ohash 与 manifest 一致（复跑返回 FRESH）。
- 四项自检同 M1b：AssetQA（歌剧院角色检查 ERROR 为 0）、站立面（≤0.03 m，门窗射线全畅通）、LightUV（重叠 / 零面积 / 越界 / 缺图为 0，EXR 有限值）、预算（A 档房 ≤600k、其他 ≤250k 三角面）。
- 机位：给每间房至少 2 个机位（大房间 3–4 个），写进 Tools/ArtShots/c7_m2_<本线前缀>.json，格式照 Tools/ArtShots/c7_m1.json（level 都是 Level_C7_Opera，坐标是房间局部，眼高 1.6）。在 Blender 里按这些机位出图，和第 5 章参照（Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg）拼成对比图放 Screenshots/c7_m2_<本线前缀>/blender/，自己逐张看，觉得比批准的样板房掉档就继续改，不要交。引擎内三联图由 lead 拍。
- 交付 Tools/Blender/ch7/opera/HANDOFF_M2_<本线前缀>.md：每间房一段（意图、主光、材料、小组合、三角面 / 图集 / 曝光）、自检结果、下载素材的许可登记、公共脚本请求（没有就写没有）。

【硬性禁止】
- 改关卡 JSON、gen_c7_opera.py、玩法代码（Scripts/**）、测试、verify.sh、碰撞，手改 .unity 或 .prefab，改 C7_OperaReference.blend 本身（要改就写补丁脚本）。
- 改公共脚本、别的线的房间或模块、样板房三间（LOGE13、LCORR1、LOGE02）的配置和产物。
- 红色只给可重连门。不加会被误读成交互的发光件。网格里不放文字。
- 不能有共面的两张面（Z-fighting，转视角时会闪成三角形）：装饰贴面、垫片、线脚、台面上的放置垫都要真正错开（≥2–5 mm）或做成嵌槽；也要查编译件和运行时件（插槽底座、门框、门牌、陈设）接触的地方，运行时件的顶面不要和编译件的台面 / 地面齐平。blender-asset-qa 的 z-fighting 检查必须跑，并在 HANDOFF 写明与运行时件的接触面核对结果。
- 删除或改动不是你本次创建的文件（ThirdPartyLicenses 只追加）。
- 外部素材：允许下载，条件见 Documentation/ArtBible/Blender_Asset_Pipeline.md 外部素材一行（CC0 优先；下载当时就登记）。
~~~
