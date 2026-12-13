# 《借景》V5 · M4 两个隐藏世界

2026-12-13　｜　Blender 5.2.3 LTS　｜　Unity 6000.3.28f1

[离线评审](review/index.html)　·　[Blender 源文件](Garden_V5_M4.blend)　·　[9 组资产](M4.csv)　·　[Unity 测试](review/test.tsv)

## 先走一遍

在 `~/Dev/NullSpace-c8-m0` 打开 `Builds/C8M4/Garden M4.app`。WASD 移动，鼠标转头，E 交互，R 回到当前机位，H 开关提示，Q 退出。Mac 上若功能键用于系统控制，请按住 fn。

| 机位 | 推荐走法 |
| --- | --- |
| F1 | 开场站在接桥后的栈道上。看对岸的半月门，再看水下的三层灯阁。左右挪一步，观察灯阁和圆门的相对位置。朝倒影按 E 进入夜园。 |
| F2 至 F4 | F2 落在夜园入口，F3 看窗纸，F4 看西廊。每层左起第二格是橙窗。沿两排灯走回入口圆门旁，按 E 返回日园。 |
| F5 | 对准太湖石孔边的叶片，按 E 到山谷西岸。入口石只供观察。 |
| F6 至 F9 | F6 沿叶脉向东走，F7 看北侧缺口，F8 在桥心向北看三孔和双瀑，F9 从东岸回望。回到 F6 西岸落脚点按 E 返回庭院。 |
| F10 | 在月门前按 E。每次停稳后再按，指针依次转过四个方位。下方刻度落在门槛上，右侧把手固定。 |

数字键 1 至 9 保留前庭、滑窗、断桥、廊下、月门、书斋、山谷、夜园和外围机位。要重新试断桥，按 3 再按退格键。滑窗与月门的操作沿用 M3。

## 两个世界怎样连起来

- [一池双园](review/Walk7.mp4)　半门从原来的北岸移到栈道南侧对岸，水线在 −0.45 米，穿过圆心。日园只见空台。独立相机从水线下采集灯阁和月亮，水面按视线投影并加波纹。夜园落脚台首段长 6.4 米，两条侧廊可走。灯阁内部未开放。
- [一石万山](review/Walk8.mp4)　入口石斜放 36°。山体用同一份三孔网格，转向桥心后调整孔道纵深。[两张正交剪影和桥心视线记录](review/profiles.json)可对照。叶片另建厚度、叶柄、叶脉与北侧缺口。两岸相距 12 米，中间通行带宽 2.4 米，双股瀑布落差约 24 米。
- [旋转月门](review/Walk9.mp4)　四个固定位置对应内环的红色指针。下方刻线移至地面，避免落到地台内。这里只验证转动、读数和通行，尚未设定正式章节的解锁顺序。

## 验收与限制

- Blender 源文件分成 `01 Night garden`、`02 Stone valley`、`03 Day shore`。可以用顶部场景选择器切换。水面倒园、夜空和山雾使用 Unity 着色器。Blender 预览用于看模型与构图。
- [项目质检](review/QA.json)通过一个源文件和六个 FBX。共 321,908 个三角面，含主园与互斥空间。81 条警告包括 46 条重叠 UV、22 条内部贴合面、6 条重复顶点、6 条最低点低于零和 1 条纯色材质。平铺纹理复用 UV，月亮用纯色发光材质，山体与水下构件延伸到零面下。内部贴合面和重复顶点仍有优化余地。
- Unity 导入 212 个网格和 973 个碰撞盒。Mac 包内玩家控制器通过 119 项检查，含 16 条配置路线、两处进出与背向误触、四向月门和既有断桥跳跃测试。新增路线含夜园两侧回廊、叶桥回程和两条偏离中线的路径。[271 处采样](review/heights.json)中有 245 处沿叶桥分布，最大高差 25.83 毫米。碰撞随本轮山谷和夜园重建，指纹见 Inventory.json。
- 评审版用 E 切换到固定落点，切换时会改变镜头方向。倒影只在半门前方的水域生效，从远处斜看能察觉水色过渡。瀑布和雾脚仍有简化的几何轮廓。试玩包独立于正式章节，未验收目标机帧率、最终烘焙或完整通关流程。

## 复现

保留 GardenM1 至 GardenM3 的目录，M4 复用原有机关、外墙、贴图和配景。新模型、三份着色器与材质在 `Assets/_Project/Art/GardenM4`。编辑器菜单 `NULL SPACE/Levels/C8 Garden M4/Generate` 生成独立场景。玩家和录制脚本位于 `Assets/_Project/Scripts/Playtests`。

在工作树根目录运行下列命令。macOS 上 Blender 需要在沙箱外运行。用新目录接收结果，避免覆盖已有文件。正式复制前先检查 QA。

```sh
M=Tools/Blender/ch8/garden/M4
D=$(mktemp -d)
mkdir -p "$D/review"
B=/Applications/Blender.app/Contents/MacOS/Blender
for script in garden scenes section profile preview; do
  "$B" -b --factory-startup --python-exit-code 1 -P "$M/$script.py" -- "$PWD" "$D" || exit 1
done
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/art/*.fbx --blend "$D/Garden_V5_M4.blend" --max-tris 250000 --out "$D/review/QA.json"
```

通过后只同步 FBX 和 JSON，保留 Unity 的 .meta。关闭本工作树的编辑器后再构建。视频用固定步长采样，每秒 20 帧，走查中有切镜。

```sh
cp "$D"/art/*.fbx "$D"/art/*.json Assets/_Project/Art/GardenM4/
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
"$U" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.GardenM2Builder.BuildM4 -logFile "$PWD/Logs/C8M4Build.log"
"Builds/C8M4/Garden M4.app/Contents/MacOS/NULL SPACE" -batchmode -gardenProbe "$D/review" -clips -logFile "$PWD/Logs/C8M4Probe.log"
for i in 7 8 9; do
  ffmpeg -framerate 20 -i "$D/review/sequence/${i}_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -preset fast -movflags +faststart "$D/review/Walk$i.mp4"
done
cp "$M/HANDOFF.md" "$D/"
python3 "$M/review.py" "$PWD" "$D"
```
