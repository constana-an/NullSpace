# 《借景》V5 · M2 定质样板

2026-12-13　｜　Blender 5.2.3 LTS　｜　Unity 6000.3.28f1

[评审页](review/index.html)　·　[全园模型](Garden_V5_M2.blend)　·　[太湖石高低模](A04_Sculpt.blend)　·　[12 组清单](M2.csv)

## 先看三处

- **F1 雨庭。** 石头有三个贯通孔。叶片加了厚度、缺口、叶脉和两道水痕。进门前看石头与门洞的明暗关系，靠近后再看叶尖。
- **F2 桥下。** 从低路向北看，铜色拱心和扇形券石把桥洞从廊柱中分出来。M1 的廊下机位仍然保留，可以按 4 回看原来的遮挡。
- **F3 高廊。** 站在东侧方亭朝南偏西看。断桥近岸、门楼和远山在同一画面。栏杆仍会挡住部分远岸桥面。另有一张低 5 厘米的同角度截图。

F4 从右边看滑窗。竹枝进入窗内，楼梯仍可见。滑窗的完整窗格和窗后景深留在 M3 竹院阶段调整。

## 试玩

在 `~/Dev/NullSpace-c8-m0` 中打开 `Builds/C8M2/Garden M2.app`。Mac 键盘将功能键用于系统控制时，按住 fn 再按 F1 至 F4。

WASD 移动，鼠标转头，空格跳跃。E 操作滑扇、接桥、转环或切换窗外石坪。H 开关提示，R 返回当前机位，退格键重置机关，Esc 暂停，Q 退出。按 1 至 9 依次到前庭、花窗、断桥、廊下、月门、书斋、叶桥、夜园和外围。

按 3 后，向右后方移到铜片上，看向左栏，把两枚红色半环对成圆后按 E。绕到南端走上桥。按 6 后走到窗前，按 E 接通塔坪，再沿原路走回。

## 数字和范围

- 精修 A01–A05、C01–C03、D01–D04。主园 201,736 个三角面，断桥状态 1,804 个，接通状态 2,164 个。三个 FBX 合计 205,704 个，包含互斥桥态。清单按资产编号汇总，另有配景。整园包包含 13 种材质，兼有多个分区与南侧远山，单网格一个材质槽。后续按可见区拆分时要重新核算每区材质数。
- [导出清单](Inventory.json)记录分组、对象、面数和材质。太湖石高模 138,284 个面，游戏石体 10,500 个三角面，配有独立 AO 和切线空间法线贴图。烘焙用 Cycles，1024 像素，采样 12，外扩 34 毫米，最大射线距离 72 毫米。独立高模在 A04 源文件中默认隐藏。
- [Blender 检查](review/QA.json)覆盖重开源文件与三个 FBX，qa_check 已执行。0 个错误，71 条警告。平铺 UV0 有意复用。重合顶点和背靠背的面来自模块接触和封口。多边面用于岸石端盖。部分构件低于地平面。明细按文件列在报告中。Unity 导入新 FBX 时生成 UV1，并检查切线和第二套 UV 是否存在。尚未验收光照图集间距和最终静态光照。
- [净空记录](review/Clearance.json)确认三孔均可透视。拱下按宽 2.4 米取左、中、右三线，最低约 3.24 米。[叠图](review/sections.svg)和[高度记录](review/heights.json)对比 14 处模型与碰撞面，最大高差 8 毫米，出现在独立叶桥的叶脉。908 个碰撞盒和 8 条测试路线与 M1 完全一致。
- [Mac 实机测试](review/test.tsv)共 64 项通过，含原有 56 项和 8 个新机位。断桥从两侧桥面、左右栏顶起跳 108 次，样本中无人落到对岸。按每秒 60 步驱动项目玩家，静帧 1600 × 900，垂直视场角 75°。视频每秒 20 帧，1280 × 720，有分区切镜。未做人手盲测或 GPU 性能验收。

湿石、白墙、深木、瓦檐、旧铜采用本地生成的可平铺材质。另有铺地、砌石、植被和水面样板。BC 为 sRGB，N 为切线空间法线，MS 用红通道存金属度、透明度通道存光滑度。雨后效果来自表面反光，尚无动态降雨。水面只展示静态波纹。倒园映射、完整谜题、主线入口与存档不在本轮范围内。

## 复现

M2 依赖 M1 的源文件、未替换的 FBX、测试控制器和参考机位。保留两个目录。Unity 场景由编辑器生成，路径是 `Assets/_Project/Scenes/Sandbox_C8_BorrowedScenery_M2.unity`。Unity 中使用 `NULL SPACE/Levels/C8 Garden M2/Generate` 可以重建场景。

下列命令从独立工作树根目录运行，Blender 按项目约定在沙箱外执行。输出先放到新目录。

```sh
D="$(mktemp -d)"
mkdir -p "$D/art" "$D/review"
M=Tools/Blender/ch8/garden/M2
B=/Applications/Blender.app/Contents/MacOS/Blender
for script in surfaces scholar model verify section samples; do
  "$B" -b --factory-startup --python-exit-code 1 -P "$M/$script.py" -- "$PWD" "$D" || break
done
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/art/*.fbx --blend "$D/Garden_V5_M2.blend" --max-tris 250000 --out "$D/review/QA.json"
```

检查通过后，把新目录 art 下的 FBX、PNG 和 JSON 同步至 `Assets/_Project/Art/GardenM2`，保留 Unity 的 .meta。关闭当前工作树的编辑器后构建和采集。

```sh
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
mkdir -p Builds/C8M2
"$U" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.GardenM2Builder.Build -logFile "$PWD/Logs/C8M2Build.log"
"Builds/C8M2/Garden M2.app/Contents/MacOS/NULL SPACE" -batchmode -gardenProbe "$D/review" -clips -logFile "$PWD/Logs/C8M2Probe.log"
for i in 1 2 3; do
  ffmpeg -framerate 20 -i "$D/review/sequence/${i}_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -movflags +faststart "$D/review/Walk$i.mp4"
done
cp "$M/HANDOFF.md" "$D/"
python3 "$M/review.py" "$PWD" "$D"
```

