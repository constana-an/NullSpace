# 《方寸之间》 · P0N「白天进城」

这是 0.16.0 的**独立 Unity 原型**，不是已接入战役的章节。Unity Hub 请打开本目录，不要把这组 Built-in Render Pipeline 的美术和 CharacterController 拖入 Null Space 的 URP 战役工程。主项目的场景清单、输入、存档都不受影响。

## 用代码重建并验收

Unity 6000.3.28f1，macOS，先从仓库取得两个 Git LFS 地图文件（`git lfs pull --include='Tools/Prototypes/ModelCity/**' --exclude=''`，若本地已有，无须拉取）。从终端在本目录调用：

```bash
UNITY=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
mkdir -p qa
"$UNITY" -batchmode -quit -job-worker-count 2 -projectPath "$PWD" \
  -executeMethod ModelCityP0Build.Run -hero-look -street-look -capture-p0 \
  -review-finale -review-joinery -review-blind -finale-stills -make-mac \
  -logFile "$PWD/qa/Build.log"
```

这条命令生成本目录的 `Assets/ModelCityP0/ModelCity_P0.unity`、材质、网格和 `Build/The Model City P0N.app`。用 Unity 打开生成场景也可试玩。省去 `-finale-stills` 则额外输出程序控制器回放逐帧图。WASD 移动，方向键或鼠标转视角，E 互动，R 恢复；按 2 可不留匿名本地记录，不传网。

源文件包括两个工作比例的原 FBX、常规角色与关卡脚本、手写着色器、Unity 设置。过去迭代的生成场景、缓存、构建包、媒体和本地试玩记录不进 Git。若使用这个仓库工作树而不是编译副本，按根目录 AGENTS 的约定先取得本项目的批处理锁。验证照 [P0N 验收](Docs/P0N_Verification.md)。

## 画面验收

桥上是红门和模型屋脊，穿过实物折檐以后，看到日光下有进深的工作间，不再直接看到巨大抽屉。P0M 的原路线、北侧层板和 1:50 夹具不变。正常走动改善了画面的层次，远处主景仍不足以压过楼梯和塔架，未标为电影级终验。
