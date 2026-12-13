# 《借景》V5 · M3 铺园

2026-12-13　｜　Blender 5.2.3 LTS　｜　Unity 6000.3.28f1

[离线评审](review/index.html)　·　[主园正交图](review/Axon.png)　·　[Blender 文件](Garden_V5_M3.blend)　·　[11 组资产](M3.csv)　·　[实机记录](review/test.tsv)

## 从园门开始

在 `~/Dev/NullSpace-c8-m0` 打开 `Builds/C8M3/Garden M3.app`。WASD 移动，鼠标转头，空格跳跃。E 操作机关，H 显示或隐藏提示，R 回到当前检查点，退格键重置机关，Esc 暂停，Q 退出。Mac 若默认用功能键调节系统设置，请按住 fn。

| 机位 | 看什么 |
| --- | --- |
| F1 | 从松树旁进门，再回头走出。过门自动切换，两个方向都不用按 E。 |
| F2、F3、F4 | 横看扇窗、海棠窗和菱窗，再到近处找山亭。走到竹院另一侧能看见亭子实际有多小。 |
| F5、F6 | 从暗道向西走，出廊后左转回竹院。再上高廊，沿栏杆找到歇山亭。 |
| F7、F8、F9 | 从桥头看六角顶，到榭内回望，再沿折线栈道走回湖岸。这三处机位会直接接通断桥。 |
| F10 | 看垂柳、荷叶与近岸石头有没有挡住桥口。 |

数字键 1 至 9 仍可到前庭、滑窗、断桥、廊下、月门、书斋、叶桥、夜园和外围。想自己接桥，先按 3 和退格键。向右后方移到铜片上，看向左栏，等两枚红色半环合成圆再按 E。

## 这次交付了什么

- [竹院与折廊](review/Walk5.mp4)　B03–B05 的窗洞贯穿墙体，窗后是有厚度的山石和小亭。三扇花窗固定，竹院里的八角滑窗保留原操作。C05–C07 包括直栏、转角、收头、两处高亭和桥下暗道。
- [湖面](review/Walk6.mp4)　D06–D08 包括对边约 5.6 米的六角水榭、坐凳、木栈道、柳树与水生植物。东侧两柱分开，给通往岸边的路线让出空间。
- [园外](review/Walk4.mp4)　J01、J02 包括边长约 96 米的白墙、转角、门楼和辨向松。外门复制内门木作，门扇和五金同向。门槛两侧分别显示园外和主园，跨门保留朝向、速度和相对位置。

## 实测与限制

- Unity 导入 185 个网格、958 个碰撞盒和 15 个材质标识。Mac 包内的玩家控制器通过 91 项检查，包含 12 条配置路线、暗道两侧、双向穿门和 108 次跳跃。上下两路分段测试。沿外墙两个方向各约 400 米，模拟行走各用 100.42 秒。测试时间不代表首次游玩时长。
- [19 处高度](review/heights.json)中，模型与碰撞面相差最多 15 毫米，位于木栈道。[暗道横向净宽](review/clearance.json)每 5 厘米测一处，每处测 9 个高度，最小采样值 2.446 米。三个窗心的视线都穿过墙体。[俯视与剖面](review/sections.svg)保留了上下层位置。
- [项目质检](review/QA.json)通过 1 个 Blender 文件和 5 个 FBX。五包共 328,220 个三角面，含替换后的主园和单独显示的外围。86 条警告中有 40 条重叠 UV、27 条内部贴合面、14 条重复顶点、5 条最低点低于原点。平铺贴图复用 UV，根部和基础下埋。正式烘焙前还要检查第二套 UV，清理多余内面和重复顶点。
- **仍能看见跨门切换。** 从门外看见的是照壁，过门后换成竹院。园外长墙重复，靠树位和门楼辨向，远山和树冠仍较粗。花窗后的山亭是实物缩景。夜园、山谷、书斋和塔顶沿用样板，分别留给 M4、M5。当前文件用于独立试玩，尚未接入正式章节，也未做最终光照和性能验收。

## 文件与复现

Unity 从 `Assets/_Project/Art/GardenM3` 读取五个 FBX 和两份 JSON。Garden 替换主园，Bamboo、Turns、Banks 分别补竹院、折廊和湖岸，Outer 单独显示。没有重做的机关、空间和贴图继续读取 GardenM2、GardenM1。保留这两个目录。Unity 菜单 `NULL SPACE/Levels/C8 Garden M3/Generate` 可生成独立场景。

在工作树根目录运行下列命令。macOS 上 Blender 需要在沙箱外运行。用新目录接收结果，避免覆盖已有文件。正式复制前先检查 QA。

```sh
M=Tools/Blender/ch8/garden/M3
D=$(mktemp -d)
mkdir -p "$D/review"
B=/Applications/Blender.app/Contents/MacOS/Blender
for script in garden section overview; do
  "$B" -b --factory-startup --python-exit-code 1 -P "$M/$script.py" -- "$PWD" "$D" || exit 1
done
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/art/*.fbx --blend "$D/Garden_V5_M3.blend" --max-tris 250000 --out "$D/review/QA.json"
```

通过后只同步 FBX 和 JSON，保留 Unity 的 .meta。关闭本工作树的编辑器后再构建。视频用固定步长采样，每秒 20 帧，走查中有切镜。

```sh
cp "$D"/art/*.fbx "$D"/art/*.json Assets/_Project/Art/GardenM3/
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
"$U" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.GardenM2Builder.BuildM3 -logFile "$PWD/Logs/C8M3Build.log"
"Builds/C8M3/Garden M3.app/Contents/MacOS/NULL SPACE" -batchmode -gardenProbe "$D/review" -clips -logFile "$PWD/Logs/C8M3Probe.log"
for i in 4 5 6; do
  ffmpeg -framerate 20 -i "$D/review/sequence/${i}_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -preset fast -movflags +faststart "$D/review/Walk$i.mp4"
done
cp "$M/HANDOFF.md" "$D/"
python3 "$M/review.py" "$PWD" "$D"
```
