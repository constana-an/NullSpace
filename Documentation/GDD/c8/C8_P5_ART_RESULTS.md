# 《借景》P5 正式美术接入

2026 年 12 月 14 日，基线为本地 main 的 `00bf6ff4`，含 `2598e59a`、`511ad4be` 和 V26 的拆章调整。Unity 6000.3.28f1，关卡为第 8 章 8-01，ID 仍是 `Level_C8_BorrowedScenery`。沿用[战役的入口和结算规则](C8_P5_RESULTS.md)。在圣殿登顶，钟响后选择「进入《借景》」。正常启动战役包会读写正式进度。

[P5.20　雨庭通行与边缘闪烁](C8_P520_RESULTS.md)补齐门外铺石的支撑，打通 A 窗背后的通道，给水岸和高廊尽头加了木栏。玩家相机启用 FXAA，附慢转镜头对照和两个 Mac 包。

[P5.14 至 P5.19　檐下光影与湖岸](C8_P519_RESULTS.md)调整了崖壁、松根和水岸植被，给固定建筑烘焙了间接光，更新了廊桥与灯廊材质、镜湖倒影和远景细节。真人试玩留到最后。

[P5.13 松影与山石](C8_P513_RESULTS.md)细化了斜松和峡谷松林的枝梢，调整了远山轮廓、岩壁和铺石，附同机位对照、走查录像和 Mac 包。

[P5.12 塔坪回望](C8_P512_RESULTS.md)减少了八角窗重复绘制雨庭的次数，给月门旁的斜松补上石座和斜撑，附分项计时、同机位对照和 Mac 包。

[P5.11 园林晨光](C8_P511_RESULTS.md)统一了从雨庭到塔坪的光向、阴影和远近雾色，附 62 组同机位对照、全程录像和两个 Mac 包。

[P5.10 镜湖灯廊](C8_P510_RESULTS.md)重做了镜湖西岸六盏灯旁的铺石、漏窗和梁底，附 16 组同机位对照、往返录像和两个 Mac 包。

[P5.7 至 P5.9](C8_P59_RESULTS.md) 从竹院做到了塔坪，附 51 组画面对照、走查录像和 Mac 包。开场廊桥保留 [P5.6 中跨样板](C8_P56_BAY_RESULTS.md)。

[P5.5 环境精修与试玩](C8_P55_RESULTS.md)收录远山、双瀑、山水屏和夜楼的新旧画面、Mac 包与测试结果。[P5.4](C8_P54_RESULTS.md)记录了雨庭、镜湖、高廊和云海的改动。下文保留首次接入时的记录。

## 试玩和对照

- [Mac 战役包](../../../Builds/C8P5Art/NullSpace-C8-P5-Art-Mac.zip)
- [画面对照和连续录像](../../../Builds/C8P5Art/Review/index.html) · [打包下载](../../../Builds/C8P5Art/C8-P5-Review.zip) · [正式画面](../../../Builds/C8P5Art/Review/art.mp4) · [灰盒](../../../Builds/C8P5Art/Review/grey.mp4)
- [本机验收记录](../../../Logs/C8P5Art/)包含 Unity 日志、测试 XML、隔离存档、碰撞清单、帧时间和 Blender 报告。包和验收文件只保存在本机。

## 按落脚点接入

[战役生成器](../../../Assets/_Project/Scripts/Editor/C8P0aBuilder.cs)先生成 P5 的关卡和借景状态，再调用 `DressCampaign`。P4.1 仍走原来的独立生成路径。以下坐标用 Unity 米，Y 为高度。雨庭到月门向 +X，书斋到塔坪向 +Z。

