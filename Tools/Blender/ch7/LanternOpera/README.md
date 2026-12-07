# 第七章 · 灯厅歌剧院

Unity 场景是 `Assets/_Project/Scenes/Level_C7_LanternOpera.unity`。打开后按 Play，可用项目现有的第一人称控制器从门厅探索。剧院也可以通过 `Assets/_Project/Art/Chapter7/LanternOpera/PF_C7_LanternOpera.prefab` 放入其他场景。

深夜剧院从街侧门厅进入挑高前厅，前厅的两道楼梯通往一层看台，看台末端的楼梯通往上层。观众厅两侧可上舞台，舞台两翼通往后台横廊、化妆间和道具间。

- `C7_LanternOpera.blend` 包含分区网格、打包贴图、灯光和预览机位。碰撞体在独立集合中。
- 石材使用项目第五章的灰缝石墙与磨面石材贴图。木作和后台道具参照第六章的木纹、层板和五金细节。黄铜拉丝和织物贴图为第七章生成。
- 原视频提供空间类型参考。平面、高差、立面、装饰和后台动线按 Null Space 的项目需求设计。
- 当前场景用于地图检视。章节入口、解谜机制和完成条件留待关卡设计。

如需从脚本重建，在项目根目录运行以下命令，将输出目录换成一个本地空目录。

```sh
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
  -P Tools/Blender/ch7/LanternOpera/build_c7_opera.py -- /absolute/output/path
```

将两个 FBX、`SceneData.json` 和 `Textures/` 下的 PNG 放入 Unity 的 `LanternOpera` 资产目录，然后从菜单运行 `NULL SPACE > Levels > Build C7 Lantern Opera`。这条命令会重建场景、Prefab 和材质，并检查碰撞及各层通路。项目的 Git 规则将场景视为生成文件，其他检出可用这条命令生成场景。
