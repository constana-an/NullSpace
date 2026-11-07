# S8C 音频 — 实现契约（lead 冻结，改动需经 lead）

需求：计划 §5 S8C（SYS-06）+ GDD 5.5（每个空间操作有 开始 / 过程 / 完成 三段反馈）。用户拍板（2026-11-06）：
- 素材：Kenney CC0 三包已下载并登记（`Assets/ThirdParty/Kenney{ImpactSounds,SciFiSounds,UiAudio}` + 早先的 `KenneyInterfaceSounds`），许可见 `Documentation/ThirdPartyLicenses/README.md`。**只用这些；不得再引入其他音频文件。** 需要别的声音一律程序合成。
- 音乐 = 只有环境氛围层（低频持续音 + 风），**无旋律**；06 结尾停止。
- 保留程序合成作为缺省回退：任一 clip 缺失 / 加载失败时行为 = 现在的合成声。

## 0. 与计划的偏差（需记录）
计划写"AudioMixer（环境 / 音乐 / 效果 / UI）"。Unity 没有公开 API 以代码创建 `.mixer` 资产，而本工程规则是不手改资产。所以用**运行时 `AudioBus`**（4 条总线 × 每源基础音量 × 设置音量 × 临时压低系数）代替；语义等价，且可单测。不使用 AudioMixer 资产。

## 1. 公开 API（冻结）
命名空间 `NullSpace.Audio`（新 asmdef 不要建，放进 `NullSpace.Runtime`，目录 `Scripts/Audio/`）。

```csharp
public enum AudioBusId { Ambient, Music, Sfx, Ui }

public static class AudioBus {
  // 有效音量 = master × group × duck。Ambient/Music 属 "Music" 设置，Sfx/Ui 属 "Effects" 设置。
  public static float Effective(AudioBusId bus);
  public static void SetDuck(AudioBusId bus, float factor01);   // 0..1，结尾淡出用；ResetDucks() 清空
  public static void ResetDucks();
  // 注册后 AudioBus 负责写 source.volume = baseVolume × Effective(bus)（设置 / duck 变化时重写）
  public static void Register(AudioSource source, AudioBusId bus, float baseVolume);
  public static void Unregister(AudioSource source);
  public static float BaseVolume(AudioSource source);            // 测试用
}
```
- 订阅 `GameSettings.Changed`，立即生效。注册表用弱引用 / 销毁时清理，场景切换不泄漏。
- 不得再有代码直接乱写已注册源的 `volume`（`EndingDirector` 现有的"缩放全部 AudioSource"逻辑改为 `AudioBus.SetDuck` + 它自己风声源注册到 `Ambient`）。

```csharp
public enum SoundId {
  FootstepConcrete, LandSoft,                         // 脚步 / 落地
  RotateStart, RotateSettle, RotateLoop,              // 旋转：开始 / 完成 / 过程
  ConnectSelect, ConnectCommit, ConnectSeal, Reject,  // CONNECT：选源 / 连接共振 / 封门闷响 / 拒绝
  TraverseStart, TraversePass, TraverseArrive,        // 穿门三段
  BoxContact, BoxScrape, BoxLand,                     // 推箱：接触 / 滑动（loop，合成）/ 落地
  PlatePress, PlateRelease,                           // 压板
  UiHover, UiConfirm, UiTick,                         // 菜单 / 滑条
  FallWind, AmbientDrone, AmbientWind                 // 下落 / 环境层（合成）
}
public static class SoundBank {
  public static bool HasClips(SoundId id);            // false = 用合成回退
  public static AudioClip Pick(SoundId id);           // 同 id 多个变体时轮换（不连续重复同一个）
  public static string LastPickedName(SoundId id);    // 测试用
}
```
- 数据：`ScriptableObject` `SO_SoundBank`（`Assets/_Project/Resources/SO_SoundBank.asset`，**入库**，由 `Scripts/Editor/SoundBankBuilder.cs` 生成，`SoundBankBuilder.BuildBatch` 可批处理调用；`LevelSceneGenerator` 的批处理入口里也要调用，保证干净 clone 后"生成 → 测试 → 构建"成立）。运行时 `Resources.Load`，找不到 = 全部回退合成。
- `Scripts/Editor/SoundBankBuilder.cs` 是音频文件，归 kimi（`Editor/Art*` 不碰）。