| 区域 | P5 的站位、方向和支撑 | 沿用 M9 的部分和本次调整 |
| --- | --- | --- |
| 门楼、雨庭 | 从 (−11, 0, 0) 朝东进门。A 窗朝 −Z，隔院原桥在 z = −15 | 对齐 A01 门楼、雕花、A04 雨草和 A05 景石，拆出瓦顶、竹、梅和柳。补白墙、石脚、水沟和 B03 漏窗。用 B02 铜框装饰 A 至 G，保留原刻度和调框提示 |
| A、B | A 从 x = 0 跨到 13。B 从 x = 15 起，18 级台阶上升 3.6 米，到 x = 19.8 | 桥、梯仍有独立原件。按 13 米桥重排瓦顶、柱脚和梁，踏步按原碰撞做石面。旧桥梯不整组搬入 |
| 竹院、峡谷、朱门 | C 在 x = 26.55，D 在 39.5。先跨 28 至 38，再从 42 借叶到 58.5。中间石台宽 4 米 | 三孔石只包外景。石洞和叶片分别挂在各自的借用件上，保留 4、1、0.2 米三档取景和落脚边。向外移开侧柱和窗框，补拱脚、山雾、瀑布和朱门檐口 |
| E、镜湖 | 东岸落点 x = 81，湖面下能看到夜园的梯和灯 | 保留远处原桥和 13 米活动桥。沿用岸石、柳、夜楼灯窗。水面着色器叠加波纹，倒景沿用水下镜像，关闭倒景投影。没有增加反射相机 |
| F、G、月门 | F 从 87 到 91.8，升到 7.2 米。G 从 99 到 103.8，升到 10.8 米。上岸后在 x = 105 的固定台面还亭 | 月门复用铜环，歪灯跟随梯子转向。给亭顶和背面加瓦檐、铜边及木格，随亭一起撤走。高廊从上方折回书斋 |
| 高廊、书斋、H | 雨庭西侧坡道也能提前上楼。转轴在后室，书斋高 8 米，窗外从 z = 22.4 到 61.6 净空 39.2 米 | 拆出 H03 书桌，沿用 H02 和 H04 木作。盆景和放大折廊共用缺角拱脚、斜松、月门的相对位置。单桥不够长，横向整园也到不了塔坪 |
| 塔坪、回望 | 落在固定塔坪并站稳 0.2 秒才结算。能沿折廊原路走回 | I02 仅取塔坪石面和基座，排除 0、1、2 三段固定路及碰撞。沿用峰塔和远雾。八角窗内保留通向雨庭的实时画面 |

### 资产、光照和碰撞

[加载代码](../../../Assets/_Project/Scripts/Editor/C8ArtLibrary.cs)按 M9 清单在 M9 至 M6 中找对应的 FBX。校验轴向、中心偏差（最多 1.5 厘米）、材质、切线、UV 及植被顶点色。只取选中的网格和材质，不带入 M9 的控制器、碰撞、传送、热键或存档。湿石、白墙、深木、黛瓦、旧铜沿用园林材质。新做的倒角构件按实际长度铺 UV，朱砂标出操作位置。

移动和拆分后原光照图的采样位置已失效。本关使用实时主光、环境光和雾，未沿用旧烘焙，也未另烘静态光照图。远景、部分檐瓦和植被关闭投影。预览不带碰撞，不投影。取景时隐藏已借实体的渲染器，原支撑仍在，取消后恢复。借景实体上的装饰由同一个父物体控制显隐。取景相机略去远景层。

[另存的 Blender 源文件和脚本](../../../Tools/Blender/ch8/garden/P5/)从 M9 取出 7 组共 20 个网格。Blender 5.2.3 在沙箱外用新进程回读，核对尺寸、中心、三角面数、UV 和顶点色。项目 QA 检查 1 个 blend 和 7 个 FBX，全部通过。保留的警告见 [QA.json](../../../Logs/C8P5Art/QA.json)。7 组原点按种植点、檐口、桌面区域或塔坪顶面对齐，部分顶点在原点以下。草有 120 个重合顶点，瓦顶、书桌、梅树各有 840、7、2 对背靠背的面。通用检查对四组植被报纯色，回读脚本另查了顶点色变化。

在工程根目录、macOS 沙箱外复核拆件，输出到新的临时目录。

```sh
B=/Applications/Blender.app/Contents/MacOS/Blender
P=Tools/Blender/ch8/garden/P5
D=$(mktemp -d)
"$B" -b --factory-startup --python-exit-code 1 -P "$P/extract.py" -- "$PWD" "$D"
"$B" -b --factory-startup --python-exit-code 1 -P "$P/verify.py" -- "$D"
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/*.fbx --blend "$D/P5.blend" --max-tris 250000 --out "$D/QA.json"
```

## 实机和存档

在同一台 Apple M3 上用 1280 × 720 窗口运行战役关卡。两版连续录像都由 `PF_Player` 接受键盘输入，按每秒 60 帧推进，每 4 帧取一张图。两段录像各 2,520 帧、168 秒，无音轨。日志里 37 次移动结束时的脚底坐标逐项相同。对照页按同一帧号选取 22 组图。检查了整段录像的间隔采样和关键操作前后的连续画面，未逐帧审完所有转角。

修过的遮挡包括 C、D 窗侧柱挡石孔、D 窗两片叶子重叠、镜湖 E 窗被柳条挡住和柳枝穿进高廊。书桌灯移向侧上方，降低强度，取景底色改深，避免放大后看不清盆景和折廊。塔前八角窗显示雨庭入口、竹叶和当局借来的桥。镜湖用水下镜像表现夜景，不能映出任意物体。高处斜看仍可见夜园背板边缘，部分取景画面保留简化的轮廓和色块。

