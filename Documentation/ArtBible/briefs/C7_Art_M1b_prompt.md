你在 NULL SPACE 继续做第七章歌剧院正式美术，这一轮是 M1b：把 M1 的三间样板房（Room_LOGE13、Room_LCORR1、Room_LOGE02）提到第 5 章的质量线。中文写文档和 HANDOFF。继续用 blender-agent-skills，重点参考 blender-lighting-lookdev、blender-texture-baking、blender-pbr-materials、blender-texturing、blender-asset-qa。

【工作位置】当前目录是 git worktree ../NullSpace-art-c7m1b，分支 art/c7-m1b，基于 main（已含 M1 的产物和 lead 对 ohash.py 的修改）。规则同 M1：不碰主工作区，不合并、不推送，逐个 git add 明确路径；git 写不进去时用 bundle 交付到 /private/tmp/art-c7-m1b.bundle。

【必读】Tools/Blender/ch7/opera/HANDOFF_M1.md、Documentation/Architecture/C7_Opera_Compiled_Contract.md、Documentation/ArtBible/Ch5_A4_Blender_Lookdev_Rules.md。
引擎内截图（lead 拍的，左为现状，右为第 5 章参照），先用图片工具逐张打开：
~/Dev/NullSpace/Screenshots/c7_m1/engine/*_compare.jpg（只读，不要改那个目录）。
Unity 着色器：Assets/_Project/Art/Shaders/SHD_C7_Compiled.shader（只读），Unity 端的漫反射 = 反照率 × Light.exr × exposure，镜面来自盒体反射探针。图集只存入射光，不要乘反照率。

【lead 对引擎内效果的评审（要逐条解决）】
1. 灯光太平：墙、顶、地一样亮，没有光池，也没有明暗层次。第 5 章的画面靠的是强对比：一束主光、暗的顶棚、亮的落点。剧院走廊和包厢要做到：壁灯在墙上打出扇形光晕，灯之间的墙暗下去；顶棚比墙暗一档；地毯中线比墙脚亮；包厢窗那一面要有从池座 / 舞台进来的冷色或暖色反光，背光那一侧压暗。在 Blender 里做曝光测试，把 manifest 的 exposure 定好，不要让 Unity 端靠曝光硬拉。
2. 木料糊：13 号的提示本台和滤片柜、02 号的护墙板，木纹大而糊，像低分辨率被拉伸。改用至少 2048 的木纹贴图（可以按 CLAUDE.md 外部素材规则下载 CC0 PBR 木材，登记许可），UV0 按实际尺寸约 1 m/重复设缩放，边角做倒角让光能挂上去。
3. 壁纸：02 号壁纸有一条明显的贴图接缝（左下那块比例不同），统一缩放和接缝；02 号壁纸的红偏饱和，往深酒红 / 暗金调，饱和度和明度都要低于门框红（Signal Red）。13 号那块墙纸太花，压低对比，让陈设和窗成为视觉重点。
4. 02 号窗外远景（Vista）里池座座椅是鲜红色，改成深酒红丝绒。
5. 13 号护墙板上一排木钉形状读不懂，要么做成真的挂衣钩 / 谱夹，要么去掉。
6. 每间房至少加一处「讲得出谁在这里做过什么」的小组合（§7.2b），比如弧廊的引座员小桌 + 节目单托盘 + 手电，包厢的观剧镜盒 + 叠好的披肩。不放任何文字。
7. 门洞周边留空、碰撞不变、红色只给可重连门：继续遵守。门框、门牌、窗框、门膜都是运行时生成，lead 在 Unity 端负责改它们的样式，你不要画。

【验收】
- 重编三间房，ohash 一致，四项自检（AssetQA、站立面、UV、预算）同 M1。
- Blender 内六个机位重渲，和 M1 的旧图、第 5 章参照图拼成三联（旧 | 新 | 参照），放 Screenshots/c7_m1b/blender/，自己逐张看。你判断还掉档就继续改，不要交。
- 交付 HANDOFF_M1b.md（放 Tools/Blender/ch7/opera/）：逐条写 1–7 怎么解决的，曝光值，下载素材的许可登记行。
- 硬性禁止同 M1。
