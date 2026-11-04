# 第三方资源登记（GDD 8.4）

引入任何外部代码、模型、贴图、音效、字体之前先在这里登记；文件放 `Assets/ThirdParty/<名称>/`。
Unity 官方 UPM 包（`Packages/manifest.json`）随引擎许可使用，不在此逐项登记。

| 名称 | 来源 URL | 作者 | 版本 | 许可证 | 署名要求 | 修改情况 | 使用范围 | 可进公开仓库 |
|---|---|---|---|---|---|---|---|---|
| （暂无） | | | | | | | | |

## 已评估但未采用

| 名称 | 结论 | 记录 |
|---|---|---|
| Kinematic Character Controller（Philippe St-Amand，Asset Store） | 不采用，自研 | `Documentation/Architecture/ADR-001-Character-Controller.md` |

## 规则

- Asset Store 资源适用 Standard Unity Asset Store EULA：**不得把源文件放进公开仓库**。如果要用，先和用户确认仓库可见性。
- 商业游戏中提取的模型、贴图、音频、反编译代码不得进入项目（GDD 8.4）。
