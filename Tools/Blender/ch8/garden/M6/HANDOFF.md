# 《借景》V5 · M6 整园集成

2026-12-13　｜　Blender 5.2.3 LTS　｜　Unity 6000.3.28f1　｜　独立工作树 `art/c8-v5-m0`

[离线评审](review/index.html)　·　[制作场景](Garden_V5_M6.blend)　·　[48 组资产](M6.csv)　·　[帧耗时](review/performance.csv)　·　[碰撞差异](review/collision.json)

## 试玩

打开工作树中的 `Builds/C8M6/Garden M6.app`。从园外出发，向前穿过门楼。看向太湖石里的叶子按 E 可以进山谷。走到镜湖边，低头看水里的灯阁，按 E 可以进入夜园。回到入口附近按 E 返回。到书斋后径直走过八角窗，回头沿原路走回去。

WASD 移动，鼠标转头，E 操作机关，H 隐藏提示，R 回到当前机位，Q 退出。K 在地面上记录一个检查点，L 恢复。重启后按 L 可读取上次手动保存的位置。试玩使用独立文件 `C8-M6-garden.json`，没有接入主线存档、章节菜单和前章结尾。

数字键 1 至 9 依次跳到雨庭、滑窗、断桥观察点、拱下、月门、书斋、山谷、夜园和园外。F1 至 F10 沿用 M5 的书斋和塔前机位。Mac 功能键可能需要配合 fn。跳机位会改变部分状态，要检查解法时请从园外实际走一遍。

## 模型与照明

- 以 M5 源场景为准，保留四个 Blender 场景和分区原点。共 20 个 FBX，255 个网格。删除 196 个完全重合的内面，合并 196 个重复顶点。总计 633,538 个三角面，包含互斥的桥段和远近塔。远塔 6,344 个三角面，近塔 37,288 个。各分区的显示条件、面数、材质和哈希见[分区表](review/zones.csv)。
- 保留平铺贴图的 UV0。为静态光照另做 UV1，按分区打包。对 FBX 回读的 153 个静态网格逐面检查，146,314 个图块的包围框各向外扩 2 像素后仍无重叠。九张 2048² 图集的目标密度为每米 10 至 32 像素，超大块和细长面按边长限制单独缩放。详见 [UV1](review/UV1.json) 和[图集参数](review/light.json)。
- Cycles 以 12 个采样烘焙天空漫反射入射光，保留 33% 环境补光，不乘材质底色。线性半精度 EXR 导入 Unity 后采用 BC6H。太阳、桌灯、灯笼和可动机关继续使用实时光照。水面、细小植被、远景和部分高密度构件也保留实时照明。烘焙只考虑同一空间内参与烘焙的网格。低密度区和远处 mip 仍需留意接缝。
- Unity 构建前检查 `Hashes.json`。模型、布局、机位或光照图与清单不一致时停止构建。改动几何或天空设置后重跑生成和烘焙。M1 至 M5 提供的共享材质、贴图、着色器和对应 .meta 见[依赖表](review/dependencies.json)。
- 项目 QA 通过，插件报告共 154 条警告，其中 UV0 重叠 78 条，内部贴合面 36 条，原点标高 19 条，重复顶点 16 条，纯色材质 5 条。详见[逐条说明](review/warnings.csv)。本轮没有扩大焊接阈值去消除部分贴合边，避免破坏孔洞和独立构件。分区表用材质种类对照计划的槽数参考线。8 个分区超过这条线，书斋为 13 种，后续优先合并小物件的材质。
- [碰撞与剖面](review/sections.svg)按 M5 的箱体和路线复测。997 个箱体的 SHA-256 相同，21 条路线配置相同，308 个采样点没有变化。最大高差 25.83 毫米，低于 30 毫米。塔前只有外部石坪和首层外立面可供近看。锁定窗框时石坪仍会整段出现。

## 实机与耗时

- [182 项实机检查](review/test.tsv)和[15 项重启检查](review/restart.tsv)通过。11 处全园检查点覆盖园外、主园、夜园、山谷、书斋和塔坪。另有 4 处检查沿用 M5 书斋存档格式。重启会恢复朝向、位置、桥段、滑窗当前值和目标值、月门转角和目标角、远近塔以及分区可见性。测试文件写在评审临时目录里。
- [原始数据](review/frames.tsv)来自 Apple M3、Metal、1600 × 900、Unity 开发包。三处机位各跑五组，每组预热 24 帧，再沿相同轨迹采 120 帧。每帧回读 1 像素，计入等待与回读。另附[异步提交记录](review/queued.tsv)。计时不含录屏，也不代表全屏发行包的帧率。每组只有 3 至 4 个有效 GPU 计时样本，不能据此判断显卡余量。
- 全开时，镜湖、桥下和双塔压力测试的帧间隔 P95 分别为 11.86、7.71 和 8.57 毫秒。三处批次中位数分别为 267、331 和 154。桥下含阴影重绘约 112 万个三角面，关主光阴影后约 25 万。下一轮应先检查高廊的投影成本。双塔同屏只用于压力测试。
- 镜湖全开时，副相机在 120 帧中采集 116 次，桥下和书斋均为 0 次。固定眼位复用上一帧采集，切换空间或读档后刷新。门景仅指镜湖副相机。水面倒影采用单独的夜阁立面，不包含可递归采集的门。
- [轴测图](review/garden.png)由 Blender 从主园模型渲染，隐藏远山和其他空间，用素色水面标出湖区。金色路线按玩家路径节点投影。评审页内八个编号对应 Unity 实机截图。[俯视实机图](review/overview.png)保留远山与远塔。

## 复现

从工作树根目录运行，使用空目录接收结果。在 macOS 沙箱外启动 Blender。先检查输出，再同步到独立工作树。复用 M2 的共享 PNG，Unity 侧保留已有的 .meta。

```sh
set -e
M=Tools/Blender/ch8/garden/M6
D=$(mktemp -d)
B=/Applications/Blender.app/Contents/MacOS/Blender
for script in garden verify section match overview map bake; do
  "$B" -b --factory-startup --python-exit-code 1 -P "$M/$script.py" -- "$PWD" "$D"
done
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/art/*.fbx --blend "$D/Garden_V5_M6.blend" --max-tris 250000 --expect-lightmap-uv --out "$D/review/QA.json"
```

关闭该工作树的 Unity 编辑器后，生成独立场景与开发包。每段录像从 0 开始，按 20 帧每秒编码。

```sh
cp "$D"/art/*.fbx "$D"/art/*.json "$D"/art/*.exr Assets/_Project/Art/GardenM6/
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
"$U" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.GardenM2Builder.BuildM6 -logFile "$PWD/Logs/C8M6Build.log"
A="Builds/C8M6/Garden M6.app/Contents/MacOS/NULL SPACE"
"$A" -batchmode -gardenProbe "$D/review" -clips -logFile "$PWD/Logs/C8M6Probe.log"
"$A" -batchmode -gardenProbe "$D/review" -reloadSill -logFile "$PWD/Logs/C8M6Reload.log"
"$A" -batchmode -gardenProbe "$D/review" -perf -queued -logFile "$PWD/Logs/C8M6Queue.log"
"$A" -batchmode -gardenProbe "$D/review" -perf -logFile "$PWD/Logs/C8M6Perf.log"
for i in 7 8 9 10; do
  ffmpeg -framerate 20 -i "$D/review/sequence/${i}_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -preset fast -movflags +faststart "$D/review/Walk$i.mp4"
done
cp "$M/HANDOFF.md" "$D/"
python3 "$M/report.py" "$PWD" "$D"
```
