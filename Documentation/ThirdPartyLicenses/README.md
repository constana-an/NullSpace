# 第三方资源登记（GDD 8.4）

引入任何外部代码、模型、贴图、音效、字体之前先在这里登记；文件放 `Assets/ThirdParty/<名称>/`。
Unity 官方 UPM 包（`Packages/manifest.json`）随引擎许可使用，不在此逐项登记。

| 名称 | 来源 URL | 作者 | 版本 | 许可证 | 署名要求 | 修改情况 | 使用范围 | 可进公开仓库 |
|---|---|---|---|---|---|---|---|---|
| Noto Sans SC（Null Space Sans SC 子集） | [Google Fonts](https://github.com/google/fonts/tree/a85815a42757630ce188fdad368c2dfc444d4773/ofl/notosanssc) | Adobe / Noto 项目 | a85815a42757630ce188fdad368c2dfc444d4773 | SIL OFL 1.1（不是 CC0） | 随字体保留版权与 OFL 全文；不要求在游戏画面署名 | 固定为 400 Regular、按字集子集化、改名 Null Space Sans SC | S7C：全部 UI Toolkit 文本（HUD、扫描器、菜单、结尾）的中英双语字体；Theme.uss 经 `-unity-font-definition` 全量接入 | 是，保留 OFL |
| Kenney Interface Sounds | [作者发布页](https://opengameart.org/content/interface-sounds) / [官网](https://kenney.nl/assets/interface-sounds) | Kenney | 1.0（2020-02-11） | CC0 | 无强制署名；保留作者许可文件 | 只选用 3 个原始 OGG，未修改音频 | S8C：选择 select_001、确认 confirmation_001、拒绝 error_001；不替代机制核心声音 | 是 |
| Kenney Impact Sounds（选用 29 个） | S8C 的 18 个：[kenney.nl](https://kenney.nl/assets/impact-sounds) 官方 zip；Ch5 的 11 个：网络公开，实际下载自 GitHub 镜像 [Boyquotes/kenney-impact-sounds-for-godot](https://github.com/Boyquotes/kenney-impact-sounds-for-godot)（`https://raw.githubusercontent.com/Boyquotes/kenney-impact-sounds-for-godot/main/addons/kenney%20impact%20sounds/impact_bell_heavy_000.ogg` 等） | Kenney | 1.0（2019-12-19） | CC0（包内 License.txt 原文） | 无强制署名 | S8C 的 18 个：原始 OGG 未修改，原 zip SHA-256 `029d734af1582474edf3a694d1b0cebc97c1c152f2f39fa34d4c2bafc5de77f8`；Ch5 的 11 个（2026-11-30，Antigravity 下载）：音频未修改，只把镜像文件名 `impact_bell_heavy_000` 改成驼峰 `impactBell_heavy_000`，没有可对照的官方 zip 校验 | S8C：footstep_concrete_000–004、impactSoft_heavy_000–002、impactPlate_heavy/light/medium、impactMetal_heavy_000–001；Ch5：impactBell_heavy_000–001、impactMining_000–002、impactGlass_light_000–002、impactMetal_light_000–002 | 是 |
| Kenney RPG Audio（选用 5 个） | 网络公开，实际下载自 GitHub 镜像 [Boyquotes/kenney-rpg-audio-for-godot](https://github.com/Boyquotes/kenney-rpg-audio-for-godot)（`https://raw.githubusercontent.com/Boyquotes/kenney-rpg-audio-for-godot/main/addons/kenney%20rpg%20audio/creak_1.ogg` 等；License.txt = 镜像仓库的 `LICENSE`） | Kenney | 未标版本 | CC0 1.0 Universal | 无强制署名 | 音频未修改，文件名同镜像；没有可对照的官方 zip 校验（2026-11-30，Antigravity 下载） | Ch5：creak_1–3、metal_click、metal_latch（镜机 / 铜锁 / 石门辅助） | 是 |
| VSCO-2 Community Edition（选用 10 个） | 网络公开，实际下载自作者仓库 [sgossner/VSCO-2-CE](https://github.com/sgossner/VSCO-2-CE) 的 master 分支（`https://raw.githubusercontent.com/sgossner/VSCO-2-CE/master/…`，逐文件见下方「VSCO-2-CE 取样对照」） | Versilian Studios（Sam Gossner 等） | Community Edition（未标版本号） | CC0 1.0 Universal（仓库 `LICENSE` 原文，存为 License.txt） | 无强制署名 | 去掉起音前的静音、截到 5–7.5 s 并加 10 ms 淡入 / 0.45 s 淡出，峰值归一化到 −4 至 −6 dBFS；输出 **双声道** 44.1 kHz 16-bit PCM WAV（Unity 导入为 Vorbis） | Ch5 室内乐配乐（钢琴 / 竖琴 / 大提琴 / 管风琴 / 管钟 / 弓擦钹）：vsco_piano_A3、vsco_piano_A4、vsco_harp_D4、vsco_harp_A4、vsco_cello_D2、vsco_cello_A2、vsco_organ_C3、vsco_organ_Fs3、vsco_bell_G4、vsco_bowed_cymb | 是 |
| Kenney Sci-fi Sounds（选用 16 个） | [kenney.nl](https://kenney.nl/assets/sci-fi-sounds) | Kenney | 1.0（2020-10-11） | CC0 | 无强制署名 | 未修改，仅挑选；zip SHA-256 `119340f351a5098ad814f78719438c0da355a9ce8a4c8a3af6a8d48aa3d49e04` | S8C：forceField_000–004、doorClose/doorOpen_000–002、engineCircular_000–002、spaceEngineLow_000–001 | 是 |
| Kenney UI Audio（选用 4 个） | [kenney.nl](https://kenney.nl/assets/ui-audio) | Kenney | 未标版本 | CC0 | 无强制署名 | 未修改，仅挑选；zip SHA-256 `946fc23a63d535d693eb31b2eabb80c8c28d6351e2186b344ceb71b2cb1d5eb6` | S8C：click3、rollover1、rollover2、switch1（设置滑条 tick 等） | 是 |
| Noto Sans SC（上游完整可变字体，仅本机） | [Google Fonts 同一固定提交](https://github.com/google/fonts/tree/a85815a42757630ce188fdad368c2dfc444d4773/ofl/notosanssc) | Adobe / Noto 项目 | 2.004-H2，SHA-256 `a3041811a78c361b1de50f953c805e0244951c21c5bd412f7232ef0d899af0da` | SIL OFL 1.1 | 同上 | 字体文件不进仓库、不进构建（`LocalFonts/NotoSansSC/`，.gitignore）；只在 Blender 编译时把字形轮廓转成网格 | 第 4 章 School_v1：黑板标语、黑板报、门牌等场景文字（用户 2026-11-15 同意下载） | 字体文件不入库；生成的网格可以 |
| 东南大学校训「止於至善」标准字（横排矢量） | [seuthesis-word.github.io/seu-vis.html](https://seuthesis-word.github.io/seu-vis.html)（第三方从东南大学官网《视觉识别系统·基础部分》A6 校训导出） | 字形：集王羲之书；标识：东南大学 | SVG SHA-256 见 `LocalFonts/SEU_Motto/`（2026-11-15 下载） | **无明示许可**。字形为王羲之书法（公有领域）；选字与排布是东南大学对外使用的校训标识，来源页注明「请尊重原作者版权，在合适的场合使用」 | 无法确认 | 只取四个字的轮廓转成网格；不带校徽、校名 | 第 4 章 School_v1：教室黑板上方的校训；第 4 章标题为「止于至善」 | 源文件不入库。**用户 2026-11-15 知悉可辨识 / 校方异议风险后决定原样使用** |


### VSCO-2-CE 取样对照（2026-11-30，Antigravity 下载与处理；用户 2026-11-30 同意保留）

| 项目文件 | 上游文件（仓库内路径） |
|---|---|
| vsco_piano_A3.wav | `Keys/Upright Piano/Player_dyn2_rr1_018.wav` |
| vsco_piano_A4.wav | `Keys/Upright Piano/Player_dyn2_rr1_024.wav` |
| vsco_harp_D4.wav | `Strings/Harp/KSHarp_D4_mf.wav` |
| vsco_harp_A4.wav | `Strings/Harp/KSHarp_A4_mf.wav` |
| vsco_cello_D2.wav | `Strings/Cello Section/susvib/susvib_D2_v1_1.wav` |
| vsco_cello_A2.wav | `Strings/Cello Section/susvib/susvib_A2_v1_1.wav` |
| vsco_organ_C3.wav | `Keys/Organ/Quiet/NT5_Man3Quiet_134_rr1.wav` |
| vsco_organ_Fs3.wav | `Keys/Organ/Quiet/NT5_Man3Quiet_140_rr1.wav` |
| vsco_bell_G4.wav | `Percussion/TB_hit_G4_v4_rr1.wav` |
| vsco_bowed_cymb.wav | `Percussion/susCymb1-bow-4.wav` |

第 5 章这 26 个素材（Kenney Impact 11、Kenney RPG Audio 5、VSCO 10）由 Antigravity 在用户「允许补充少 CC0 素材，你可以自行补充」之后下载；具体清单由用户 2026-11-30 事后确认保留，不重新下载。

## S7C / S8C 接入范围（2026-11-06）

- **S7C 中英双语（SYS-05）已实现**：全部玩家可见文案走 `Core/UiText` 键值表（`Assets/_Project/Resources/UiStrings.json`，`{"entries":[{"key","en","zh"}]}`），设置菜单 LANGUAGE 项切换、即时生效、PlayerPrefs 持久化。按键名仍从 Input System 绑定取，房间/Socket 编号与数字不翻译。不用 Unity Localization 包（冻结契约：`Documentation/Architecture/S7_Art_I18n_Design.md`）。
- 字体包只包含 `Assets/ThirdParty/NotoSansSC/NullSpaceSansSC-Regular.ttf`。完整上游字体仅用于本地子集化，不放进 Assets 或构建。字集 = UiStrings.json 全部 zh 字符 + 可打印 ASCII + 按键/符号（度 × → − 等），按 `Tools/subset_ui_font.py` 从表内 zh 字段派生；`UI_Font_Corpus.txt` 由脚本重新生成，与字集一致。它不是完整中文字库。
- 子集化：安装 Python `fonttools`（建议临时虚拟环境），执行 `python Tools/subset_ui_font.py /本地路径/NotoSansSC-variable.ttf`。脚本会检查字形覆盖、静态字重和子集大小。保留 ASCII 是为了覆盖运行时房间编号、计数和设备按键名。
- 菜单按钮悬停或取得焦点播放选择音，激活按钮播放确认音；CONNECT 的选源、切换目标和拒绝操作使用同一组界面音效。旋转重量感、连接共振、穿门、通关和重置仍使用项目原有声音。
- `Assets/ThirdParty/` 保留两项资源的原始许可；`Assets/StreamingAssets/ThirdPartyNotices.txt` 随游戏分发版权和许可全文。

**移植说明（2026-11-06）**：以上素材与许可文档原先只存在于已废弃的 `~/Documents/...` 旧副本（基于 Sprint 4 代码）。现已原样搬到 `~/Dev/NullSpace`；旧副本里的代码改动**没有照搬**，按当前架构在 S7C（字体 / 双语）和 S8C（界面音效）里重新接入。下面的"验收记录"是旧副本上的记录，新工程的验收以 S7C / S8C 为准。

资源校验：上游 Noto Sans SC 版本为 `2.004-H2`，原始 TTF 的 SHA-256 为 `a3041811a78c361b1de50f953c805e0244951c21c5bd412f7232ef0d899af0da`；Kenney 原始 ZIP 为 `f2193d072726d6758a5f7871b2dcc54dcce0d5c35c6f0a62f92549b327c81232`。S7C 双语子集（fonttools 4.68.0，固定提交 a85815a 重新下载并校验 SHA-256 一致）当时包含 269 个 Unicode 码点、59,952 字节。**当前子集**（2026-11-28，第 5 章评审修复的文案后用同一份本地上游字体重建）包含 533 个码点，大小 128,784 字节（子集 SHA-256 `e4af70e480f3261066224df8e62446c2ee3f33b002d5dc84ff258f7aa7726de7`）；每次重建后更新这三项。三段 OGG 共 21,809 字节。

验收记录：2026-11-05，EditMode 92/92、PlayMode 45/45 通过。新增集成检查验证了 UI 的实际字体引用、中文验收字形、暂停时音效、菜单选择和确认音，以及连接共振仍使用原有声音。macOS 构建通过（0 errors，原有玻璃 Shader 警告 1 条），独立构建自动通关及重置 PASS（12.5 s）；包内许可文件与源文件一致。图形编辑器启动后退出，就绪检查未发现实例，因此中文界面截图验收未完成。

## 已评估但未采用

| 名称 | 结论 | 记录 |
|---|---|---|
| Kinematic Character Controller（Philippe St-Amand，Asset Store） | 不采用，自研 | `Documentation/Architecture/ADR-001-Character-Controller.md` |

## 规则

- Asset Store 资源适用 Standard Unity Asset Store EULA：**不得把源文件放进公开仓库**。如果要用，先和用户确认仓库可见性。
- 商业游戏中提取的模型、贴图、音频、反编译代码不得进入项目（GDD 8.4）。
