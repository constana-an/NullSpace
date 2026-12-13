# 《借景》V5 · M9 檐下听雨

2026-12-13　｜　Blender 5.2.3 LTS　｜　Unity 6000.3.28f1　｜　独立工作树 `art/c8-v5-m0`

[离线评审](review/index.html)　·　[制作场景](Garden_V5_M9.blend)　·　[48 组资产](M9.csv)　·　[帧耗时](review/performance.csv)　·　[碰撞差异](review/collision.json)

## 试玩

打开工作树中的 `Builds/C8M9/Garden M9.app`。从园外出发，向前穿过门楼。看向太湖石里的叶子按 E 可以进山谷。走到镜湖边，低头看水里的灯阁，按 E 可以进入夜园。回到入口附近按 E 返回。按 6 到书斋，径直走过八角窗，回头沿原路走回去。

WASD 移动，鼠标转头，E 操作机关，H 隐藏提示，R 回到当前机位，Q 退出。K 在地面上记录一个检查点，L 恢复。重启后按 L 可读取上次手动保存的位置。试玩使用独立文件 `C8-M9-garden.json`，没有接入主线存档、章节菜单和前章结尾。

数字键 1 至 9 依次跳到雨庭、滑窗、断桥观察点、拱下、月门、书斋、山谷、夜园和园外。F1 至 F10 沿用 M5 的书斋和塔前机位。Mac 功能键可能需要配合 fn。跳机位会改变部分状态，要检查解法时请从园外实际走一遍。

## 看这三处

- **门楼和瓦檐**　按 9 回到[园外门楼](review/arrival.png)，再按 1 进雨庭。抬头看[花纹瓦当和滴水](review/roundels.png)。两座门楼、沿路院墙和部分廊脊共补了 1,704 段弧瓦和脊瓦、84 个花纹瓦当。门楼的瓦片沿原屋面的起翘曲线逐排铺设。外围远段和屋面背坡仍有简化。
- **白墙**　看[入口影壁](review/lime.png)和[漏窗](review/fret.png)下方的深浅变化。8 个墙体网格使用 Limewash 材质，保留原来的灰泥贴图、法线和光照图。檐下雨痕沿竖向展开，墙脚叠加了受潮斑和青苔。雨痕依据墙面高度和程序噪声分布，未模拟实际雨水流向。
- **太湖石和竹院**　[雨庭花丛](review/rainbed.png)下有碎石、苔地和土层。园内外共补了 16 处种植区、126 枝蕨叶、494 片弧形长叶和 63 朵鸢尾花。站在[太湖石](review/court.png)前仍能辨认进入山谷的叶片。

[评审页](review/index.html)支持直接拖动两版画面的分界线，菜单内有 16 个同机位对比。轴测图只展示主园。四段录像分别记录镜湖、石中山谷、月门和跨窗往返。

## 模型与检查

M9 新增 3 个 FBX、8 个网格和 194,468 个三角面。全章共 31 个分区、279 个网格和 1,636,750 个三角面，包含互斥分区。Kiln 和 Fronds 随主园显示，Foregate 只在园外显示。新模型共用 M8 的顶点色材质。按[分区表](review/zones.csv)的导出材质标识统计，Far、Garden、Night、Outer、Peak、Stone、Study、Summit 共 8 个分区超过参考线。

[Blender 检查](review/QA.json)覆盖源文件和本轮 3 个 FBX，保留 [14 条警告](review/warnings.csv)，包括内部贴面、重复顶点、分区标高和纯色材质提示。另行回读了 [8 个网格的顶点色](review/colors.json)。[153 个静态网格](review/bakedMatch.json)的变换、顶点、面角索引和 UV1 与 M8 相同，沿用 9 张光照图。未重新烘焙，新增瓦件和植物没有写入原有间接光，也没有单独添加碰撞。

[190 项实机检查](review/test.tsv)和[15 项重启读档检查](review/restart.tsv)通过。外景检查要求只有 Outer 和 Foregate 显示，进园后两者都隐藏。与 M8 相比，[997 个碰撞盒、21 条路线、308 个高度采样点](review/collision.json)均未改变，最大高度偏差为 25.83 毫米。窗前 9 个采样位置的[塔尖视线](review/match.json)均无遮挡。

[帧耗时表](review/performance.csv)来自 Apple M3、Metal、Unity 开发包。分辨率为 1600 × 900，每组预热 24 帧、采样 120 帧，每帧回读 1 像素。全开时，镜湖、桥下、窗前的 P95 分别为 12.49、9.07、8.09 毫秒。GPU 计时样本较少，离屏数据不能直接换算成发行版帧率。

## 复现

从工作树根目录运行，使用空目录接收结果。在 macOS 沙箱外启动 Blender。以下步骤使用工作树中已有的 M9 脚本和 Limewash.shader。先检查输出，再同步到独立工作树。保留 M6 的光照图及 M6 至 M8 的分区模型和材质，Unity 侧保留已有的 .meta。

```sh
set -e
M=Tools/Blender/ch8/garden/M9
D=$(mktemp -d)
B=/Applications/Blender.app/Contents/MacOS/Blender
for script in garden verify section match overview map; do
  "$B" -b --factory-startup --python-exit-code 1 -P "$M/$script.py" -- "$PWD" "$D"
done
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/art/*.fbx --blend "$D/Garden_V5_M9.blend" --max-tris 250000 --out "$D/review/QA.json"
```

关闭该工作树的 Unity 编辑器后，生成独立场景与开发包。每段录像从 0 开始，按 20 帧每秒编码。

```sh
cp "$D"/art/*.fbx "$D"/art/*.json Assets/_Project/Art/GardenM9/
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
"$U" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.GardenM2Builder.BuildM9 -logFile "$PWD/Logs/C8M9Build.log"
A="Builds/C8M9/Garden M9.app/Contents/MacOS/NULL SPACE"
"$A" -batchmode -gardenProbe "$D/review" -clips -logFile "$PWD/Logs/C8M9Probe.log"
"$A" -batchmode -gardenProbe "$D/review" -reloadSill -logFile "$PWD/Logs/C8M9Reload.log"
"$A" -batchmode -gardenProbe "$D/review" -perf -logFile "$PWD/Logs/C8M9Perf.log"
for i in 7 8 9 10; do
  ffmpeg -framerate 20 -i "$D/review/sequence/${i}_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -preset fast -movflags +faststart "$D/review/Walk$i.mp4"
done
cp "$M/HANDOFF.md" "$D/"
python3 "$M/report.py" "$PWD" "$D"
```
