# 《借景》V5 · M7 雨后初晴

2026-12-13　｜　Blender 5.2.3 LTS　｜　Unity 6000.3.28f1　｜　独立工作树 `art/c8-v5-m0`

[离线评审](review/index.html)　·　[制作场景](Garden_V5_M7.blend)　·　[48 组资产](M7.csv)　·　[帧耗时](review/performance.csv)　·　[碰撞差异](review/collision.json)

## 试玩

打开工作树中的 `Builds/C8M7/Garden M7.app`。从园外出发，向前穿过门楼。看向太湖石里的叶子按 E 可以进山谷。走到镜湖边，低头看水里的灯阁，按 E 可以进入夜园。回到入口附近按 E 返回。到书斋后径直走过八角窗，回头沿原路走回去。

WASD 移动，鼠标转头，E 操作机关，H 隐藏提示，R 回到当前机位，Q 退出。K 在地面上记录一个检查点，L 恢复。重启后按 L 可读取上次手动保存的位置。试玩使用独立文件 `C8-M7-garden.json`，没有接入主线存档、章节菜单和前章结尾。

数字键 1 至 9 依次跳到雨庭、滑窗、断桥观察点、拱下、月门、书斋、山谷、夜园和园外。F1 至 F10 沿用 M5 的书斋和塔前机位。Mac 功能键可能需要配合 fn。跳机位会改变部分状态，要检查解法时请从园外实际走一遍。

## 对照 V5 看这四处

- **门楼和太湖石**　[实机画面](review/C8_entry_sill.png)里，灯笼挂在檐下。竹丛沿墙向两侧展开，石脚补了苔和碎石，保留石孔中能通向山谷的那片叶子。
- **镜湖**　[水榭外](review/align.png)能看到岸上的花树和廊柱倒影。[到半门前](review/glimpse.png)，水下仍能看见白天岸上没有的灯阁。白天的倒影用 896 × 504 副相机，排除水面与夜阁，按水线裁剪。夜阁继续使用独立视角。两路采集分别缓存，切换分区后刷新。
- **石中山水**　[进入山谷](review/Walk8.mp4)后，叶桥起点有花树和小块山石。岩壁沿山体方向分出深浅，谷底有雾。叶桥高度、净宽和原有缺口保持不变。
- **书斋**　[连续跨窗](review/Walk10.mp4)时，窗前的雾会随玩家位置变浓、散开。它遮住了大部分石坪切换，远近塔和石坪仍在固定位置切换。切换时两侧松树会显现，低头看也可能察觉石坪接通。塔内没有可走楼层。

[轴测图](review/garden.png)用 Blender 渲染，隐藏远山和其他空间，湖面用素色标示。评审页金线来自玩家路径节点。八个编号对应 Unity 画面，另有十六组 M6、M7 同机位对比。

## 资产和检查

新增 7 个 FBX、12 个网格、267,324 个三角面。加上 M6，合计 27 个 FBX、267 个网格、900,862 个三角面，包含互斥状态。[分区表](review/zones.csv)统计导出时的材质标识。主园、外墙、书斋等 8 个分区仍超出原计划的材质种类参考线。运行时的窗雾另用一块无碰撞平面。

本轮沿用 M6 的 9 张光照图和 153 个静态网格。新增细节共用顶点色材质，不写入旧图集。大面积花木关闭实时投影，保留原有建筑的阴影。新增枝叶与装饰没有独立碰撞。未重新烘焙整园，相关取舍在低角度近看时更明显。

Blender 重开源文件和 7 个新增 FBX，项目检查通过。[25 条警告](review/warnings.csv)包括内部贴合、分区标高、花瓣包裹和重复点。项目检查把顶点色材质列为纯色，已另行[回读顶点颜色](review/colors.json)，并在 Unity 导入时检查颜色通道。M6 资产的检查记录沿用[上一批报告](../M6/review/QA.json)。[碰撞对比](review/collision.json)中，997 个箱体和 21 条路线都与 M6 一致。308 个高度样本的最大偏差为 25.83 毫米。窗前 9 个采样眼位的塔尖视线均无遮挡。

## 独立包实测

[186 项检查](review/test.tsv)和[15 项重启读档检查](review/restart.tsv)均通过。新增测试覆盖岸景缓存、夜园灯树、峡谷花木及塔坪分区的切换。测试使用独立文件。

[帧耗时表](review/performance.csv)来自 Apple M3、Metal、Unity 开发包，分辨率 1600 × 900。每组预热 24 帧，采样 120 帧，回读 1 像素等待渲染完成。全开时，镜湖、桥下、双塔压力测试的 P95 分别为 12.42、10.22、8.79 毫秒。GPU 有效计时样本很少，离屏数据不能直接换算成发行版帧率。

镜湖全开时批次中位数为 342，纹理占用 255.56 MiB。120 帧中，夜阁采集 116 次，岸景采集 116 次。双塔只在压力测试中同时显示。运行时的显示条件和纹理依赖可查[分区表](review/zones.csv)及[哈希清单](review/dependencies.json)。

## 复现

从工作树根目录运行，使用空目录接收结果。在 macOS 沙箱外启动 Blender。先检查输出，再同步到独立工作树。保留 M6 的 20 个分区及 9 张光照图，Unity 侧保留已有的 .meta。

```sh
set -e
M=Tools/Blender/ch8/garden/M7
D=$(mktemp -d)
B=/Applications/Blender.app/Contents/MacOS/Blender
for script in garden verify section match overview map; do
  "$B" -b --factory-startup --python-exit-code 1 -P "$M/$script.py" -- "$PWD" "$D"
done
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/art/*.fbx --blend "$D/Garden_V5_M7.blend" --max-tris 250000 --out "$D/review/QA.json"
```

关闭该工作树的 Unity 编辑器后，生成独立场景与开发包。每段录像从 0 开始，按 20 帧每秒编码。

```sh
cp "$D"/art/*.fbx "$D"/art/*.json Assets/_Project/Art/GardenM7/
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
"$U" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.GardenM2Builder.BuildM7 -logFile "$PWD/Logs/C8M7Build.log"
A="Builds/C8M7/Garden M7.app/Contents/MacOS/NULL SPACE"
"$A" -batchmode -gardenProbe "$D/review" -clips -logFile "$PWD/Logs/C8M7Probe.log"
"$A" -batchmode -gardenProbe "$D/review" -reloadSill -logFile "$PWD/Logs/C8M7Reload.log"
"$A" -batchmode -gardenProbe "$D/review" -perf -logFile "$PWD/Logs/C8M7Perf.log"
for i in 7 8 9 10; do
  ffmpeg -framerate 20 -i "$D/review/sequence/${i}_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -preset fast -movflags +faststart "$D/review/Walk$i.mp4"
done
cp "$M/HANDOFF.md" "$D/"
python3 "$M/report.py" "$PWD" "$D"
```