| 走法 | 验证点 | 步数 | 结算 |
| --- | --- | ---: | ---: |
| [正常路线](../../../Logs/C8P5Art/art-movie/run.log) | 从门楼连续走到塔前，8 次借景、2 次还景、1 次转向 | 11 | 1 |
| [提前去书斋](../../../Logs/C8P5Art/art-early/events.tsv) | 先借横向整园，原路下坡回到雨庭，再从 A 走到 G，经后室转轴接通整园 | 12 | 1 |
| [借错后恢复](../../../Logs/C8P5Art/art-wrong/events.tsv) | A 先借楼梯，走上去后退回，重新借桥到塔 | 12 | 1 |
| [换景和折返](../../../Logs/C8P5Art/art-replace/events.tsv) | 整园换单桥，再换回整园。到塔后走回书斋并核对脚下支撑 | 13 | 1 |

11 步是参考走法，未证明最短。每次运行各用一个临时目录。正式关卡沿用 `C8.1-d0b6f509c9b8edf03524faeb318772c1`。保存了[灰盒途中存档](../../../Logs/C8P5Art/grey-movie/mid/)与[接入后的途中存档](../../../Logs/C8P5Art/art-movie/mid/)，两者都在镜湖西岸，已确认 A 至 E，共 5 步。回归用例载入灰盒检查点，核对借来的桥、梯、石洞、叶片和湖桥的实体与预览。另测旧版歌剧院存档、登顶交接、保存退出后继续、塔坪结算、读档及重玩保留成绩。

## 帧耗时

[原始统计](../../../Logs/C8P5Art/performance.tsv)以毫秒为单位。灰盒和美术版各走一次相同的换景路线，关闭垂直同步和限帧，采样时不截图。每次取操作当帧和后续 29 帧，同类操作合并去重。将帧耗时从小到大排列，取第 ⌈0.95 × 样本数⌉ 个值为 P95。统计相邻两次 Update 间的实际时间。测量期间后台有 Unity 构建和测试，结果用于本机比较，不能推算其他设备帧率。

| 操作 | 每版帧数 | 灰盒 P95 | 灰盒最大 | 美术版 P95 | 美术版最大 |
| --- | ---: | ---: | ---: | ---: | ---: |
| A 首次借桥 | 30 | 2.12 | 2.36 | 4.02 | 5.51 |
| H 两次换景 | 60 | 3.47 | 4.88 | 2.68 | 3.30 |
| 还湖桥、还亭 | 60 | 2.40 | 3.59 | 4.70 | 8.58 |
| F 月门三次预览 | 90 | 4.62 | 11.45 | 4.83 | 13.00 |
| H 整园往返跨窗 | 60 | 5.98 | 6.84 | 9.19 | 10.31 |

这轮跨窗的 P95 增幅最大，从 5.98 毫秒升到 9.19 毫秒。美术版最高单帧为月门预览的 13.00 毫秒。每个动作只有 30 至 90 帧，不能据此判断换景变快。

## 怎样复测

在工程根目录执行。每次只让一个 Unity 进程使用同一份工程。此轮为避开共享目录中同时进行的其他改动，测试和打包分别用了基于 `00bf6ff4` 的本机副本。已逐项比对本次关卡脚本和资源。打包副本不含接入期间其他人提交的文档和第一章 par 调整。用 `BASE` 标明 auto 的比较起点。入口和续玩另用 Unity Test Framework 跑慢速用例。下面第二条命令可复测相同的测试类。

```sh
BASE=00bf6ff4 SHARDS=1 EXHAUSTIVE=C8 Tools/verify.sh auto
FILTER='^NullSpace\.Tests\.PlayMode\.(ParadoxSanctuaryPlayTests|OperaStreetPassageTests|ChaptersV2PlayTests|ChaptersPlayTests|ChapterDetailPlayTests|LevelFlowPlayTests)\.' SHARDS=1 EXHAUSTIVE='.*' Tools/verify.sh play-only
```

检查碰撞时，在灰盒和接入后分别生成关卡，执行下列脚本，把两次输出的 TSV 逐行比较。记录包括未启用的活动件、父子层级、各级变换、层、启用状态、触发器、物理材质、中心和尺寸。灰盒、正式关卡、走查包和战役包生成的 792 个 BoxCollider 一致，SHA-256 为 `4d74cc297e7d6159878aadf6581916382030eff392b20fe45b3a9c4e8d4c2cca`。玩家预制体、参数、输入映射、章节表和关卡 JSON 均与基线一致。原工程与打包副本生成的构建场景列表一致。

```sh
P=Tools/Blender/ch8/garden/P5
python3 "$P/fingerprint.py" Assets/_Project/Scenes/Level_C8_BorrowedScenery.unity /tmp/c8-collision.tsv
python3 "$P/metrics.py" Logs/C8P5Art/{grey,art}-replace
```

