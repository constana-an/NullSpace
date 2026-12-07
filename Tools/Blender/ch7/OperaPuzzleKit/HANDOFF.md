# C7-01 · OperaPuzzleKit 接入说明

本说明替代上一轮窄拱口草稿。成品 C7_OperaPuzzleKit.blend；export/SM_C7_*.fbx 是外观。两档动画第 1 帧待机、第 58 帧到位，月景与配重反向各 2.92 m。这批 FBX 是静态定位与子物体接口，不含 Unity 逻辑或动画。

## 接入注意

- Stage 和 High 都是 2.20 × 2.20 m 方口；ROOT 在门槛边中点、墙中心平面、地面标高。暂导出 B，A 高拱填板、B 方门楣上加浅拱，见 Review_C7_01/ 下两张灰图。lead 选型后再入引擎；若选 A，用 C7_DOOR_OPTION=A 跑同一生成器后验收。
- OpenFlat 的 1.31 m 开口是人可走过的景片洞，不是 Socket。0.70 m 玩家胶囊可过；若后续变成 Socket，须另改成 2.20 m 方口。
- 所有 PROPOSAL_COL_* 仅为提案。collision_proposal.json 记每个盒的相对 ROOT 中心、尺寸及随动。FBX 无碰撞，正式碰撞只来自关卡 JSON／生成器。
- 原地图月景的对位点约为 Blender (0, 49.94, 0.867)。接入时把老静态幕面、旧支脚和原碰撞按对象拆除，不能新旧叠放。原场景没有被修改。
- 拨杆原 HOLD、REVEAL、FLY 01 都换成空白牌底。text_area_m / text_key 给 UiText，月牙及横杠保留。FBX 保留 Pivot／Move 节点。
- Materials.json 说明贴图与颜色。原月景沿用已授权贴图；UVMap 可叠用 trim，UV2_Lightmap 不重叠。导入时使用本目录图集，不要与 props 同名图集合并。
- 上一轮散图和 QA.json 是草稿证据。本轮以 Review_C7_01、AssetQA.json、FBX_RoundTrip.json 和 UV2_验证.json 为准。警告逐条见 QA_警告说明.md。

重建：在项目根用 Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch7/OperaPuzzleKit/build_c7_01_kit.py。
