# S8C 音频候选清单（只调研，未下载任何文件）

调研日期 2026-11-06。已持有：Kenney Interface Sounds（select_001 / confirmation_001 / error_001），不再列。

## 0. 核实状态说明（先读）

- **kenney.nl 页面可读**（经 web-fetch 工具；直接 curl 返回 403，未做绕过）。每个包页面都有 "License: Creative Commons CC0"，链接指向 https://creativecommons.org/publicdomain/zero/1.0/。页面文字**没有**写出 "Creative Commons Zero" 全称，只有 "Creative Commons CC0" 加该链接。
- 页面**没有**显示：作者、包大小、格式（ogg/wav）、直接 zip URL（下载按钮是 `#inline-download` 占位锚点）、包内文件名。所以：
  - 作者：Kenney 的包通常署名 Kenney（www.kenney.nl），**页面未写，未核实**。
  - zip 直链：Kenney 的真实下载链接带哈希（形如 `https://kenney.nl/media/pages/assets/<slug>/<hash>/kenney_<slug>.zip`），**哈希页面看不到，无法给出**。需要用户在浏览器点下载，或由我之后用浏览器工具取链。
  - 大小、格式：未知。凭记忆 Kenney 音频包通常是 .ogg（部分另附 .wav），几 MB 量级——**仅为印象，未核实**。
- **下表"可能适用的文件名"全部来自我对这些包的记忆，未经页面或 zip 验证**，下载解压后必须对一遍。
- **OpenGameArt 所有页面对自动抓取返回 403**，下面的 OGA 条目只来自搜索结果摘要，**许可证、文件名均未核实**，必须在浏览器里逐页确认再决定。

## 1. Kenney 候选包（均为页面所示 CC0）

| 包 | 页面 | 文件数 | 页面所示许可 |
|---|---|---|---|
| Impact Sounds | https://kenney.nl/assets/impact-sounds | 130（v1.0，2019；tags: impact, foley） | Creative Commons CC0 |
| Sci-fi Sounds | https://kenney.nl/assets/sci-fi-sounds | 70（v1.0，2020；tags: sci-fi, space, engine） | Creative Commons CC0 |
| RPG Audio | https://kenney.nl/assets/rpg-audio | 50（v1.0，2014；tags: foley, rpg, footstep, weapon） | Creative Commons CC0 |
| UI Audio | https://kenney.nl/assets/ui-audio | 50（v1.0，2012；tags: button, switch, click） | Creative Commons CC0 |
| Digital Audio | https://kenney.nl/assets/digital-audio | 60（v1.0，2012；tags: space, laser） | Creative Commons CC0 |

其余 Kenney 音频包（Casino Audio、Voiceover Pack、Voiceover Pack (Fighter)、Music Jingles）与本游戏无关，未读。
备注：Kenney 另有 itch.io 全包 https://kenney.itch.io/kenney-game-assets（体积大，不建议）。

### 按角色的可能匹配（文件名未核实，来自记忆）

| 角色 | 首选包 | 可能的文件名（待验证） | 适配说明 |
|---|---|---|---|
| (a) 旋转：启动 / 持续 / 落位 | Impact Sounds + Sci-fi Sounds | impactMetal_heavy_00x（落位 thunk）；Sci-fi 的 engineCircular_00x / lowFrequency_explosion_00x / spaceEngine_*（持续低频嗡鸣，需自行做循环） | 落位 thunk 契合；持续 grind 非专门循环素材，可能要程序合成或循环剪辑 |
| (b) CONNECT：共鸣音 + 封门闷响 | Sci-fi Sounds（forceField_00x）+ Impact（impactPlate_heavy_00x / impactSoft_heavy_00x） | 同左 | 共鸣音可能偏"科幻"，可与已有 confirmation_001 叠；闷响匹配度高 |
| (c) 穿门 whoosh / 膜 | Sci-fi Sounds（forceField_00x、doorOpen_00x） | 同左 | 没有真正的 whoosh 包；可能需要程序合成噪声扫频 |
| (d) 推箱 scrape 循环 + 落地冲击 | Impact Sounds | impactGeneric_light_00x、impactWood_*、impactPlate_*、impactMetal_* | 落地冲击覆盖好；**scrape 循环 Impact 里大概没有**，需要程序合成或另找 |
| (e) 压板按下 / 松开 | UI Audio 或 Impact | UI Audio 的 switch*/click*/rollover*；Impact 的 impactMetal_light_* | 可用，偏 UI 味，需降音高 |
| (f) 水泥脚步 + 落地 | Impact Sounds | footstep_concrete_000 … 004（我记得有，未核实）；落地可用 impactSoft_heavy_* | Impact 包 tag 带 foley，应有；RPG Audio 也有脚步（多为泥地 / 木 / 雪 / 石材？未核实） |
| (g) 下落风声循环 | 无 | — | Kenney 无风声素材；建议程序合成（滤波噪声，速度驱动） |
| (h) 环境床：低频持续音 + 风 | 无 | — | 见 §3 结论 |
| (i) 滑块 tick | UI Audio | click* / tick 类 | 现有 select_001 可能已够用 |