构建、采集和自动通关可按下列方法复测。为方便复测，`BuildCampaignCapture` 只打入正式庭院和主菜单。采集开关只编进这个测试包。灰盒录制时，仅在基线上应用 `C8TrialBuild.cs` 和 `C8TrialCapture.cs` 的采集改动，不接入美术。脚本中用新目录保存结果。

```sh
set -eu
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
O="$PWD/Builds/C8P5Art"
D=$(mktemp -d)
mkdir -p Logs "$O"
mkdir Logs/.verify.lock
trap 'rmdir Logs/.verify.lock' EXIT
"$U" -batchmode -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.C8TrialBuild.BuildCampaignCapture -logFile "$D/probe.log"
"$U" -batchmode -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.BuildScript.BuildMacOS -buildOutput "$O/NullSpace.app" -logFile "$D/build.log"
rmdir Logs/.verify.lock
trap - EXIT
for route in movie early wrong replace; do
  profile=1
  if [ "$route" = movie ]; then profile=0; fi
  mkdir "$D/$route"
  C8_RECORD_DIR="$D/$route" C8_GARDEN_ROUTE="$route" C8_P4_PROFILE="$profile" \
    caffeinate -dimsu "$O/Probe.app/Contents/MacOS/NULL SPACE" \
    -autoplay -level Level_C8_BorrowedScenery -operaChapterRoute -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -novsync -logFile "$D/$route/run.log"
done
caffeinate -dimsu "$O/NullSpace.app/Contents/MacOS/NULL SPACE" \
  -autoplay -level Level_C8_BorrowedScenery -operaChapterRoute -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -novsync -logFile "$D/autoplay.log"
```

`AutoplaySession` 看到这组参数后，在 `Application.temporaryCachePath/opera-autoplay/<本次唯一目录>/` 下写独立的进度和检查点。只加 `-level` 会进入调试预览，不能检验战役存档。

## 验收结果和范围

- [EditMode](../../../Logs/C8P5Art/edit.xml) 共 4,712 项，通过 4,712 项，跳过 0 项。[自动回归](../../../Logs/C8P5Art/auto.log)的 [PlayMode](../../../Logs/C8P5Art/auto.xml) 共 199 项，通过 194 项，跳过 5 项，其中 C8 的 62 项全部通过。[单独复测 P5](../../../Logs/C8P5Art/p5.xml) 的 5 项也都通过。
- [入口和续玩](../../../Logs/C8P5Art/entry.xml) 24 项全部通过。圣殿 5 项、夜街交接 1 项、章节 14 项、关卡流程 4 项。该组在最后一次只改石洞拱脚之前启动，P5 和自动回归用的是修正后的版本。
- [首次回归](../../../Logs/C8P5Art/auto-first.xml)中，新增测试没有先加载正式关，误读了上一项留下的庭院。增加场景加载后，[单独检查](../../../Logs/C8P5Art/focus.xml)发现两份太湖石预览下共 64 块拱石仍会投影。现在只在 C、D 的实体石洞上加拱石。检查全部 20 个预览，均无碰撞和投影。

自动回归跳过的 5 项中，章节菜单、分区续玩和夜街交接这 3 项已在入口专项中通过。未另跑环境音乐和歌剧院消防门绕行两项慢测。审计提示两处测试引用的 `Level_ParadoxSanctuary` 没有同名 JSON，相关圣殿和夜街用例均通过。

[Mac 正式包构建日志](../../../Logs/C8P5Art/release.log)记录了 53 个战役场景，0 错误、0 警告。包内版本指定为 `2026.12.14.0802-00bf6ff4-c8p5art`，标明基线和本轮美术。包含 arm64 和 x86_64，通过本机签名和压缩包完整性检查。[本轮自动走查](../../../Logs/C8P5Art/autoplay.log)通过。[成品包的隔离存档](../../../Logs/C8P5Art/release-save/)记录到塔，计分时间 161.37 秒、11 步、通关 1 次，`ch8` 已完成。临时档只玩了这一章，全战役仍未完成。压缩包 SHA-256 为 `78fd802bd3be30d87bb9a22aed7a538eb4a6512a2b132fcc13d573afde01370b`。

雨庭至塔坪各区均已接入。未做新一轮静态烘焙、苹果公证、Intel 真机或手柄实测。成品包自动走了《借景》这一关，未从第一章连续通完整个战役。此前两位新玩家共用一份进度，均未到还亭处。下一轮请给每人单独新建存档，不提示解法，观察他们能否自己发现要站稳还亭、在书斋认出原路，以及到塔后能否从八角窗认出雨庭。
