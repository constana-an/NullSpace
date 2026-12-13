# 《借景》V5 · M8 一窗千里

2026-12-13　｜　Blender 5.2.3 LTS　｜　Unity 6000.3.28f1　｜　独立工作树 `art/c8-v5-m0`

[离线评审](review/index.html)　·　[制作场景](Garden_V5_M8.blend)　·　[48 组资产](M8.csv)　·　[帧耗时](review/performance.csv)　·　[碰撞差异](review/collision.json)

## 试玩

打开工作树中的 `Builds/C8M8/Garden M8.app`。从园外出发，向前穿过门楼。看向太湖石里的叶子按 E 可以进山谷。走到镜湖边，低头看水里的灯阁，按 E 可以进入夜园。回到入口附近按 E 返回。按 6 到书斋，径直走过八角窗，回头沿原路走回去。

WASD 移动，鼠标转头，E 操作机关，H 隐藏提示，R 回到当前机位，Q 退出。K 在地面上记录一个检查点，L 恢复。重启后按 L 可读取上次手动保存的位置。试玩使用独立文件 `C8-M8-garden.json`，没有接入主线存档、章节菜单和前章结尾。

数字键 1 至 9 依次跳到雨庭、滑窗、断桥观察点、拱下、月门、书斋、山谷、夜园和园外。F1 至 F10 沿用 M5 的书斋和塔前机位。Mac 功能键可能需要配合 fn。跳机位会改变部分状态，要检查解法时请从园外实际走一遍。

## 一窗千里

先看[跨窗往返](review/Walk10.mp4)。窗楣下补了菱花格、铜边和玉坠。走近窗台时，先看见松冠，再看见雾下的路。走回来，塔坪重新隐入云中。可以用[书斋](review/study.png)、[塔坪](review/terrace.png)和[山谷](review/ridge.png)检查树冠边缘、山壁和石路的层次。评审页保留了 16 组 M7 与 M8 的同机位对比。

在窗前 19.55 至 22.18 米的纵坐标区间，副相机从同一眼位渲染另一侧景物。副本共用网格和材质，没有碰撞体。副相机关闭阴影，分辨率为 1600 × 900。云雾从上向下揭开塔坪。正常向前走到 20.85 米时切换碰撞，按 E 最早可在 20.72 米切换。折返时低于 20.51 米切回。相机专用层占用 25 至 29，接入主线前需核对层配置。

在 20.73 米处分别强制使用[书斋状态](review/switchFar.png)和[塔坪状态](review/switchNear.png)，两张实机截图的峰值信噪比为 43.27 dB。这个数只反映一个眼位的整帧差异。副相机的阴影和雾效会带来局部明暗差别，偏头、贴边和折返仍需结合录像检查。窗前 9 个[塔尖采样眼位](review/match.json)均无遮挡。

## 模型与光照

本轮导出 12 个 FBX，其中 11 个更新已有分区，Carved 增加门楼、书斋、高廊和水榭的细木作。全章合计 28 个分区，271 个网格，1,442,282 个三角面。统计涵盖互斥场景，未计副相机重复绘制。[材质种类超过参考线的分区](review/zones.csv)有 8 个，分别为 Far、Garden、Night、Outer、Peak、Stone、Study、Summit。

[Blender 源文件与 12 个 FBX](review/QA.json)通过检查，仍有 [94 条警告](review/warnings.csv)，包括重复 UV、内部贴面和分区标高等。重开文件核对了[153 个静态网格](review/bakedMatch.json)的变换、顶点、面角索引及 UV1，结果与 M7 一致。继续用 M6 的 9 张光照图，未重新烘焙。新增装饰没有独立碰撞，也没有烘入间接光。

## 独立包实测

[187 项运行检查](review/test.tsv)与[15 项重启读档检查](review/restart.tsv)均通过。与 M7 相比，[997 个碰撞盒、21 条路线和 308 个高度样本](review/collision.json)均未改变。高度样本最大偏差为 25.83 毫米。

[帧耗时](review/performance.csv)来自 Apple M3、Metal、Unity 开发包。1600 × 900 离屏渲染，每组预热 24 帧，左右移动采样 120 帧，每帧回读一个像素等待渲染完成。全开时，镜湖、桥下、窗前的 P95 分别为 9.99、7.74、10.1 毫秒。窗前开启了双景叠化，与 M7 的双塔压力测试口径不同。GPU 计时有效样本少，离屏测量不能直接换算为发行版帧率。

## 复现

从工作树根目录运行，使用空目录接收结果。在 macOS 沙箱外启动 Blender。先检查输出，再同步到独立工作树。保留 M6 的光照图及 M6、M7 的分区模型，Unity 侧保留已有的 .meta。

```sh
set -e
M=Tools/Blender/ch8/garden/M8
D=$(mktemp -d)
B=/Applications/Blender.app/Contents/MacOS/Blender
for script in garden verify section match overview map; do
  "$B" -b --factory-startup --python-exit-code 1 -P "$M/$script.py" -- "$PWD" "$D"
done
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/art/*.fbx --blend "$D/Garden_V5_M8.blend" --max-tris 250000 --out "$D/review/QA.json"
```

关闭该工作树的 Unity 编辑器后，生成独立场景与开发包。每段录像从 0 开始，按 20 帧每秒编码。

```sh
cp "$D"/art/*.fbx "$D"/art/*.json Assets/_Project/Art/GardenM8/
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
"$U" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.GardenM2Builder.BuildM8 -logFile "$PWD/Logs/C8M8Build.log"
A="Builds/C8M8/Garden M8.app/Contents/MacOS/NULL SPACE"
"$A" -batchmode -gardenProbe "$D/review" -clips -logFile "$PWD/Logs/C8M8Probe.log"
"$A" -batchmode -gardenProbe "$D/review" -reloadSill -logFile "$PWD/Logs/C8M8Reload.log"
"$A" -batchmode -gardenProbe "$D/review" -perf -logFile "$PWD/Logs/C8M8Perf.log"
for i in 7 8 9 10; do
  ffmpeg -framerate 20 -i "$D/review/sequence/${i}_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -preset fast -movflags +faststart "$D/review/Walk$i.mp4"
done
cp "$M/HANDOFF.md" "$D/"
python3 "$M/report.py" "$PWD" "$D"
```
