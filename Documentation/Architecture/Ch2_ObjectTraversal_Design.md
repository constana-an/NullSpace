# 第 2 章核心机制：物体穿门 + 门的通行规则 — 设计契约（lead 冻结，用户 2026-11-07 确认 §0；改动需经 lead）

用户拍板（2026-11-07）：第 2 章的核心新机制 = **箱子可以穿过已连接的门**，并加入**有尺寸 / 有类型的门**。第 3 章机制与风格未定。本文只定机制与工程契约，**不含关卡设计**（§8 只给教学顺序草案）。

## 0. 需要用户确认的解释（我先按推荐默认写，错了改动小）
1. **"有尺寸的门"的含义**：门洞几何仍是 v1.1 Q3 的 2.2 m 正方形（不改，否则旋转姿态和门框全要重算）。"尺寸"做成**通行限制**：门有 `maxObjectSize`（米，缺省 = 不限制）。超过限制的物体过不去（门膜对它是实心的 + 拒绝闪烁）。要让它有意义，需要**第二种箱子尺寸**：小箱 0.5 m（`objects[].size` 本来就是数据字段，不用改代码结构）。
2. **"类型"**：门有 `passes`：`Both`（缺省）| `PlayerOnly` | `ObjectOnly`。`ObjectOnly` = 箱子能过、玩家不能（玩家撞上是实心膜）——用来"把箱子送到玩家自己去不了的房间"；`PlayerOnly` = 窄门，玩家能过箱子不能。这两个字段与 `SocketType`（决定能否互相连接）互相独立。
3. 通行判定对**两端都取严**：物体从 A 门到 B 门，要求 A 和 B 都允许该物体类别且 `size ≤ min(maxA, maxB)`；玩家同理（PlayerOnly / Both）。
如果用户想要的"尺寸"其实是别的意思（比如门洞真的有不同大小），告诉我，§1 的数据字段名会变，其余不变。

## 1. 数据（关卡 JSON，加法式，缺省 = 现有行为，所有现有关卡不用改）
**关卡级开关（lead 裁定 2026-11-07，修正 §1 / §2 的矛盾）**：`LevelLayout.objectTraversal`（bool，缺省 `false`）。**为 false 时箱子穿门整套机制关闭**——门膜对箱子永远实心（现有 SYS-15 行为，第 1 章所有关卡、原型、旧沙盒都靠它：04 / 06 的陷阱 4、`ObjectsPlayTests.ConnectedSouthDoor_IsAlwaysSolidToBox` 等）。只有 `objectTraversal: true` 的关卡才启用 §2。校验：**任何门写了非缺省的 `passes` / `maxObjectSize` 而关卡 `objectTraversal` 不是 true → 报错**（避免静默无效）。第 1 章（含新增的入门挑战关）永远不设该开关。
`DoorLayout`：`passes`（字符串，缺省 `"Both"`）、`maxObjectSize`（float，缺省 0 = 不限；有效范围 (0, 2.2]）。`ObjectLayout.size` 已存在；`type` 仍只有 `Box`（暂不加新物体类型）。
校验：未知 `passes` 值报错；`maxObjectSize` 越界报错；`passes: "ObjectOnly"` 的门不得是玩家出生房间唯一的出口（Editor 警告，不是错误）。
运行时：`DoorSocketInfo`（RoomGraph）加 `Passes` / `MaxObjectSize`；`RoomGraph` 暴露纯函数：
```csharp
public enum BodyClass { Player, Object }
public static class PassRules {
  public static bool CanPass(DoorSocketInfo a, DoorSocketInfo b, BodyClass body, float objectSize); // 两端取严
  public static PassBlock Why(DoorSocketInfo a, DoorSocketInfo b, BodyClass body, float objectSize); // None / TypeBlocked / TooLarge
}
```

## 2. 物体穿门行为（`MovableBody` + 新 `ObjectTraversal`）
- **触发**：箱子被玩家推动时，箱心的线段（上一步 → 本步）穿过一扇**已连接、已供电、已武装、`CanPass == true`** 的门所在平面，并在门洞矩形内（沿门的横向 / 竖向各留 `size/2` 余量不够就不触发，当作被门框挡住）。门膜对这类箱子**不再实心**；对不允许通过的箱子 / 未连接 / 未供电的门，膜仍然实心（现有 SYS-15 行为不变）。
- **地面舱口**：箱子被推到使其箱心落在舱口开口内（舱口属于它当前重力的"地面"）→ 因为膜对它非实心，箱子掉进去并触发穿越。天花板舱口只有旋转之后变成地面才会触发。
- **映射与落点**：复用 `DoorTraversalSolver` 的刚性映射和出口盒（2.2 × 2.2 × 1.0 m，门内侧）。箱子是立方体，朝向直接对齐目标房间的轴；落点 = 映射后的位置夹进出口盒；之后在目标房间重力下**照常下落**到地面（`BoxLand` 声音 / 表现照旧）。无淡黑，箱子瞬间消失在源门、出现在目标门（使用现有 `MovableBodyVisuals` 的相位 / 闪烁表现，美术线可加专用特效，不阻塞）。
- **出口被占**：出口盒被固定物、其他箱子或玩家占用 → 拒绝：箱子停在门前，膜对它视为实心，`FlashBlocked`，`SpatialCue.Reject`，玩家和已有规则一致。
- **再武装**：箱子出现在目标门之后，目标门对**这只箱子**解除武装，直到它的包围盒完全离开门洞矩形 + 0.5 m（防止出口一落地就被"推回去"或自环无限触发）。玩家的武装规则不变。
- **尺寸**：`size` 大于 `min(maxA, maxB)` → 膜对它实心，闪烁并播放 Reject；`Why` 返回 `TooLarge` 供扫描器显示。
- **自环 / 同房间兼容穿越**（05 的递归）：允许物体走（平移），规则同玩家的"同房间同 up 的兼容穿越"；这是唯一可能无限循环的地方，所以必须有上面的再武装规则和一个测试。
- **ROTATE 交互**：旋转进行中箱子照现有"相位 / 乘客"逻辑，不触发穿越；旋转提交后下一帧才重新判定。门的类别（墙 / 舱口）由 `DoorFrame` 实时算，所以旋转后"箱子能不能掉进去"自动正确。
- **CONNECT 交互**：箱子在目标房间之后，源门被改连 → 箱子留在原地，不被拉回；这是允许的"失去箱子"局面（Reset 永远可用）。
- **Reset**：所有箱子回到各自的初始房间和位置（现有 `MovableBody.ResetPose`）；必须在壳复位**之后**执行并重新探测所在房间，测试覆盖"箱子在别的房间时 Reset"。
- **存档 / 日志**：`[Playtest]` 增加 `object_traverse id=<boxId> from=<sock> to=<sock> ok` / `rejected reason=blocked|toolarge|type`。

