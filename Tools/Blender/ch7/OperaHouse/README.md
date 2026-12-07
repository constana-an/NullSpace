# C7 Opera House | 视频重建 v0.1

这是从获授权的小红书参考视频手工参数化重建的可编辑场景，不是从视频导出的作者网格。没有拷贝画作、贴图、标志、音乐或视频像素到场景。

- 输入：../References/OperaHouse_Rednote_Reference.mp4，1280×720 / 159.61s。六秒分镜索引：../References/OperaHouse_ShotContact.jpg，首格约 3s，之后每格 +6s（粗定位）。
- 画面约 0:03–0:21、1:15–1:39、2:21–2:39：挑高前厅、中央钟、深色柱、双楼梯、楼上窗、石地面。比例、配色根据多角度重建，尺寸为游戏规格而非实测。
- 约 0:27–1:03、1:57–2:09：红金观众厅、两层包厢、主过道、吊灯、镜框舞台、蓝色布景。
- 约 1:09、1:45：上层走廊与绿色休息室的入口外观；房间间的坐标、墙后通道、舞台侧翼和看不到的外墙均为推断，不表示原作准确布局。
- C7_OperaHouse.blend：编辑源文件，按前厅、观众厅、舞台、后场分层；灯光与四个预览机位另层。
- C7_OperaHouse_Unity.fbx：米制可见网格，材质名保留；在 Unity 分配项目 URP 材质。预览灯与相机不随 FBX 导出。
- C7_OperaHouse_WalkProxies.fbx：仅主要楼板和楼梯斜坡代理。可用作 MeshCollider 起点；不是全碰撞，未加入门洞玩法、NavMesh 或谜题。
- 参考架构分析为视觉取证：分镜→有证据的建筑特征→对不可见段做标记。没有用 REA 二进制分析工具伪装提取网格。原帖视频作为参考保留在 Unity Assets 之外。
- 一键重建：Blender -b --factory-startup --python-exit-code 1 -P opera_house_rebuild.py -- /absolute/path/to/output --render