## 2. 素材映射（只可从这些文件里选；表内为首选，变体 = 同名序号）
| SoundId | 文件（`Assets/ThirdParty/…`） | 备注 |
|---|---|---|
| FootstepConcrete | KenneyImpactSounds/footstep_concrete_000–004 | 音量 / 音高随机 ±5 % |
| LandSoft | impactSoft_heavy_000–002 | 随冲击速度缩放音量 |
| RotateStart | impactMetal_heavy_000–001 | 低通 / 降音高让它更"重" |
| RotateLoop | KenneySciFiSounds/engineCircular_000–002 | 先检验首尾是否可无缝循环；不可则用两个源交叉淡入，或回退合成 |
| RotateSettle | impactPlate_heavy_000–002 | |
| ConnectSelect / Reject | KenneyInterfaceSounds/select_001 / error_001 | 现状已用 |
| ConnectCommit | forceField_000–004 | 共振；仍叠加现有合成的上行音 |
| ConnectSeal | KenneySciFiSounds/doorClose_000–002 | 旧伙伴变密封时 |
| TraverseStart / Pass / Arrive | doorOpen_000–002 / forceField（另一个序号）/ impactPlate_medium_000 | 淡黑下三段 |
| BoxContact / BoxLand | impactPlate_light_000–002 / impactSoft_heavy_000–002 | |
| BoxScrape | **合成**（带通噪声，音量随箱速） | 无素材 |
| PlatePress / Release | impactPlate_light_00x（另一个序号）/ impactPlate_medium_001 | |
| UiHover / UiConfirm | 现有 KenneyInterfaceSounds select_001 / confirmation_001 | 不变 |
| UiTick | KenneyUiAudio/click3 或 rollover1 | 设置滑条拖动 |
| FallWind | **合成**（现有 FallFeedback） | |
| AmbientDrone | **合成**低频持续音（约 40–70 Hz 基频，慢速幅度漂移）；可选叠 KenneySciFiSounds/spaceEngineLow_000–001 低音量循环（须验证可循环） | Music 总线 |
| AmbientWind | **合成**（现有 EndingDirector 风声同源） | Ambient 总线 |
> 实际文件名以 `Assets/ThirdParty` 现有文件为准；不要引用不在目录里的文件。每个选用文件必须能在 `README.md` 的"选用"范围里找到（没找到 = 先报告 lead 补登记）。

## 3. 反馈三段表（GDD 5.5 验收依据）
| 操作 | 开始 | 过程 | 完成 | 接入点（现有） |
|---|---|---|---|---|
| ROTATE | RotateStart（Begin 通过、进入 Rotating） | RotateLoop，音量 / 音高随 progress | RotateSettle（Commit） | `RoomRotationAudio`（保留类与 `Play(duration)` / `Stop` / `PlayedCount`，内部换素材） |
| CONNECT | ConnectSelect（选源） | 目标切换 = UiHover 级 tick（现有） | ConnectCommit + 旧伙伴封门时 ConnectSeal；拒绝 = Reject | `SpatialFeedbackAudio`（`SpatialCue` 保留，可追加枚举末尾 `Seal`） |
| 穿门 | TraverseStart（进入 Transitioning） | TraversePass（淡黑中） | TraverseArrive（淡入开始） | 同上，`SpatialCue.Traverse` 拆三段或追加 |
| 推箱 | BoxContact（开始被推） | BoxScrape（loop，音量 = 箱速 / 推速） | BoxLand（落地冲击 > 阈值）；停止推 = 淡出 scrape | `MovableBody` 事件（需要时在 `MovableBody` 加事件，不改行为） |
| 压板 | — | — | PlatePress / PlateRelease（去抖翻转的同一帧） | `PressurePlate` 现有状态事件 |
| 下落 | — | FallWind（现有 `FallFeedback`） | LandSoft（`PlayerMotor.Landed`） | 现有 |
| 脚步 | — | FootstepConcrete（`Footstep` 事件） | LandSoft | `PlayerFootstepAudio` |
每个 clip 播放都走 `SoundPlayer`（见 §5）；所有 Sfx 源注册到 `Sfx`，菜单 / 滑条到 `Ui`。

