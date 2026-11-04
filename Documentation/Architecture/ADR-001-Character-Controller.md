# ADR-001：角色控制器——自研 Kinematic Motor，不引入 KCC

- 状态：已采纳（Sprint 1，2026-11-03）；与 GDD v1.1 Q2 = b（6 轴 Up）一致
- 相关：GDD 7.8、3.5、7.7、8.4、12；Sprint 3（重力）、Sprint 2（房间旋转事务）

## 背景

Sprint 1 需要第一人称控制器，并且从一开始就要支持任意 Up 方向（首版 6 个轴向）。候选：

- **A. Kinematic Character Controller（KCC）**，Asset Store，作者 Philippe St-Amand，免费。
- **B. 自研 Kinematic Motor**（GDD 7.8 原本的建议）。

评估时间约 15 分钟，信息来自 Asset Store/论坛公开页面和 Unity Asset Store EULA，未下载试用（下载需要用户的 Asset Store 账号）。

## 对比

| 维度 | KCC | 自研 |
|---|---|---|
| 任意 Up 方向 | 支持（角色可绕任意轴旋转，示例里有星球重力） | 支持（所有查询相对 `transform.up`，已有测试覆盖） |
| 成熟度 | 处理台阶、斜坡、移动平台、刚体交互，经过大量项目检验 | 首版有滑动碰撞、地面吸附、跳跃、上台阶（0.3 m）；没有移动平台和刚体交互 |
| 维护 | 作者多年前转为免费；公开页面看不到 Unity 6 支持声明或近期更新 | 自己维护 |
| 许可 | Standard Unity Asset Store EULA：**不得把源码放进公开仓库** | 项目自有 |
| 获取 | 需用户登录 Asset Store、接受 EULA，并在每台机器/CI 上手动导入 | 无 |
| 与旋转事务（GDD 7.7）配合 | KCC 有自己的模拟循环（KinematicCharacterSystem、插值、PhysicsMover），旋转事务要绕开或改造它 | 状态全在一个组件里，`Teleport`/`Simulate` 可直接参与事务 |
| 作品集价值（GDD 12.2） | 核心重力/移动逻辑来自第三方，技术展示说服力弱 | "空间旋转如何统一更新玩家与重力"本身就是展示重点 |

## 决定

采用 **B：自研**。决定性因素依次为：

1. **许可**：GDD 12 的交付物包含 GitHub 链接。Asset Store EULA 下，KCC 源码不能进公开仓库，否则仓库要么私有，要么无法 clone 后直接构建和测试。
2. **GDD 8.4**：Room Graph、ROTATE、CONNECT、**重力**应保持为项目自有的可解释模块；玩家与重力的耦合正好落在这里。
3. **需求窄**：只需 6 个轴向、灰盒箱体几何，不需要移动平台和刚体推动。KCC 的大部分能力用不上，它的模拟循环反而会让 Sprint 2 的旋转事务更复杂。

## 代价与缓解

- 台阶、斜坡边缘、凸角卡顿等细节要自己补。缓解：每发现一个手感问题，先补一个 PlayMode 回归测试，再修。
- 上台阶已在 Sprint 1 实现（v1.1 §4.1 要求 0.3 m）。开发中踩过三个坑：角落法线把速度变成竖直分量、圆底落在高台角上绕过高度限制、上升判定误杀跳跃。都已有回归测试。
- KCC 公开的设计思路（skin、depenetration、ground snapping）可以参考，**不复制代码**。

## 第三方代码

本次没有引入任何第三方代码，`Assets/ThirdParty/` 仍为空，登记表见 `Documentation/ThirdPartyLicenses/README.md`。
