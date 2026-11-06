# S7A 美术套件 + S7C 中英双语 — 实现契约（lead 冻结，改动需经 lead）

## 分工与文件归属
| 谁 | 内容 | 可写文件 |
|---|---|---|
| kimi-build | S7C 双语（SYS-05）+ 设置里的语言项 + 字体子集重建 | `Scripts/Core/UiText.cs`、`GameSettings.cs`、`Scripts/UI/**`、`Scripts/Rooms/` 与 `Scripts/Puzzles/` 里**只为把写死的英文换成 `UiText` 键**的改动、`Assets/_Project/UI/**`（UXML / USS / PanelSettings / 主题）、`Assets/_Project/Resources/**`、`Assets/ThirdParty/NotoSansSC/**`、`Documentation/ThirdPartyLicenses/**`、`Tools/subset_ui_font.py` |
| Claude subagent | S7A 美术套件（Art_v2 覆盖 S7B~S10B 新部件） | `Scripts/Editor/Art*.cs`、`Scripts/Editor/LevelPresentationBuilder.cs`、`Scripts/Puzzles/MovableBodyVisuals.cs`、`Scripts/Rooms/PowerIndicator.cs`（只改外观）、`Assets/_Project/Art/**`、`Tools/Blender/**`、`Documentation/ArtBible/**` |
| codex-test | 测试 | `Tests/**` |

两边不碰对方的文件。S7A **这一轮不改 UI 主题**（UI 文件归 S7C），扫描器 / 菜单主题放到 S7C 合入之后。

## S7C 中英双语（kimi）
**决定**：不用 Unity Localization 包（它依赖 Addressables，会改构建流程）；扩展现有 `UiText` 键值表。
```csharp
namespace NullSpace.Core
public enum UiLanguage { English, Chinese }
public static class UiText {
  public static UiLanguage Language { get; set; }            // 设置时触发 LanguageChanged；持久化在 GameSettings（PlayerPrefs）
  public static event Action LanguageChanged;
  public static string Get(string key, params object[] args); // 当前语言；缺中文时回退英文；键不存在返回 "#key"
  public static IReadOnlyCollection<string> Keys { get; }
  public static string Get(UiLanguage lang, string key, params object[] args); // 测试用
}
```
- 表：`Assets/_Project/Resources/UiStrings.json`（`{"entries":[{"key","en","zh"}]}`），运行时 `Resources.Load<TextAsset>("UiStrings")`。现有 `s_English` 字典迁进去。
- **全部玩家可见文案**进表：主菜单、暂停、设置、完成画面、结尾标题 / 统计、HUD toast、提示、旋转 / 连接 / 穿门拒绝原因（含 `BOX IN THE WAY`、`EXIT BLOCKED AT …`）、扫描器表头与状态（`OFFLINE`、`PLATE …`、`BLOCKED`）、按键提示。房间 / Socket 编号（`R_02`）、数字、**按键名**（仍从 Input System 绑定取）不翻译。
- 切换语言**即时生效**（所有可见 UI 刷新）、重启保留；设置菜单增加"语言 / LANGUAGE"项。
- 字体：所有 UI Toolkit 文本使用 `Null Space Sans SC`（含 ASCII），用 UI Toolkit 字体资产（FontAsset）；不用 TextMeshPro、不用 uGUI。
- 字体子集：用 `Tools/subset_ui_font.py` 按"表里全部 `zh` 字符 + 可打印 ASCII + 按键符号"重建。上游字体按 `Documentation/ThirdPartyLicenses/README.md` 记录的固定提交下载，**SHA-256 必须与记录一致**，不一致就停下报告。上游完整字体不进 Assets。更新 README 的码点数 / 大小。
- 中文文案风格：简短、动词开头，与英文同义；关卡名如 `01  入口`（保留编号）。

## S7A 美术套件（Claude subagent）
Art_v2 风格下，S7B~S10B 新增部件全部脱离灰盒外观：箱子、托盘框、压力板面、供电指示灯与指示牌、**供电电缆涂装**（Signal Red 细线：从托盘沿墙 / 天花板画到被供电门框；跨房间时画到托盘旁指示牌）、离线膜、外部立面板 / 门房 / Peach 小路。相位表现与递归膜保持现有实现（可调色）。验收：每个新部件一张截图（`Screenshots/`，用 Editor `capture`，开 Editor 前先拿 `Logs/.verify.lock`、结束释放），`ArtMaterialAudit` 无灰盒回退；ArtBible 补一节部件表。

## 验收（lead）
`Tools/verify.sh play` 全绿；构建 0 错误；构建内 `-autoplay` 七关 PASS；中文界面截图（主菜单、HUD、扫描器、设置、结尾标题）无缺字、无溢出。