## 4. 环境层（`Scripts/Audio/AmbientDirector.cs`，场景对象 `AmbientDirector`，所有关卡有，MainMenu 也有）
- 开局淡入 AmbientDrone（Music 总线）+ AmbientWind（Ambient 总线）；两层都程序合成，生成为无缝循环（≥ 8 s，首尾样本一致）。
- 玩家重力方向 / 房间不同时可轻微改变滤波（可选）；**不得产生旋律或节奏**。
- `EndingDirector` 进入 `Detaching` 时 AmbientDirector 在 2 s 内把 Music / Ambient 压到 0（`AudioBus.SetDuck`）；结尾自己的风声（原 0.35，1.5 s 淡入）保留并注册到 `Ambient` 之外的独立源，不被压低。`ResetDucks` 在关卡 / 场景开始时调用。
- 公开：`AmbientDirector.IsPlaying`、`MusicLayerActive`（Music 总线上有声）、`StopMusicLayer(float fadeSeconds)`、`Resume()`。06 结尾后进入主菜单时主菜单自己的 AmbientDirector 重新淡入（主菜单有轻环境层，音量低）。
- 减少运动 / 淡出分支同样停止音乐层。

## 5. 播放器与池
`NullSpace.Audio.SoundPlayer`（单例场景对象，`DontDestroyOnLoad` 可选，但不得泄漏重复实例）：
```csharp
public static AudioSource PlayAt(SoundId id, Vector3 pos, float volume = 1f, float pitch = 1f, AudioBusId bus = AudioBusId.Sfx); // 池化，3D 空间混合 0.6
public static AudioSource Play2D(SoundId id, float volume = 1f, float pitch = 1f, AudioBusId bus = AudioBusId.Sfx);
public static int PlayedCount { get; }  public static SoundId LastId { get; }   // 测试用
```
- 无 clip 时调用调用方传入的合成回退（`Func<AudioClip>`），或返回 null。池满时抢占最旧的非 loop 源。
- 批处理 / 无音频设备：不抛异常。

## 6. 设置（`Core/GameSettings` + `UI/SettingsView` + `UI/Settings.uxml`）
- `GameSettings`：`MasterVolume` / `MusicVolume` / `EffectsVolume`（0..1），`SetMasterVolume(float)` 等；`DefaultMasterVolume = 1f`、`DefaultMusicVolume = 0.6f`、`DefaultEffectsVolume = 1f`（与测试一致，常量必须同值）；`ResetToDefaults` 也复位音量；`Changed` 照发；`Describe` 追加音量。
- Settings.uxml 加三个 `ui:Slider`（`settings-master-volume` / `settings-music-volume` / `settings-effects-volume`，0–1，复用 `settings-slider` class，不改布局风格）；拖动时 `UiTick`（节流 ≥ 80 ms，`Ui` 总线，暂停时 timeScale = 0 也能响）。
- 文案走 `UiText`（`UiStrings.json` 新键，中英都要）；**加了中文必须重建字体子集（`Tools/subset_ui_font.py`）**，`FontCoverageTests` 会拦。
- UI 文案不写死按键。

