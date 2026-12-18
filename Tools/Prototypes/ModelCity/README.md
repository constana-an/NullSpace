# 《方寸之间》 · P2I「同一间 R09」

这是 Unity 6000.3.28f1 上的**独立原型**（0.45.0）。Q01–Q10 和工作台外的尾声可以连续试玩，不接入 Null Space 的 URP 战役、不共用战役存档。请用 Unity Hub 打开本目录，而不是把 Built-in Render Pipeline 的素材拖进战役工程。

## 重建与试玩（macOS）

从仓库根目录取得两个 Git LFS 地图文件；已有实际 FBX 时可略过这一步：

```bash
git lfs pull --include='Tools/Prototypes/ModelCity/**' --exclude=''
cd Tools/Prototypes/ModelCity
./rebuild-mac.sh
./verify-mac.sh
```

构建按已验收的顺序生成两场正式试玩场景及中间素材，输出到 `Build/The Model City P2 One Room R09.app`。双击应用，或在 Unity 打开生成的 `Assets/ModelCityP0/ModelCity_P0.unity` 从起点试玩。WASD 移动，方向键或鼠标转视角，E 互动，R 恢复。验证用的是 `qa/` 下的独立新档，不会访问个人存档。

提交的是展开关卡所需的编辑器脚本、运行时逻辑、原始地图、确定版窗玻璃纹理、着色器及独立工程配置。生成场景、关卡生成的材质和网格、缓存、本地验证产物、媒体及试玩包不入库。保留 P0N 的验收记录作历史对照，当前版本见 [P2I 验收](Docs/P2I_Verification.md)。

## 美术现状

可玩的进度包括白天开场、屋顶升起、铅笔跨谷、亚克力展厅、人工太阳、北馆采光井、折纸成室、R09 三个尺度共用的定位键，以及从真实红门离开工作间的尾声。R09 还需要改善长墙与远端红门的空间构图；这是实机可玩的电影级目标样段，不是已达到电影级的整章终验，也未做真人盲测。