## 3. 玩家侧
- `ObjectOnly` 门：连接并供电时，玩家**看得见通过、但撞上去是实心**（膜用新的"闸"外观，见 §5）；扫描器该行显示 `BOX ONLY`。`PlayerOnly` 门：箱子被挡，扫描器 `PLAYER ONLY`；有 `maxObjectSize` 时显示 `MAX 0.5 m`。
- 玩家穿门规则（`DoorTraversalController`）增加 `CanPass(..., BodyClass.Player)` 判定；被拒绝时给提示 toast（新增 `UiText` 键，中英）。

## 4. 文件归属
| 谁 | 可写 |
|---|---|
| Claude subagent（难点：穿越判定 + 地面舱口 + 再武装 + 与旋转 / Reset 的交互） | `Scripts/Puzzles/MovableBody.cs`、新 `Scripts/Puzzles/ObjectTraversal.cs`、`Scripts/Spatial/**`（纯函数）、`Scripts/Rooms/{RoomGraph,RoomGraphManager,LevelLayout,DoorTraversalController,GreyboxRoomBuilder}.cs` 中与 `passes` / `maxObjectSize` 相关处、`Scripts/UI/ScannerView.cs`、`Resources/UiStrings.json`（新键 + 重建字体子集）、新沙盒 `Data/Levels/Sandbox_ObjectDoors_01.json` |
| 美术线 | 门 / 膜 / 扫描器的外观（§5），`Scripts/Editor/Art*`、`Art/Shaders/**`、`Theme*.uss`；在逻辑接口冻结后做 |
| codex | `Tests/**` |
| lead | 本文档、验收 |

## 5. 外观（美术线，逻辑完成后）
- 三种门的**可读区分**不能只靠颜色（Signal Red 已用于"可重连"）：`ObjectOnly` = 膜上横向栅条 + 门楣箱形字形；`PlayerOnly` = 窄缝 / 人形字形；`maxObjectSize` = 门楣上的尺寸刻度标记（0.5 / 1.0 / 不限）。新着色器参数 `_Gate`，手写 HLSL。所有风格（Greybox / Art_v2 / 之后各章风格）都必须实现这三种标记；灰盒版由逻辑线做占位（加文字标牌即可）。
- 箱子穿门的瞬间表现（相位闪烁）与出口落点的落地反馈。

## 6. 测试（codex，逻辑完成后写）
EditMode：`PassRules.CanPass` 真值表（Both / PlayerOnly / ObjectOnly × 两端组合 × 尺寸边界）；数据校验（非法值）；出口映射对 墙→墙 / 墙→地面舱口 / 地面舱口→墙 / 墙→天花板舱口 / 自环 各一例（箱子落点在出口盒内）；扫描器文案键。PlayMode：推箱穿过连接的墙门并在目标房间落地；出口被占拒绝；小箱过、大箱不过；`ObjectOnly` 玩家被挡 / 箱子过；`PlayerOnly` 反之；旋转后地面舱口掉箱子；自环不无限循环；改连后箱子留在原房间；Reset 把别房间的箱子带回；`[Playtest]` 日志行。机器人夹具要新增"把箱子推过某扇门"的辅助。

## 7. 验收（lead）
`Tools/verify.sh play` 全绿；现有场景指纹逐字节不变（只有新沙盒是新增）；macOS 构建 0 错误；构建内 `-autoplay` 全序列 PASS 且新沙盒的主解 PASS；我在沙盒里手动试推、看扫描器截图。

## 8. 第 2 章教学顺序草案（机制落地后另写关卡设计文档，这里只给方向）
1. 2-01 推箱子穿过一扇墙门，压板在隔壁房间（唯一新规则）。
2. 2-02 地面舱口：旋转后把箱子推进舱口，落到下层房间。
3. 2-03 小箱 vs 大箱 + 有尺寸的门（小箱过、大箱要绕路或换门）。
4. 2-04 `ObjectOnly` 门：把箱子送到玩家去不了的房间压板，板给玩家的路供电。
5. 2-05 与 CONNECT 的替换语义结合：箱子过去之后改连，箱子留在那边。
6. 2-06 以后：与旋转、递归（05 的自环）叠加，最后一关综合。
共 8–10 关，节奏每关一个新点，沿用"每关一个新概念"的原则。