## 7. 文件归属
| 谁 | 可写 |
|---|---|
| kimi | `Scripts/Audio/**`（新）、`Scripts/Editor/SoundBankBuilder.cs`（新）、`Scripts/Editor/LevelSceneGenerator.cs`（仅加一行调用 BuildBatch）、`Resources/SO_SoundBank.asset`、`Scripts/Core/GameSettings.cs`、`Scripts/Core/UiText.cs` + `Resources/UiStrings.json`、`Scripts/UI/{SettingsView,MainMenuView,GameMenuView}.cs`（仅音频 / 音量部分）、`UI/Settings.uxml`、`Scripts/Rooms/{SpatialFeedbackAudio,RoomRotationAudio,FallFeedback}.cs`、`Scripts/Player/PlayerFootstepAudio.cs`、`Scripts/Puzzles/EndingDirector.cs`（仅音频部分）、`MovableBody.cs` / `PressurePlate` 里新增事件（不改行为）、`Tools/subset_ui_font.py` 的运行与产物字体 |
| codex | `Tests/**` |
| 只读 | `Art/**`、`Scripts/Editor/Art*`、`UI/Theme*.uss`、`UI/NullSpaceRuntimeTheme.tss`、关卡 JSON（美术线 subagent 并行中，**不要碰**） |
| lead | 本文档、`ThirdPartyLicenses/README.md`、`StreamingAssets/ThirdPartyNotices.txt`、验收 |

**单工作区并行**：美术线同时在改 `Scripts/Editor/Art*`。你的改动要**随时保持可编译**（整文件原子写入，不要留半成品超过几分钟）；所有 Unity 调用只走 `Tools/verify.sh`（带锁，会排队）。不要 `git commit`。

## 8. 测试（codex，只写不跑；实现完成后）
| 测试 | 断言 |
|---|---|
| EditMode `AudioBusTests` | Effective = master × group × duck；Music 设置管 Ambient + Music，Effects 管 Sfx + Ui；设置变更后已注册源 volume 立即更新；Unregister 后不再写；SetDuck / ResetDucks |
| EditMode `GameSettingsAudioTests` | 默认常量与 `GameSettings` 一致；Set → 读回；ResetToDefaults 复位；越界夹到 0..1 |
| EditMode `SoundBankTests` | `SO_SoundBank` 每个 `SoundId`：标为"素材"的至少 1 个 clip（表 §2），标为"合成"的 `HasClips == false` 且回退不为 null；每个 clip 路径在 `Assets/ThirdParty/Kenney*` 下且在登记表里有对应行；Pick 不连续重复 |
| EditMode `LicenseRegisterTests` | `ThirdPartyNotices.txt` 与每个 ThirdParty 音频目录的 `License.txt` 一致；无 `Assets` 下其他音频文件 |
| PlayMode `AudioFeedbackPlayTests` | 旋转（开始 / loop / settle 三段 id 依次出现）、CONNECT 成功 / 拒绝、穿门三段、推箱 contact / land、压板 press / release、落地、脚步各自触发 `SoundPlayer.LastId`；clip 缺失时（测试里临时清空 bank）仍触发回退且不抛异常 |
| PlayMode `AmbientPlayTests` | 关卡开始 `MusicLayerActive`；06 结尾 `Detaching` 后 2.5 s 内 Music/Ambient 有效音量 ≈ 0 而结尾风声 > 0；Reset 不重复叠加环境层；主菜单有环境层 |
| PlayMode `SettingsAudioPlayTests` | 设置页三个滑条存在、拖动改变 `GameSettings` 与总线；暂停中拖动仍有 UiTick；重启保留（PlayerPrefs） |
| 既有 | `FontCoverageTests`、`NoHardcodedUiTextTests`、`UiStringsTests`、`InputHygienePlayTests` 不回归 |

## 9. 验收（lead）
`Tools/verify.sh play` 全绿；`SoundBankBuilder` 在干净 clone（删 Library 后第一次批处理）能生成；macOS 构建 0 错误；构建内 `-autoplay` 全部 PASS；Player.log 无音频异常；`ThirdPartyNotices.txt` 含三包许可；我在构建里听 / 看日志核对三段反馈（你不能替我"听"，所以每个 `SoundId` 触发时要打一行 `[Audio] play <id> clip=<name|synth> bus=<bus>` 日志，Development 构建才打）。