## 2. OpenGameArt 候选（**全部未核实**：OGA 页面 403，仅来自搜索摘要）

| 条目 | URL | 摘要所称内容 | 摘要所称许可 | 状态 |
|---|---|---|---|---|
| Platformer sounds: terminal, interaction, door, shots, bang and footsteps | https://opengameart.org/content/platformer-sounds-terminal-interaction-door-shots-bang-and-footsteps | door_open.ogg、cogs.ogg（机械齿轮）等 | CC0（摘要） | 未核实 |
| electronic device loop | https://opengameart.org/content/electronic-device-loop | 硬盘运转声循环（"My hard disk at work, normalized"） | CC0（摘要） | 未核实；可当机械嗡鸣层 |
| 100 CC0 SFX #2 | https://opengameart.org/content/100-cc0-sfx-2 | 标签含 stone、loop、air、ambient | CC0（标题，摘要） | 未核实 |
| ambience pack 1 sci fi horror | https://opengameart.org/content/ambience-pack-1-sci-fi-horror | 环境循环；类型标 Music | CC0（摘要） | 未核实；有"恐怖"调性，风格可能不合 |
| dark sci fi audio pack | https://opengameart.org/content/dark-sci-fi-audio-pack | Ambient space loopable | CC0（摘要） | 未核实 |
| Fantozzi's Footsteps (Grass/Sand & Stone) | https://opengameart.org/content/fantozzis-footsteps-grasssand-stone | 草 / 沙 / 石脚步 | CC0（摘要） | 未核实；石材脚步或可替代 |
| Door Open, Door Close Set / 50 CC0 Sci-Fi SFX | https://opengameart.org/content/cc0-sound-effects（集合页） | 集合条目，未打开 | 各条目不同 | 未核实 |
| ~~Footsteps on different surfaces~~ | — | 有 concrete | **CC-BY 3.0** | **排除**（非 CC0） |
| ~~JC Sounds Mechanical Pack~~ | — | 机械 | **CC-BY 4.0** | **排除** |

Freesound（最后一行，未验证、需登录、不使用）：可能有 "concrete footsteps"、wind loop、drone 类素材；许可逐条不同，本项目暂不采用。

## 3. 推荐最小选择

**两个 zip：Kenney Impact Sounds + Kenney Sci-fi Sounds**（均为页面所示 CC0）。
- 总大小：**未知**（页面不显示；凭印象合计约十几 MB 以内，未核实）。
- 覆盖：(a) 落位 thunk、(b) 封门闷响 + 共鸣音（部分）、(c) 穿门（勉强）、(d) 落地冲击、(e) 压板（可用）、(f) 水泥脚步 / 落地（若 footstep_concrete_* 确实存在）。
- 可选第三个：**UI Audio**（压板 click、滑块 tick），若现有 Interface Sounds 不够。

**未覆盖 / 建议程序合成**：
- (g) 下落风声循环：无 CC0 来源已验证 → 程序合成（带通滤波噪声，随速度调增益与截止）。
- (h) 环境床（低频持续嗡鸣 + 风，无旋律）：Kenney 没有；OGA 的环境包未核实，且风格偏恐怖。**结论：程序合成更合适**——低频正弦 / 滤波噪声叠加，可循环、体积小、可随房间调参，也避开许可与调性风险。
- (a) 旋转持续 grind 循环、(d) 推箱 scrape 循环：Kenney 包里大概率没有现成循环 → 程序合成（噪声 + 共振滤波），或在 Impact 里挑素材做循环剪辑。
- (c) 穿门 whoosh：Kenney 无；程序合成噪声扫频最稳。

## 4. 下一步（需要用户决定）

1. 同意下载 Impact Sounds + Sci-fi Sounds（是否加 UI Audio）？下载需在浏览器点 Kenney 页面的 Download（zip 直链页面看不到）；若授权，我可用浏览器工具去取。
2. 解压后核对文件名与大小，再把来源、作者、许可记录到 `Documentation/ThirdPartyLicenses/`。
3. OGA 条目只有在用户愿意在浏览器里人工确认许可后才考虑；默认不使用。
