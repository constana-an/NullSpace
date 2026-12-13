# 《借景》V5 · M5 一窗千里

2026-12-13　｜　Blender 5.2.3 LTS　｜　Unity 6000.3.28f1

[连续跨窗录像](review/Walk10.mp4)　·　[离线评审](review/index.html)　·　[Blender 源文件](Garden_V5_M5.blend)　·　[6 组资产](M5.csv)

## 试玩

在 `~/Dev/NullSpace-c8-m0` 打开 `Builds/C8M5/Garden M5.app`。开场就在书斋。先看八角窗里的塔尖，再按 W 直走，越过窗槛后转身走回来。跨窗时无需跳跃或切换机位。想停在窗前看变化，可以走到距窗约 1.2 米处按 E 提前接通石坪。

WASD 移动，鼠标转头，H 开关提示，R 返回机位，Q 退出。K 在书斋或塔坪保存一个试玩检查点，L 读取。存档文件是 Unity 持久数据目录中的 `C8-M5-study.json`，重启后按 L 恢复。Mac 的功能键如果默认控制系统设置，请按住 fn。

| 机位 | 观察重点 |
| --- | --- |
| F1 | 距窗 2.4 米。左右移动，看斜松是否挡住塔刹。 |
| F2、F3、F4 | 侧案、盆景和窗外斜松。盆中有园门、湖面和复道。 |
| F5、F6 | 从窗前半米到门槛。低头看两边石板的接缝。 |
| F7、F8、F9 | 从石坪看向孤峰，沿石道到塔门。可以绕塔一圈。 |
| F10 | 从窗外看回书斋，走进去再转身看远塔。 |

数字键 1 至 9 沿用前庭、滑窗、断桥、廊下、月门、书斋、山谷、夜园和园外机位。M4 的两个隐藏世界仍可从主园进入。

## 制作与实测

- **书斋**　侧案高 0.78 米，盆宽 0.85 米。缩短了靠近入口的桌沿，给从高廊进屋的路线留出空间。窗框保留原开口，增加木饰、铜线与侧格。[书斋录像](review/Walk11.mp4)
- **跨窗**　两塔共用七层檐口和塔刹比例。接近窗框时，远塔沿视线移近，随后近塔接替远塔，石坪出现。退回书斋后恢复远景。两边共用群山与云海。窗槛与石坪都在 8 米标高，窗外首段深 4.8 米。[9 个眼位与 7 层檐口校核](review/match.json)
- **孤峰**　近塔高 24 米，37,288 个三角面。远塔 6,344 个。六个 FBX 合计 360,654 个三角面，包含更新后的主园和互斥的远近塔。首层可近看，塔内没有可走楼层。[塔前录像](review/Walk12.mp4)
- **实机**　独立 Mac 包导入 255 个网格和 997 个碰撞盒。[156 项测试](review/test.tsv)通过，含 21 条配置路线、中心与左右偏移 0.62 米的双向跨窗、进入书斋、绕塔和回程。跨窗时玩家持续接地，未测出脚底高度跳变。另起进程后，[4 个检查点](review/restart.tsv)均恢复位置、朝向、俯仰和远近塔状态。测试使用独立文件，没有改玩家存档。
- **模型**　[308 处高度采样](review/heights.json)中最大偏差 25.83 毫米，30 个窗前及门后采样点最大偏差 15 毫米。修整了石板下的填缝层。Blender 源文件和六个 FBX 均通过[项目检查](review/QA.json)。61 条警告包括内部贴合面 25 条、重叠 UV 23 条、最低点低于零 6 条、重复顶点 6 条、纯色材质 1 条。云海与层山由 Unity 着色器着色，平铺贴图复用 UV。M6 还需检查静态光照 UV、内面、重复顶点与分区材质预算。

## 评审边界

连续录像由项目玩家控制器驱动。石坪在锁定窗框时整段出现，靠近时仍能察觉变化。移动过程中远近塔的光照和细部也有差异。K、L 只用于这份试玩包，正式章节的存档、解锁顺序与性能验收留到 M6。

Blender 可切换 `01 Study`、`02 Summit`、`03 Night`、`04 Valley`。云海、山色和远近塔切换以 Unity 画面为准。保留 GardenM1 至 GardenM4，M5 复用场景分区、机关和贴图。新增模型、材质及 CloudSea.shader 位于 `Assets/_Project/Art/GardenM5`，Unity 编辑器菜单 `NULL SPACE/Levels/C8 Garden M5/Generate` 生成独立场景。

## 复现


在工作树根目录运行下列命令。macOS 上 Blender 需要在沙箱外运行。用新目录接收结果，避免覆盖已有文件。正式复制前先检查 QA。

```sh
M=Tools/Blender/ch8/garden/M5
D=$(mktemp -d)
mkdir -p "$D/review"
B=/Applications/Blender.app/Contents/MacOS/Blender
for script in garden section match preview; do
  "$B" -b --factory-startup --python-exit-code 1 -P "$M/$script.py" -- "$PWD" "$D" || exit 1
done
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx "$D"/art/*.fbx --blend "$D/Garden_V5_M5.blend" --max-tris 250000 --out "$D/review/QA.json"
```

通过后只同步 FBX 和 JSON，保留 Unity 的 .meta。关闭本工作树的编辑器后再构建。视频用固定步长采样，每秒 20 帧，走查中有切镜。

```sh
cp "$D"/art/*.fbx "$D"/art/*.json Assets/_Project/Art/GardenM5/
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
"$U" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod NullSpace.EditorTools.GardenM2Builder.BuildM5 -logFile "$PWD/Logs/C8M5Build.log"
"Builds/C8M5/Garden M5.app/Contents/MacOS/NULL SPACE" -batchmode -gardenProbe "$D/review" -clips -logFile "$PWD/Logs/C8M5Probe.log"
"Builds/C8M5/Garden M5.app/Contents/MacOS/NULL SPACE" -batchmode -gardenProbe "$D/review" -reloadSill -logFile "$PWD/Logs/C8M5Reload.log"
for i in 10 11 12; do
  ffmpeg -framerate 20 -i "$D/review/sequence/${i}_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 17 -preset fast -movflags +faststart "$D/review/Walk$i.mp4"
done
cp "$M/HANDOFF.md" "$D/"
python3 "$M/review.py" "$PWD" "$D"
```
