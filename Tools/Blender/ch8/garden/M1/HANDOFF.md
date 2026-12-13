# 《借景》V5 · M1 样板

2026-12-13　｜　Blender 5.2.3 LTS　｜　Unity 6000.3.28f1　｜　待构图评审

[打开走查页](review/index.html) · [打开模型](Garden_V5_M1.blend) · [查看 22 组代理件](M1.csv)

先看[桥头侧移](review/Walk2.mp4)，留意两枚半环合起来后，能否看出哪里接上了路。再看[跨窗往返](review/Walk3.mp4)，确认塔在窗内的位置。最后看[前庭](review/Walk1.mp4)，判断石孔里的叶片是否需要再提亮。

## 试走

独立工作树为 `~/Dev/NullSpace-c8-m0`。在 Finder 打开其中的 `Builds/C8M1/Garden M1.app`。Unity 场景为 `Assets/_Project/Scenes/Sandbox_C8_BorrowedScenery_M1.unity`。场景单独构建，主线入口和存档没有接入。

WASD 移动，鼠标转向，空格跳跃。按 H 隐藏或恢复提示，R 回到最近选择的观察点，退格键重置机关并回到观察点，Esc 暂停或继续，Q 退出。数字键可直接换区。

| 键 | 地点 | 试什么 |
|---|---|---|
| 1 | 前庭 | 向左靠近太湖石，回头看亮门。进门后左转从竹院上楼，右转可走湖边低路。 |
| 2 | 花窗 | 靠近红色拉手按 E。移动中再按一次停住，继续按可走到尽头。跟着把手向右走，按 E 复位。 |
| 3 | 断桥 | 面向桥头，向右后方走到地面小铜片。看向左栏，把两枚红色半环合成圆，按 E。接通后要绕到桥南端开口上桥。 |
| 4 | 廊下 | 穿过石拱，留意拱顶铜色石块和地上的铜条。 |
| 5 | 月门 | 按 E 转动内环，每次 90°。右手侧的把手留在原位。出门后右转下楼。 |
| 6 | 书斋 | 靠近八角窗按 E，或直走到门槛。等石坪出现后走过去，回头退回书斋。 |
| 7、8、9 | 叶桥、夜园、外围 | 分别试走叶桥、落脚台和院墙外圈。三个样段独立加载。 |

## 本轮结论

- [实机测试](review/test.tsv)共 56 项通过。八条路线使用 PF_Player 的 PlayerMotor，以每秒 60 步模拟。另测跨窗退回和月门四向通行。外围沿 400 米方形路线走完用时 100.42 秒。
- 未接通时两岸间距 6.4 米，横错 0.8 米，高差 0.4 米。两岸各从桥面及左右栏顶起跳，组合六个起跳位置与三种方向，共 108 次，未成功跳到对岸。此结果只覆盖这些样本。对齐点左右各偏 12 厘米仍可接桥，偏 1 米时不触发。
- [模型与碰撞叠图](review/sections.svg)和[实测数据](review/heights.json)覆盖桥头、台阶、拱下、月门、夜园、窗槛、塔坪与叶桥。14 处最大高差 8 毫米，出现在叶脉。碰撞摘要是本次灰盒的初始记录，后续可在同一玩法版本内复查。
- 10 个正式机位均可站稳。书斋机位向北移 0.95 米，滑窗向右偏 8°，月门改平视。低路在西墙开了 2.8 米门洞。东侧下楼路线延长 0.72 米，确保落到平地。项目的 0.01 米角色离地余量计入机位记录。
- 走查在 Mac 试玩包中由脚本驱动，镜头设在脚底上方 1.65 米，垂直视场角 75°。静帧为 1600 × 900，三段视频为 1280 × 720、20 帧每秒。视频按观察点切镜，省略区间路程。没有做手动键鼠盲测。

## 还要看什么

书斋的塔能完整落进窗框。入口叶片偏暗，拱下一侧的柱脚挡住部分轮廓，花窗后首先看到的是楼梯。建议先看这三处是否需要换角度，再定 M2 的精模范围。

花窗与内环可动，月门四个朝向暂时通向同一处。接桥与跨窗采用整组切换。水面仅标范围，夜园倒阁、跨世界映射、存读档与完整谜题留到后续批次。主园之外还有比例参考模型。场景未替换主线 Renderer，hide 和 blank 均为空。

## 源文件和检查

打开 Blender 源文件，默认显示主园断桥。切换 Broken 与 Joined 可对比桥面，切换 Far 与 Summit 可对比窗景。看 Stone、Night、Outer 时只显示对应集合。模型按资产族、状态和材质合并，滑扇与内环保留局部枢轴。M0 保留逐件源几何和相机。

[项目质检](review/BlenderQA.json)使用了 qa_check 插件。源文件和 11 个 FBX 全部通过。合计 44,912 个三角面、110 个网格、8 个临时材质，每个网格一个材质槽。Unity 逐件核对导入中心，另建 908 个盒碰撞。[导出统计](FBXCheck.json)含各组面数。保留的 91 条警告可在报告中逐条查阅。

| 警告 | 原因和处理 |
|---|---|
| 纯色、UV 重叠 | 样板使用平面投影和纯色。精模要重展 UV 并单做光照贴图通道，目前未烘焙。 |
| 原点偏离地面 | 场景模块共用世界坐标，窗和门按机构枢轴处理。按定尺表检查落点。 |
| 重合顶点、背靠背的面 | 来自独立拼件的接触边和封口。项目检查未再报同向共面闪烁。精模合批前要清理内部面。 |
| 多边面 | 山石代理的顶底盖。按三角化结果计预算，精模阶段再整理拓扑。 |

## 复现

以下路径以独立工作树根目录为准。Blender 按项目约定在沙箱外运行。重建会写入指定目录，先在新目录复查。

```sh
M=Tools/Blender/ch8/garden/M1
D="$(mktemp -d)"
mkdir -p "$D/art" "$D/review"
B=/Applications/Blender.app/Contents/MacOS/Blender
"$B" -b --factory-startup --python-exit-code 1 -P "$M/export_m1.py" -- "$PWD" "$D/art"
python3 "$M/views.py" "$PWD" "$D"
"$B" -b --factory-startup --python-exit-code 1 -P "$M/section.py" -- "$D"
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/art/*.fbx --blend "$D/Garden_V5_M1.blend" --max-tris 35000 --out "$D/review/BlenderQA.json"
```

确认后将新 FBX、GardenM1.json 和 Views.json 同步到 `Assets/_Project/Art/GardenM1`，保留 Unity 的 .meta。用编辑器菜单 `NULL SPACE/Levels/C8 Garden M1/Generate` 重新生成独立场景，或关闭该工作树的编辑器后执行下列命令。复测会重新构建试玩包。

```sh
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
mkdir -p Builds/C8M1
"$U" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.GardenM1Builder.Build -logFile "$PWD/Logs/C8Build.log"
"Builds/C8M1/Garden M1.app/Contents/MacOS/NULL SPACE" -batchmode -gardenProbe "$D/review" -clips -logFile "$PWD/Logs/C8Probe.log"
for i in 1 2 3; do
  ffmpeg -framerate 20 -i "$D/review/sequence/${i}_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -movflags +faststart "$D/review/Walk$i.mp4"
done
cp "$M/HANDOFF.md" "$M/M1.csv" "$D/"
python3 "$M/review.py" "$D"
```

