# 第三方资源登记（GDD 8.4）

引入任何外部代码、模型、贴图、音效、字体时在这里登记；文件放 `Assets/ThirdParty/<名称>/`。
**2026-12-04 用户定：可以直接下载，不必先问用户。** 条件：许可允许商用和修改（CC0 优先；CC-BY 要署名）；不用从其他游戏 / 影视扒出来的、或没有明示许可的素材；下载当时就登记一行（含 SHA-256）。模型原件放 `Tools/Blender/third_party/<名称>/`（LFS 入库），经 Blender 改成本章风格后再进 `Art/Models/Parts/`（见 `Documentation/ArtBible/Blender_Asset_Pipeline.md`）。
Unity 官方 UPM 包（`Packages/manifest.json`）随引擎许可使用，不在此逐项登记。

| 名称 | 来源 URL | 作者 | 版本 | 许可证 | 署名要求 | 修改情况 | 使用范围 | 可进公开仓库 |
|---|---|---|---|---|---|---|---|---|
| ambientCG Concrete012（悖论圣殿石面细节） | [ambientcg.com/view?id=Concrete012](https://ambientcg.com/view?id=Concrete012)（2026-12-17 下载 `https://ambientcg.com/get?file=Concrete012_2K-PNG.zip`，SHA-256 `5bea76a2ed36d04e488e21e9c8b917b83d3a6c2c309c84b4f57184d5d42a1d13`） | ambientCG（Lennart Demes） | 2K-PNG | CC0 1.0 Universal | 无强制署名；保留 `Assets/ThirdParty/ambientCG_Concrete012/License.txt` | 缩到 1024²，Color 明度和 Roughness 各除以 48 px 周期高斯模糊（只留颗粒、孔洞，大块色斑去掉），与 NormalGL 的 XY 打包成线性 RGBA `T_SanctuaryStoneDetail.png`（SHA-256 `891363ab9eb2f48de6eb618f40ce90cc8b50e6134867a5f5ff1281578dfb4f98`） | 第 7 章悖论圣殿 v2：SHD_OperaMasonry 水庭石作三平面细节层（仅 SanctuaryLook 开启时） | 是 |
| Noto Serif SC（Null Space Serif SC 门牌子集） | [Google Fonts](https://github.com/google/fonts/tree/main/ofl/notoserifsc)（2026-12-08 下载 `NotoSerifSC[wght].ttf`） | Adobe / Noto 项目 | 上游可变字体 SHA-256 `050080d9255a86808f2945bffac582b31ef32bc36411ce29563b4961670c66f9`；子集 SHA-256 `7d68fdac6e257a759f921a57045be890a409daba749322e83efddef5b85bdfda` | SIL OFL 1.1 | 随字体保留 OFL 全文（`Assets/ThirdParty/NotoSerifSC/OFL.txt`）；不要求游戏画面署名 | 实例化为 600 SemiBold，按 `Data/Styles/SnowInnPlaces.json` 的地名 + ASCII + 「闭 → ·」子集化（`Tools/subset_place_font.py`），改名 Null Space Serif SC；Unity 里导入为静态字图（自定义字集） | 第 6 章门牌地名（评审 2026-12-08：墙上写地名、编号进扫描器） | 是，保留 OFL |
| Noto Sans SC（Null Space Sans SC 子集） | [Google Fonts](https://github.com/google/fonts/tree/a85815a42757630ce188fdad368c2dfc444d4773/ofl/notosanssc) | Adobe / Noto 项目 | a85815a42757630ce188fdad368c2dfc444d4773 | SIL OFL 1.1（不是 CC0） | 随字体保留版权与 OFL 全文；不要求在游戏画面署名 | 固定为 400 Regular、按字集子集化、改名 Null Space Sans SC | S7C：全部 UI Toolkit 文本（HUD、扫描器、菜单、结尾）的中英双语字体；Theme.uss 经 `-unity-font-definition` 全量接入 | 是，保留 OFL |
| Kenney Interface Sounds | [作者发布页](https://opengameart.org/content/interface-sounds) / [官网](https://kenney.nl/assets/interface-sounds) | Kenney | 1.0（2020-02-11） | CC0 | 无强制署名；保留作者许可文件 | 只选用 3 个原始 OGG，未修改音频 | S8C：选择 select_001、确认 confirmation_001、拒绝 error_001；不替代机制核心声音 | 是 |
| Kenney Impact Sounds（选用 49 个） | S8C 的 18 个：[kenney.nl](https://kenney.nl/assets/impact-sounds) 官方 zip；Ch5 的 11 个：网络公开，实际下载自 GitHub 镜像 [Boyquotes/kenney-impact-sounds-for-godot](https://github.com/Boyquotes/kenney-impact-sounds-for-godot)（`https://raw.githubusercontent.com/Boyquotes/kenney-impact-sounds-for-godot/main/addons/kenney%20impact%20sounds/impact_bell_heavy_000.ogg` 等） | Kenney | 1.0（2019-12-19） | CC0（包内 License.txt 原文） | 无强制署名 | S8C 的 18 个：原始 OGG 未修改，原 zip SHA-256 `029d734af1582474edf3a694d1b0cebc97c1c152f2f39fa34d4c2bafc5de77f8`；Ch5 的 11 个（2026-11-30，Antigravity 下载）：音频未修改，只把镜像文件名 `impact_bell_heavy_000` 改成驼峰 `impactBell_heavy_000`，逐文件 SHA-256 见下方「Kenney 镜像文件 SHA-256」 | S8C：footstep_concrete_000–004、impactSoft_heavy_000–002、impactPlate_heavy/light/medium、impactMetal_heavy_000–001；Ch5：impactBell_heavy_000–001、impactMining_000–002、impactGlass_light_000–002、impactMetal_light_000–002；材质脚步（2026-12-02，音频线下载自同一 GitHub 镜像，音频未修改；镜像里的 footstep_concrete_000 与官方 zip 里的同名文件 SHA-256 一致，用作镜像完整性旁证）：footstep_carpet_000–004、footstep_grass_000–004、footstep_snow_000–004、footstep_wood_000–004 | 是 |
| Kenney RPG Audio（选用 5 个） | 网络公开，实际下载自 GitHub 镜像 [Boyquotes/kenney-rpg-audio-for-godot](https://github.com/Boyquotes/kenney-rpg-audio-for-godot)（`https://raw.githubusercontent.com/Boyquotes/kenney-rpg-audio-for-godot/main/addons/kenney%20rpg%20audio/creak_1.ogg` 等；License.txt = 镜像仓库的 `LICENSE`） | Kenney | 未标版本 | CC0 1.0 Universal | 无强制署名 | 音频未修改，文件名同镜像；逐文件 SHA-256 见下方「Kenney 镜像文件 SHA-256」（2026-11-30，Antigravity 下载） | Ch5：creak_1–3、metal_click、metal_latch（镜机 / 铜锁 / 石门辅助） | 是 |
| VSCO-2 Community Edition（选用 20 个） | 网络公开，实际下载自作者仓库 [sgossner/VSCO-2-CE](https://github.com/sgossner/VSCO-2-CE) 的 master 分支（`https://raw.githubusercontent.com/sgossner/VSCO-2-CE/master/…`，逐文件上游路径与成品 SHA-256 见下方「VSCO-2-CE 取样对照」） | Versilian Studios（Sam Gossner 等） | Community Edition（未标版本号） | CC0 1.0 Universal（仓库 `LICENSE` 原文，存为 License.txt） | 无强制署名 | 去掉起音前的静音、截到 5–7.5 s 并加 10 ms 淡入 / 0.45 s 淡出，峰值归一化到 −4 至 −6 dBFS；输出 **双声道** 44.1 kHz 16-bit PCM WAV（Unity 导入为 Vorbis） | Ch5 室内乐配乐（钢琴 / 竖琴 / 大提琴 / 管风琴 / 管钟 / 弓擦钹）：vsco_piano_A3、vsco_piano_A4、vsco_harp_D4、vsco_harp_A4、vsco_cello_D2、vsco_cello_A2、vsco_organ_C3、vsco_organ_Fs3、vsco_bell_G4、vsco_bowed_cymb；第 1–3 章室内乐（2026-12-02，音频线下载，处理方式同上，另加 60 Hz 高通去哼声；**文件名按实测发声音高命名**，VSCO 这几件乐器的上游标签比实际发声低一个八度）：vsco_glock_G5、vsco_glock_C6、vsco_marimba_F4、vsco_marimba_C5、vsco_flute_A4、vsco_flute_E5、vsco_clarinet_D4、vsco_clarinet_As4、vsco_pizz_D4、vsco_pizz_C5 | 是 |
| Steam release sounds（OpenGameArt，选用 1 个成品） | [opengameart.org/content/steam-release-sounds](https://opengameart.org/content/steam-release-sounds)（`https://opengameart.org/sites/default/files/steam_hisses.zip`，SHA-256 `7dc5ae6f43ef0e9a47b8333e1e1508463cb64877ab06baa0259c643a9ab4677f`） | bart | 未标版本 | CC0（页面许可栏；作者注明署名可选） | 无强制署名 | Marker #1 + #2 拼接、转单声道、0.3 s 交叉淡化成 3 s 无缝循环、峰值 −4 dBFS（2026-12-02 音频线） | 第 6 章蒸汽出口嘶声循环：steam_hiss_loop（`SoundId.SteamHiss`） | 是 |
| Ice breaking/shattering（OpenGameArt，选用 3 个成品） | [opengameart.org/content/ice-breakingshattering](https://opengameart.org/content/ice-breakingshattering)（`IceShatters_0.zip`，SHA-256 `b84ea396fac1af183dd2cb205a01edaa94b493ffb36965eafe59912e41cf9eb7`） | IgnasD | 未标版本 | CC0（页面许可栏） | 无强制署名 | LedasLuzta33 / LedasLuzta4 → ice_crash_0/1，LedasLuzta2 高通 → ice_crackle_0；单声道、淡出、峰值归一化 | 第 6 章冰块融塌 / 重新结霜：ice_crash、ice_crackle_0 | 是 |
| 6 short water splashes（OpenGameArt，选用 5 个成品） | [opengameart.org/content/6-short-water-splashes](https://opengameart.org/content/6-short-water-splashes)（`ezwa-water_splash.7z`，SHA-256 `6187fa510cb7b5e8c3ac7c79f294ddc0e44d07472758bf6ecf2628a372ae9a26`） | ezwa（qubodup 剪辑，原始录音来自 pdsounds.org） | 未标版本 | CC0（页面许可栏；包内 info.txt：“No license aka public domain/cc0/wtfpl”） | 无强制署名 | splash 02/05/01/04 截成脚步长度 → footstep_water_0–3；splash 05 升调 1.25× → ice_drip_0；单声道、峰值归一化 | 涉水脚步 footstep_water；冰块滴水 ice_drip_0 | 是 |
| 100 CC0 metal and wood SFX（OpenGameArt，选用 6 个成品） | [opengameart.org/content/100-cc0-metal-and-wood-sfx](https://opengameart.org/content/100-cc0-metal-and-wood-sfx)（`100-CC0-wood-metal-SFX.zip`，SHA-256 `be6eba63b03409ac0c77787a956b1503a7c186403d04aef9725c52644a4b7878`） | rubberduck | 未标版本 | CC0（页面许可栏） | 无强制署名 | footstep_metal_0–3 = Kenney footstep_concrete_000–003（CC0）叠加 metal_hit_01–04（700 Hz 高通、−13 dB）；ice_creak_0/1 = wood_squeak_01/02 降调 0.78×；单声道、峰值归一化 | 金属地面脚步 footstep_metal；冰块受压吱嘎 ice_creak | 是 |
| 40 CC0 water / splash / slime SFX（OpenGameArt，选用 1 个成品） | [opengameart.org/content/40-cc0-water-splash-slime-sfx](https://opengameart.org/content/40-cc0-water-splash-slime-sfx)（`water-splash-slime-sfx.zip`，SHA-256 `7cd39abb49d4362a37ba18dc0e454c7dc1d08029d4e5b683149046bc237b2eba`） | rubberduck | 未标版本 | CC0（页面许可栏） | 无强制署名 | loop_water_02.ogg 转 44.1 kHz 单声道 WAV，90 Hz 高通 + 3.2 kHz 低通，0.5 s 交叉淡化成 6.5 s 无缝循环，峰值 −6 dBFS | 第 6 章温泉 / 庭池水声循环 onsen_water_loop（`SoundId.OnsenWater`） | 是 |
| Kenney Sci-fi Sounds（选用 16 个） | [kenney.nl](https://kenney.nl/assets/sci-fi-sounds) | Kenney | 1.0（2020-10-11） | CC0 | 无强制署名 | 未修改，仅挑选；zip SHA-256 `119340f351a5098ad814f78719438c0da355a9ce8a4c8a3af6a8d48aa3d49e04` | S8C：forceField_000–004、doorClose/doorOpen_000–002、engineCircular_000–002、spaceEngineLow_000–001 | 是 |
| 缪斯《Terpsichore Lyran》三维扫描（卡诺瓦原作，1816） | [Sketchfab 原始发布](https://sketchfab.com/3d-models/1968212-terpsichore-lyran-6827af1276ab407ebbfa1e7d0a4b9a19)（克利夫兰艺术博物馆开放馆藏 1968.212）；实际下载自 [GLB 镜像](https://images.artheonmuseum.org/ugc/sketchfab/6827af1276ab407ebbfa1e7d0a4b9a19.glb) | 安东尼奥·卡诺瓦（原作）；克利夫兰艺术博物馆（扫描发布） | GLB SHA-256 `50600124a76a9f05c987a838569b250e27c9de6de8e5e6eee170716e147856ac` | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | 无强制署名 | Blender 减面到 7,892 / 2,332 三角，补刻眼睑和唇线，按壁龛收窄底座，重做石材，加七根黄铜琴弦（dot，C7-03b）；原件 `Tools/Blender/third_party/terpsichore_lyran/` | 第 7 章前厅壁龛 `SM_C7_NicheStatue`（4 处） | 是 |
| Kenney UI Audio（选用 4 个） | [kenney.nl](https://kenney.nl/assets/ui-audio) | Kenney | 未标版本 | CC0 | 无强制署名 | 未修改，仅挑选；zip SHA-256 `946fc23a63d535d693eb31b2eabb80c8c28d6351e2186b344ceb71b2cb1d5eb6` | S8C：click3、rollover1、rollover2、switch1（设置滑条 tick 等） | 是 |
| Noto Sans SC（上游完整可变字体，仅本机） | [Google Fonts 同一固定提交](https://github.com/google/fonts/tree/a85815a42757630ce188fdad368c2dfc444d4773/ofl/notosanssc) | Adobe / Noto 项目 | 2.004-H2，SHA-256 `a3041811a78c361b1de50f953c805e0244951c21c5bd412f7232ef0d899af0da` | SIL OFL 1.1 | 同上 | 字体文件不进仓库、不进构建（`LocalFonts/NotoSansSC/`，.gitignore）；只在 Blender 编译时把字形轮廓转成网格 | 第 4 章 School_v1：黑板标语、黑板报、门牌等场景文字（用户 2026-11-15 同意下载） | 字体文件不入库；生成的网格可以 |
| Noto Serif SC（上游完整可变字体，仅本机） | [Google Fonts](https://github.com/google/fonts/tree/main/ofl/notoserifsc)（与第 6 章门牌子集同一份 `NotoSerifSC[wght].ttf`） | Adobe / Noto 项目 | SHA-256 `050080d9255a86808f2945bffac582b31ef32bc36411ce29563b4961670c66f9` | SIL OFL 1.1 | 不要求游戏画面署名 | 字体文件不进仓库、不进构建：本机 fontTools 4.69 + skia-pathops 实例化为 wght 800、去除轮廓重叠、只留「云外孤塔」四字，存 `LocalFonts/NotoSerifSC/instances/NotoSerifSC-Plaque.ttf`（.gitignore）；`Tools/Blender/ch8/garden/P8/study.py` 把字形挤出 7 mm 转成网格 | 第 8 章借景塔门匾额（P8 第 3 轮，`GardenP8/TowerFront.fbx`） | 字体文件不入库；生成的网格可以 |
| 东南大学校训「止於至善」标准字（横排矢量） | [seuthesis-word.github.io/seu-vis.html](https://seuthesis-word.github.io/seu-vis.html)（第三方从东南大学官网《视觉识别系统·基础部分》A6 校训导出） | 字形：集王羲之书；标识：东南大学 | SVG SHA-256 见 `LocalFonts/SEU_Motto/`（2026-11-15 下载） | **无明示许可**。字形为王羲之书法（公有领域）；选字与排布是东南大学对外使用的校训标识，来源页注明「请尊重原作者版权，在合适的场合使用」 | 无法确认 | 只取四个字的轮廓转成网格；不带校徽、校名 | 第 4 章 School_v1：教室黑板上方的校训；第 4 章标题为「止于至善」 | 源文件不入库。**用户 2026-11-15 知悉可辨识 / 校方异议风险后决定原样使用** |
| Poly Haven 扫描贴图 7 套（第 8 章借景材质 P8） | [polyhaven.com](https://polyhaven.com/textures)：[stone_pavers](https://polyhaven.com/a/stone_pavers)、[granite_tile_04](https://polyhaven.com/a/granite_tile_04)、[japanese_stone_wall](https://polyhaven.com/a/japanese_stone_wall)、[worn_mossy_plasterwall](https://polyhaven.com/a/worn_mossy_plasterwall)、[white_stucco_02](https://polyhaven.com/a/white_stucco_02)、[marble_rock_02](https://polyhaven.com/a/marble_rock_02)、[rock_surface](https://polyhaven.com/a/rock_surface)（2026-12-17 下载 2K JPG：diff / nor_gl / rough / ao，rock_surface 为 diff / nor_gl / rough / disp，`https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/<名>/<名>_<图>_2k.jpg`） | Amal Kumar（stone_pavers、granite_tile_04、worn_mossy_plasterwall、marble_rock_02、rock_surface）；Rico Cilliers、Charlotte Baglioni、Dario Barresi（japanese_stone_wall）；Dimitrios Savva（white_stucco_02） | 逐文件 SHA-256 见 `Tools/Blender/third_party/polyhaven_c8/SHA256SUMS`（28 个文件） | CC0 1.0（`CC0-1.0.txt` 原文同目录） | 无强制署名 | `Tools/Blender/ch8/garden/P8/build_textures.py`：masonry ← japanese_stone_wall、wall ← worn_mossy_plasterwall，颜色均值换成本章原色调、去掉大部分彩度、乘入 AO，粗糙度转光滑度并对齐原均值，法线原样；paver / stoneB 由程序生成青石板，每块石面取 rock_surface 的漫反射与粗糙度，石缝、倒角、积水与法线由脚本生成。崖石 `Art/GardenP8/cliff_rock.png`（rock_surface disp+漫反射亮度，直方图对齐原 stone_BC）与 `cliff_rock_N.png`（rock_surface 法线缩到 1024）供 `Cliff.shader`。输出 2048 PNG 覆盖 `Art/GardenM2/` 的 paver / masonry / wall 三套并新增 stoneB 一套。stone_pavers、granite_tile_04（第一版试用后弃用）、white_stucco_02、marble_rock_02 下载备选，现未使用 | 第 8 章借景：地面铺石、砌体、白灰墙、石作的基础材质 | 是 |


### VSCO-2-CE 取样对照（2026-11-30 Ch5 + 2026-12-02 Ch1–3；均已核对 git 内文件与 SHA-256）

| 项目文件（`Assets/ThirdParty/Vsco2Ce/`） | 上游文件（`sgossner/VSCO-2-CE` 仓库内路径） | 入库成品 SHA-256 |
|---|---|---|
| vsco_piano_A3.wav | `Keys/Upright Piano/Player_dyn2_rr1_018.wav` | `fe02ad3d97f7c5c47bad06bd4d34a0e9aa21e69dfb6cd977fda7fe12e69daa8f` |
| vsco_piano_A4.wav | `Keys/Upright Piano/Player_dyn2_rr1_024.wav` | `a6a053dec31d46c8715ce98aa581e9f12d49743c386a9728965324aa6f8894a0` |
| vsco_harp_D4.wav | `Strings/Harp/KSHarp_D4_mf.wav` | `fe717f2f25bce7f89c94497fca5c0770af0a5c6f65faf058d7b696d4a7e5149b` |
| vsco_harp_A4.wav | `Strings/Harp/KSHarp_A4_mf.wav` | `be2a4ffd6d1c484e53e45668465e7c77ffc081fde49eccb8b5005211cde69f82` |
| vsco_cello_D2.wav | `Strings/Cello Section/susvib/susvib_D2_v1_1.wav` | `6821ffcde69a0782473fdcffbf5a318e14503da246fb32ed48809a4f3642011b` |
| vsco_cello_A2.wav | `Strings/Cello Section/susvib/susvib_A2_v1_1.wav` | `2d71129505d5d4eb883251f9f96cb768075379c86a8d66f7eecb1681d2a5e86c` |
| vsco_organ_C3.wav | `Keys/Organ/Quiet/NT5_Man3Quiet_134_rr1.wav` | `c180523c554d8ada71765194a77c21d0d80a641cfc0cddfc6e28ed9c285411a2` |
| vsco_organ_Fs3.wav | `Keys/Organ/Quiet/NT5_Man3Quiet_140_rr1.wav` | `c6afde3a914f55efccdb6b63d36de0ea3e21a723917927583066a3873995c2de` |
| vsco_bell_G4.wav | `Percussion/TB_hit_G4_v4_rr1.wav` | `b4cdd3d66dcbca0429ecd82cde1477afeb1b76e9c0a4e2db3dd15265e4336c4c` |
| vsco_bowed_cymb.wav | `Percussion/susCymb1-bow-4.wav` | `527f5b327112605d3e54349fcfd7c9ae81035f615d76459d71889d874af4fc5d` |
| vsco_glock_G5.wav | `Percussion/Glock/glock_medium_G4.wav` | `d7a74b45cc76d62a080c3e6b684bf1012177207775c4b2738ba11fe2a8383dc9` |
| vsco_glock_C6.wav | `Percussion/Glock/glock_medium_C5.wav` | `f41abd970f8d85c99ee4aa03e0becffd5d49c6c7245ca4d526b91bc926297f49` |
| vsco_marimba_F4.wav | `Percussion/Marimba/Marimba_hit_Outrigger_F3_loud_01.wav` | `ab42a399264f924458876a0e196cc66a257829c7427402f1176c7e9f90285672` |
| vsco_marimba_C5.wav | `Percussion/Marimba/Marimba_hit_Outrigger_C4_loud_01.wav` | `3d2fd245f0f572a8da432fc79ab330b70c0d6229a72080f1beee6302213d5b79` |
| vsco_flute_A4.wav | `Woodwinds/Flute/expvib/LDFlute_expvib_A3_v1_1.wav` | `ff7b67240f4000c4c6f98b539a53356e5533927b8f0e58f420549b58cde26414` |
| vsco_flute_E5.wav | `Woodwinds/Flute/expvib/LDFlute_expvib_E4_v1_1.wav` | `c33c843329fadd9d42d5c517cb86a9d104aaebc46448c8dfff631aa6416ff714` |
| vsco_clarinet_D4.wav | `Woodwinds/Clarinet/susLong/DCClar_susLong_D3_v2_rr1_sum.wav` | `f3933df8acaa0595a28af50e188633b21a5e1ecb4f4b207774faf51c06e88988` |
| vsco_clarinet_As4.wav | `Woodwinds/Clarinet/susLong/DCClar_susLong_A#3_v2_rr1_sum.wav` | `532776d72e04f96d9354641d49f5b05fe92e73ac4c00133e14da74fa77ce71db` |
| vsco_pizz_D4.wav | `Strings/Violin Section/Pizz/VlnEns_Pizz_D3_v2_rr1.wav` | `2b1116f5423492c24c28e63dfcef63350a0446529ca5e73cdb6fa67c14f483c2` |
| vsco_pizz_C5.wav | `Strings/Violin Section/Pizz/VlnEns_Pizz_C4_v2_rr1.wav` | `e02425c7d2bbede0284a84c761c5a7922f615391dc83dcb86413e5f0cc78dddb` |

### Kenney 镜像文件 SHA-256（Ch5 & 材质脚步 / RPG Audio，已核对 git 内文件）

| 目录 | 文件 | SHA-256 |
|---|---|---|
| `Assets/ThirdParty/KenneyRpgAudio/` | `creak_1.ogg` | `8a346186fd297254248cab8e8117060a52a5cf2a84f603153a762108550ea95e` |
| `Assets/ThirdParty/KenneyRpgAudio/` | `creak_2.ogg` | `8a990afdc03aebb91d528f5385e2f95582dbfa8e2c12c71098ab01be9142294a` |
| `Assets/ThirdParty/KenneyRpgAudio/` | `creak_3.ogg` | `f9638787f95004b9d2d06f8eff8e99d4e594c21b51947daf562856fbcec905d` |
| `Assets/ThirdParty/KenneyRpgAudio/` | `metal_click.ogg` | `9851a69d0c613e13bceef08060ecc4148f098ef487927cbebe270d642398a3b3` |
| `Assets/ThirdParty/KenneyRpgAudio/` | `metal_latch.ogg` | `ba9ba60b172b3ebc131a940f25793cd2e207aca7af73dc80d637277f060f1708` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactBell_heavy_000.ogg` | `94b8bb5f2d43ab65e4bcc32b28562416e9bc2c51d9fd4be1e333660ee52f977f` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactBell_heavy_001.ogg` | `9df61e3ae9a83dc65e5a1fd3ed19d480876f3b22b963a1b9ef6fa293592dcec4` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactMining_000.ogg` | `36b4ea107222d073c67ca64dde26944975609202d5090b2f2021213c1a7e35cd` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactMining_001.ogg` | `61235a18de3f3d92118235398222dbf51d448f1be70b1c8bc962b10b86f2d9c6` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactMining_002.ogg` | `059558ec751115ca6b1441e00f0adc837c1a3eeb0a066b109e0fd879fc5d0b0c` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactGlass_light_000.ogg` | `d750cf88097d0c3e69920e6e14496e1444e1a9da01aa4cca8f5ec8cb44c57b4f` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactGlass_light_001.ogg` | `05e513fbd42829060eb37855f8c3866722ec5c39a8937c9bfde518cc609effa2` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactGlass_light_002.ogg` | `710db7451bb7857b9140dfe6afe4621ea2188ad65eda3919c569d1bb285b933d` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactMetal_light_000.ogg` | `33b5e6e37c6e9d54e07bf5a89b12c76e879f40c1ea83cdd82714df1d6f9fec6d` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactMetal_light_001.ogg` | `fba69c467ddd85da7b1d82e259f936b876d9ba6a3d6f1b24bdd10468e46bfe08` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `impactMetal_light_002.ogg` | `25a96f90a9a1f88a531e824e126f0519504625e5635e65a72e4f31611428db29` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_carpet_000.ogg` | `b9524658b52a99a20590f8feefc103088637fd13ea8ec35811aee785e1f2f330` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_carpet_001.ogg` | `9af3c3f76705107339e72036e4053bdca3eaa50ad31c8c929f42ce8d40e5d781` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_carpet_002.ogg` | `9af3c3f76705107339e72036e4053bdca3eaa50ad31c8c929f42ce8d40e5d781` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_carpet_003.ogg` | `4ae7454338d57c7d102145919ae653c7d010eb542797c4f25a1c7470be3a7e4c` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_carpet_004.ogg` | `4ae7454338d57c7d102145919ae653c7d010eb542797c4f25a1c7470be3a7e4c` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_grass_000.ogg` | `9d49497777405d78d7cf7f2888e28277f3a23192300cfd1d79d54876b20f479f` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_grass_001.ogg` | `fb28781bd22b2eefdc14077f1adf5c94d7fe9c3a130194633b55f3e0d39d9f04` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_grass_002.ogg` | `73a520139f5be716a403bfe9c80e0e94d1e61d8e9de04a354b336392164b53dc` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_grass_003.ogg` | `0546e1d8ab2def714425701a18bd34c5ee2794b12e858e5b595aabcf38a34137` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_grass_004.ogg` | `086fd4ab3546a507ea5f5c759a9a10e535c95ade13705c238bc0eeffd7d4e8ba` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_snow_000.ogg` | `c05fa4a9dc9a7aabc04996466fb589537e49af76de9998d8f9e6270ec92dcef7` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_snow_001.ogg` | `980fb9a1c9227aed7995067b0357f373053337f2416316db8ea0438418542fb4` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_snow_002.ogg` | `db52bafdc66304f3b999f2c29227826c65993916e630ac2ffbca17d07b263178` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_snow_003.ogg` | `68272e3f1cabcabd02d328fd344454d7c04cb58b5a86972fcdd858f845e3d007` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_snow_004.ogg` | `7fe9ce5f5732aaa0a50ef02bb1ac162c27f6bd85214e86aaea6e13e7a41dbc00` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_wood_000.ogg` | `5f1c252942a220d658121bd9417448cd19649ded9fff2ff15f6e50899373ce8e` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_wood_001.ogg` | `e4f68e1c9fd55b4dc8ca89ed2bbab6f200171bc54bdc18aa96b80d8e7336f462` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_wood_002.ogg` | `9ff095b05cee5eec40b081defe3f0eef7232bb16d4865ce03b9f6dbab875cfdd` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_wood_003.ogg` | `2a68a083daa9eda08fed0ea5da5280dfbe0de226196c576be02f95259dd139d9` |
| `Assets/ThirdParty/KenneyImpactSounds/` | `footstep_wood_004.ogg` | `b33e0854e2b3f6b6492e25c25ef8f90447a332f7c6bb25dd02edced9581d3441` |

第 5 章这 26 个素材（Kenney Impact 11、Kenney RPG Audio 5、VSCO 10）由 Antigravity 在用户「允许补充少 CC0 素材，你可以自行补充」之后下载；具体清单由用户 2026-11-30 事后确认保留，不重新下载。

## S7C / S8C 接入范围（2026-11-06）

- **S7C 中英双语（SYS-05）已实现**：全部玩家可见文案走 `Core/UiText` 键值表（`Assets/_Project/Resources/UiStrings.json`，`{"entries":[{"key","en","zh"}]}`），设置菜单 LANGUAGE 项切换、即时生效、PlayerPrefs 持久化。按键名仍从 Input System 绑定取，房间/Socket 编号与数字不翻译。不用 Unity Localization 包（冻结契约：`Documentation/Architecture/S7_Art_I18n_Design.md`）。
- 字体包只包含 `Assets/ThirdParty/NotoSansSC/NullSpaceSansSC-Regular.ttf`。完整上游字体仅用于本地子集化，不放进 Assets 或构建。字集 = UiStrings.json 全部 zh 字符 + 可打印 ASCII + 按键/符号（度 × → − 等），按 `Tools/subset_ui_font.py` 从表内 zh 字段派生；`UI_Font_Corpus.txt` 由脚本重新生成，与字集一致。它不是完整中文字库。
- 子集化：安装 Python `fonttools`（建议临时虚拟环境），执行 `python Tools/subset_ui_font.py /本地路径/NotoSansSC-variable.ttf`。脚本会检查字形覆盖、静态字重和子集大小。保留 ASCII 是为了覆盖运行时房间编号、计数和设备按键名。
- 菜单按钮悬停或取得焦点播放选择音，激活按钮播放确认音；CONNECT 的选源、切换目标和拒绝操作使用同一组界面音效。旋转重量感、连接共振、穿门、通关和重置仍使用项目原有声音。
- `Assets/ThirdParty/` 保留两项资源的原始许可；`Assets/StreamingAssets/ThirdPartyNotices.txt` 随游戏分发版权和许可全文。

**移植说明（2026-11-06）**：以上素材与许可文档原先只存在于已废弃的 `~/Documents/...` 旧副本（基于 Sprint 4 代码）。现已原样搬到 `~/Dev/NullSpace`；旧副本里的代码改动**没有照搬**，按当前架构在 S7C（字体 / 双语）和 S8C（界面音效）里重新接入。下面的"验收记录"是旧副本上的记录，新工程的验收以 S7C / S8C 为准。

资源校验：上游 Noto Sans SC 版本为 `2.004-H2`，原始 TTF 的 SHA-256 为 `a3041811a78c361b1de50f953c805e0244951c21c5bd412f7232ef0d899af0da`；Kenney 原始 ZIP 为 `f2193d072726d6758a5f7871b2dcc54dcce0d5c35c6f0a62f92549b327c81232`。S7C 双语子集（fonttools 4.68.0，固定提交 a85815a 重新下载并校验 SHA-256 一致）当时包含 269 个 Unicode 码点、59,952 字节。**当前子集**（2026-12-13，为第 8 章“重借”提示补入“借”字，使用同一本地上游字体和 fonttools 4.61.1 重建）包含 720 个码点，大小 180,864 字节（子集 SHA-256 `a18293a7cd9ce2435fe1dd71d2f44c43378e283d2ef1b466078211e5cb7dd6ab`）；每次重建后更新这三项。三段 OGG 共 21,809 字节。

验收记录：2026-11-05，EditMode 92/92、PlayMode 45/45 通过。新增集成检查验证了 UI 的实际字体引用、中文验收字形、暂停时音效、菜单选择和确认音，以及连接共振仍使用原有声音。macOS 构建通过（0 errors，原有玻璃 Shader 警告 1 条），独立构建自动通关及重置 PASS（12.5 s）；包内许可文件与源文件一致。图形编辑器启动后退出，就绪检查未发现实例，因此中文界面截图验收未完成。

## 已评估但未采用

| 名称 | 结论 | 记录 |
|---|---|---|
| Kinematic Character Controller（Philippe St-Amand，Asset Store） | 不采用，自研 | `Documentation/Architecture/ADR-001-Character-Controller.md` |

## 规则

- Asset Store 资源适用 Standard Unity Asset Store EULA：**不得把源文件放进公开仓库**。如果要用，先和用户确认仓库可见性。
- 商业游戏中提取的模型、贴图、音频、反编译代码不得进入项目（GDD 8.4）。

## C6-01 雪宿陈设模型（2026-12-04）

| 名称 | 来源和原件哈希 | 作者或发布者 | 版本 | 许可证 | 署名要求 | 修改情况 | 范围 | 可进入公开仓库 |
|---|---|---|---|---|---|---|---|---|
| 和式浴凳与木桶 | [发布原页](https://3d.freegameui.net/en/models/room-bath-stool-bucket-kit)；SHA-256 `1e58e1b81a5b4aa27c722d3d1016362072277b673fbbe79c8fd5bcfd6b5a7c80` | Free Game 3D Assets（未列个人作者） | v001 | CC0 1.0 | 无强制署名 | 室内浴场冲洗组；从素材取低凳网格、去 PBR、平滑关停并按雪宿色板重做；桶按场景需要自建 | 雪宿 C6-01 | 是 |
| 藤编籃套件 | [发布原页](https://3d.freegameui.net/en/models/room-rattan-basket-kit)；SHA-256 `ebee1a44a1b4b61c39f38ec9dd7cba22de2ffbf0d2c9e424c5c919b10b993d00` | Free Game 3D Assets（未列个人作者） | v001 | CC0 1.0 | 无强制署名 | 浴场更衣角备选；原包未直接放进 Unity，以正式模型的 HANDOFF 为实际使用依据 | 雪宿 C6-01 | 是 |
| 和箪笥套件 | [发布原页](https://3d.freegameui.net/en/models/room-chest-of-drawers-kit)；SHA-256 `bfd4fd96aabb436ef2124c63effd6b98ab47b43230faf0e107d7a6ed1b72c240` | Free Game 3D Assets（未列个人作者） | v001 | CC0 1.0 | 无强制署名 | 客房廊矮柜；取 TNS 变体的倒角顶板，清理重复与反向几何并重上第 6 章色板；不留 PBR，柜体、抽屉与铁件重新建模 | 雪宿 C6-01 | 是 |

## C6-02 雪宿候选转正式（2026-12-04）

未下载新素材。下列原件与 CC0 原文此前已随候选库归档；这次新增正式使用范围。独立模型按编译器色板重配，原贴图不带进房间。

| 原件 | 来源与 SHA-256 | 授权与发布者 | 正式使用与修改 |
|---|---|---|---|
| 双杯 | [发布页](https://3d.freegameui.net/en/models/room-cup-kit)；[原件档案](../../Tools/Blender/third_party/snowinn-ref-cup/SOURCE.md)；`26b924cbf24af7aeb4b2e3ad11aef8edc33d54d1130af4fe89cb1384e1b2a40b` | CC0 1.0；Yu-Rin-Chi Game Studio（Free Game 3D Assets） | 大堂茶托上双杯；改为编译器色板 |
| 急须茶壶 | [发布页](https://3d.freegameui.net/en/models/room-teapot-kit)；[原件档案](../../Tools/Blender/third_party/snowinn-ref-teapot/SOURCE.md)；`097f854f3909a3931a3e6f16a79f5b40101def40972c1a2c74f7b613a6337d72` | CC0 1.0；Yu-Rin-Chi Game Studio（Free Game 3D Assets） | 大堂茶托上的壶；改为编译器色板 |
| 日式地床 | [发布页](https://3d.freegameui.net/en/models/room-futon-kit)；[原件档案](../../Tools/Blender/third_party/snowinn-ref-futon/SOURCE.md)；`c04087ca3104cc50d86f54896d100a1a1b7772be0906c0445f2571466839a997` | CC0 1.0；Yu-Rin-Chi Game Studio（Free Game 3D Assets） | 二层回廊备用收叠织物；改几何并重配色 |
| 棋罐 | [发布页](https://3d.freegameui.net/en/models/go-set-kit)；[原件档案](../../Tools/Blender/third_party/snowinn-ref-go-set-kit/SOURCE.md)；`4f1888d3e51f29c7ac6c7adfec935b8fe665ea71ec217e55d2795e8966192d54` | CC0 1.0；Yu-Rin-Chi Game Studio（Free Game 3D Assets） | 二层回廊；取棋罐轮廓，棋盘与格线原创，重配雪宿色板 |
| 传统木桶 | [发布页](https://3d.freegameui.net/en/models/period-bucket-barrel-kit)；[原件档案](../../Tools/Blender/third_party/snowinn-ref-period-bucket-barrel-kit/SOURCE.md)；`6b312e6f9c7ed9cbff4045407e3e9463598dee02251d9e48a8f82dbea4013ab7` | CC0 1.0；Yu-Rin-Chi Game Studio（Free Game 3D Assets） | 检修通道；仅保留压石及桶尺度参考，闭盖桶重建并改色 |
| 陶火钵 | [发布页](https://3d.freegameui.net/en/models/room-hibachi-kit)；[原件档案](../../Tools/Blender/third_party/snowinn-ref-room-hibachi-kit/SOURCE.md)；`83e57b700667f3530bcf5769f89e5f125334a16210944ecdcdd86c3acd4fe2e4` | CC0 1.0；Yu-Rin-Chi Game Studio（Free Game 3D Assets） | 二层回廊；陶钵改灰靛，铁架原创，无火、煤与原材质 |
| 砚台 | [发布页](https://3dassets.dev/assets/imperial-china-palace-and-garden-inkstone-and-water-dr-df828331)；[原件档案](../../Tools/Blender/third_party/snowinn-ref-inkstone/SOURCE.md)；`23dabb2cb52bfc8e14ee0920c9fb5b7e62ac733e158d3e5856507e28408b90b9` | CC0 1.0；3D Assets（页面注明 AI 辅助） | 大堂帐场；原方石，盖、笔与笔托原创，新色板 |
| 冬萝卜 | [发布页](https://3d.freegameui.net/en/models/food-vegetable-kit)；[原件档案](../../Tools/Blender/third_party/snowinn-ref-food-vegetable-kit/SOURCE.md)；`fa27410f0b6669b6ba0fdccb37df2dff8d80b85f91422ca1495807d5dac38771` | CC0 1.0；Yu-Rin-Chi Game Studio（Free Game 3D Assets） | 检修通道；仅取萝卜根叶，回缩重色，板原创 |


## C7 歌剧院参考视频取材（2026-12-06 登记）

参考视频 `Tools/Blender/ch7/References/OperaHouse_Rednote_Reference.mp4`（小红书；SHA-256 `2cf1e7dbaf14be86249a3113895834fe011116e749773843fb1777b8200cb7a4`），作者 **Sandra**。**2026-12-05 书面授权**：允许商用、允许修改。授权原件在用户的另一个邮箱里，不入仓库。抽帧时间和每帧的 SHA-256 记在 `Tools/Blender/ch7/OperaReference/Reference_Evidence.json`。

下面 7 张贴图从视频画面截取，部分有补绘（见表），其余贴图由脚本程序生成，不算第三方素材。全部由 `build_reference_opera.py` 以 attachments 方式打包进 Blender，用在第 7 章 `Level_C7_OperaReference`。

| 贴图 | 内容 | SHA-256（`Assets/_Project/Art/Chapter7/OperaReference/Textures/`） | 修改 |
|---|---|---|---|
| T_Opera_Backdrop | 舞台月景布景 | `34bbeae25f4329d0117ac144b085c359313862b3c3faf8911e276bd963b2a604` | 截取 |
| T_Opera_Fresco | 前厅顶画 | `d1f97b767ea5c874cadba8ea4c3a3adf71a98af05ac9e4b5321e2164a614116b` | 截取 |
| T_Opera_DomeFresco | 观众厅穹顶彩绘 | `1b54a54a7fa5f25ee90448e7c205d872a1abda3ba50166950237fd51e56c5c82` | 按曲面校正；吊灯遮挡处和画面外的外圈按相邻纹样补绘 |
| T_Opera_DomeFresco13（`OperaKit/side13/`） | 走道近看的圆形画牌，中央是 13 间包厢的剧院俯视图 | `b940c72262b922814de05862252307dea54b1f1a6008f684a208cf3da959bf51` | T_Opera_DomeFresco 的改作：放大到 4096（2026-12-21 复评：画芯近看发糊，13 号徽章放大），中央圆心换成自制画面（`Tools/Blender/ch7/opera/side13/render_dome_boxes.py`、`paint_dome.py`）；外圈纹样不变 |
| T_Opera_Painting | 绿休息室挂画（大提琴松鼠） | `fd2e3f8e243ebb741096ff6a212a4dc902abc74ee556645a2fb33454fd40d6b0` | 截取 |
| T_Opera_GreenWall | 绿休息室墙纸 | `f135f0fae5490b4c8f97ace0fc9df71ca6df20c7e9935aa20af7f33048ab5f07` | 做成可平铺 |
| T_Opera_Damask | 包厢红色墙布（0:52.2） | `72d2e6a7e41a554f5928d97b8c97b76e0fb36656f798c35f367f2b54fc0fa1f6` | 做成可平铺 |
| T_Opera_ScenicGlass | 舞台灯柜玻璃亮斑（2:04.9） | `b02ece3d37efb8cf2796eb5ebdf5c93f70ffe0f9adb383181806ee62a79746c3` | 被栏杆遮住的下部用邻近色补齐 |

可进公开仓库：贴图可以（授权含商用）。2026-12-13 用户确认，参考视频原件只留在本机，仓库保留贴图和来源记录。

## 第七章自制音频

| 文件 | 声音来源 | SHA-256 |
|---|---|---|
| Assets/_Project/Resources/C7_NightStreet.wav | 项目自制。用噪声和振荡器合成夜街的环境声、车轮和马蹄声，长 14 秒。 | `f4f6cff0ec63bd3e7f913a31dbc90fb91931f019208aef6fd93f3e7f87adc2b1` |

## 第七章 M1b 木纹

| 素材和来源 | 作者 | 许可 | 下载原件 SHA-256 | 修改和使用范围 |
|---|---|---|---|---|
| [Wood Table 001 · Diffuse 2K](https://dl.polyhaven.org/file/ph-assets/Textures/png/2k/wood_table_001/wood_table_001_diff_2k.png) | Dimitrios Savva（摄影）、Rico Cilliers（处理） | [CC0 1.0](https://polyhaven.com/license) | `42a0ed3b3ec0c47b6b7dc7c4a996d3827cd5abdefd76bd4baab15fb938682f7d` | 转 8 位并调为胡桃木色，用于 13 号、02 号和西弧廊的固定木作 |
| [Wood Table 001 · Normal GL 2K](https://dl.polyhaven.org/file/ph-assets/Textures/png/2k/wood_table_001/wood_table_001_nor_gl_2k.png) | Dimitrios Savva（摄影）、Rico Cilliers（处理） | [CC0 1.0](https://polyhaven.com/license) | `989b53757e5555c5c06f12622efc2d1ac2fc8a2ffa40088f44bc130495281879` | 转 8 位，保留 OpenGL Y+，用于同一批木作 |
| [Wood Table 001 · Rough 2K](https://dl.polyhaven.org/file/ph-assets/Textures/png/2k/wood_table_001/wood_table_001_rough_2k.png) | Dimitrios Savva（摄影）、Rico Cilliers（处理） | [CC0 1.0](https://polyhaven.com/license) | `56e67514689acae42cbf3c0e7d168614f79713ba8c8e05d1f8bcc884d87bfaf0` | 压到家具漆面所需的粗糙度范围，转为 URP 遮罩 A 通道，用于同一批木作 |

## 《退潮之后》自制音频

八段声音由[合成脚本](../GDD/AfterTheTide/B09/P6/Art/sound.py)使用振荡器和固定种子的噪声生成，未使用外部采样。B11 复查时逐字节比对了重新合成的音频与 P6 原件。均为单声道、24 kHz、16 位 PCM。

| 文件 | 声音来源 | SHA-256 |
|---|---|---|
| Assets/ATTReview/P6/Sound/Breeze.wav | 项目自制。海风，长 12 秒。 | `c8ccb27570025ad6fc47d04819642b183a893416b530531889ce4849a4d606b6` |
| Assets/ATTReview/P6/Sound/Drop.wav | 项目自制。滴水，长 2.8 秒。 | `f10639428820ee85394fd0305cf1ec684f8889d7e7176717596bcf69b3c432f2` |
| Assets/ATTReview/P6/Sound/Horn.wav | 项目自制。总闸汽笛，长 6.5 秒。 | `c56eb56b254c43acf0ad0a4b367d4ef5594ea1beb671581f6df7207f4021772f` |
| Assets/ATTReview/P6/Sound/Latch.wav | 项目自制。系泊与锁桥，长 2.8 秒。 | `e2a2bf8d211bb697db6c5e0e7f9b9f0af2baaf8702524dcb85123c5451913900` |
| Assets/ATTReview/P6/Sound/Linen.wav | 项目自制。晾衣绳，长 12 秒。 | `d48c0b2c03a323da17ed8a64ac861cb7909f863f93430c63279cab9ee66e4226` |
| Assets/ATTReview/P6/Sound/Quay.wav | 项目自制。近岸回声，长 12 秒。 | `27cdb7ca37868b193fc7a5ebffff27dd340d617aa71367980be33c35a0d6e321` |
| Assets/ATTReview/P6/Sound/Spoon.wav | 项目自制。杯勺碰响，长 2.8 秒。 | `8e7c7f3fb7258936f0763b2979f1c39984853516adb27253a322004192fe87d6` |
| Assets/ATTReview/P6/Sound/Vault.wav | 项目自制。倒港水下闷响，长 12 秒。 | `314dd3c3499455dc1ee4b95fbaf3077b39e9958b3215d3ce75f4e0e519619dc5` |
