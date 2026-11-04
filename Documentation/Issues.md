# 已知问题（Issue 列表）

Issue 记在这里（GDD 9.4：已知问题要记录，不用临时 workaround 掩盖）。远端是私有仓库 `constana-an/NullSpace`（2026-11-04 起）；是否迁到 GitHub Issues 待定。

| # | 状态 | 模块 | 问题 | 原因 / 备注 |
|---|---|---|---|---|
| 1 | 已修复（视觉层，Sprint 4） | PlayerMotor / PlayerViewMotion | 上台阶时约 0.18 m 的前向跳变 | **原因**：`TryStepUp` 要一次把身体推进 `radius/2 = 0.175 m`，让台阶边角落到胶囊底部球面下方，否则会"落得比原来还低"。试过改成每帧只按本步距离推进、沿边角滚上去：60 fps 下可行，但在帧很短时（batch 模式）身体会挂在 0.3 m 台阶的边角上（只升到 0.2 m），太脆弱，已回退。**现在的修法**：物理上保留 0.175 m 推进（可靠落到台面），`PlayerMotor.SteppedUp` 报告超出本步的那段距离，`PlayerViewMotion` 让镜头先留在原处，再按 `stepSmoothTime` 指数追上（和台阶高度平滑同一机制）。测试 `Walking_UpAFullHeightStep_HasNoForwardPop`：身体仍有 > 0.05 m 的单帧推进（前置条件），镜头每帧超出步速 < 0.03 m。碰撞、交互射线都按真实位置，不受影响 |
| 2 | 待定 | Prototype_01 数据 | `Socket_B_02` 的 `offsetZ` 用 2.75，不是 §4.4 的 2.9 | 2.9 + 1.1 + 0.15（框）= 4.15，超过 4 m 的半边长，框放不下。2.75 让框外沿与北墙内面齐平。代价：+90° 后门槛高 0.15 m（低于 0.3 m 台阶，可直接走过），−90° 时高 5.65 m（§4.5 写的是 5.8 m）。若坚持 2.9，需要支持"框嵌进墙里"的舱口 |
| 3 | 设计偏差 | 扫描器 | §4.7 第 2 步写扫描器显示 `A_01 ↔ B_01（固定）`，实际在进入 B 之前只显示 `A_01 -> ?` | B5 规则是"两端都已发现才显示连接"，B_01 要进入 B 才会被发现。如果希望固定连接一开始就可见，可以给 B_01 加 `"discovered": true` |
| 4 | 有意为之 | 发现 | 注视发现只在**隔着窗户玻璃**时生效；隔着打开的门洞看到的东西不算 | 出生点面朝 A_01，打开的膜后面正好是物理上的 B_01，会被误判为"看到了"。门通向的是逻辑连接，不是门后的空间 |
| 5 | 小问题 | 美术 | A 房间窗边的标牌"EXIT > C-01"从 C 隔窗看是反字 | TextMesh 双面可见。灰盒阶段可接受，换正式标牌时改成单面材质 |
| 6 | 小问题 | 美术 | 窗框（Navy）在房间灯光下偏灰 | 只有房间点光源照明。等美术圣经定下光照方案再处理 |
| 7 | 范围外 | 结尾 | 通关后直接淡出到"PROTOTYPE COMPLETE"，没有 B6 / Q6 的"可控外部段 + 拉远" | 属于 Demo 06，不在原型范围 |
| 8 | 范围外 | ROTATE × 物体 | 可移动物体（§1.2）未实现 | 原型关卡不需要；Demo 04 需要 |
| 9 | 待验证 | 平台 | Windows 构建未在 Windows 机器上实测 | 需要一台 Windows 机器 |
| 10 | 待定 | UI | 所有 UI 文案仍是 ASCII 英文 | 等 CJK 字体（Localization）就绪 |
| 11 | 待观察 | Reset | Reset Puzzle 单击 Backspace 立即生效，没有确认 | GDD 3.7 要求"快速、可预测"；试玩时观察是否有人误触 |
| 12 | 仅测试环境 | 测试 | `InputTestFixture` 里同一帧先 `Release(W)` 再 `Press(另一个键)`，W 会被当成仍按下 | 测试夹具按未处理的设备状态构造事件；真实设备不受影响。测试里松键后先等一会再按别的键 |
| 13 | 说明 | 构建验收 | `-autoplay` 驱动的是游戏组件（移动意图、视角、CONNECT/ROTATE 控制器），不经过键鼠设备 | 设备输入链路由 PlayMode 测试（InputTestFixture 模拟键盘）覆盖；真人键鼠试玩由试玩包覆盖 |
| 14 | 已解决（2026-11-04） | 工程位置 | 工程放在 iCloud 同步的 `~/Documents` 里，iCloud 会给频繁改写的文件生成 "名字 2" 冲突副本 | Sprint 4 构建损坏的根因：旧 `Library` 里有 264 个这类副本（如 `ScriptAssemblies/Unity.TextMeshPro 2.pdb`），导致程序集被重复登记（TypeDB 一万多条）和 `level0` 损坏。工程里还有：`Assets/_Project/ScriptableObjects/SO_Player_Default 2.asset`（Sprint 3 以前就已提交；是旧手感数值的副本，GUID 不同，无引用）、`ProjectSettings/* 2.asset`、`UserSettings/Layouts/* N.dwlt`、`Builds/macOS/NullSpace 2.app`。建议把工程移出 iCloud 同步目录（例如 `~/Dev/NullSpace`），再清理这些副本。**处理**：已迁到 `~/Dev/NullSpace`（复制时排除 Library、Builds 和所有 `* N.*` 副本），删除已提交的 `SO_Player_Default 2.asset`（确认无引用），全新导入 Library 后测试和构建重新验证 |
