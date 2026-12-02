# 交接 2026-11-27 晚（主线 → 新会话）

先读 `CLAUDE.md` → `Handoff_2026-11-27_Main.md`（第 5 章夜线、美术合并、里程碑验收）→ 本文。用户中文交流；规矩不变（逐个路径提交、不 `git add -A`、不推送除非用户说「推送」、全量 PlayMode / 占屏前先问、给用户看的图必须是引擎内带光影的渲染）。

**用户要求省 token**：主线和美术线（会话 nullspace-76，工作区 `~/Dev/NullSpace-c5-monument-art`）上下文都太长。新会话只做规划和验收，具体工作交给 subagent；跨会话消息要短。

## 1. 现状（本地 main，未推送）

- 第 5 章风格 = `Boullee_v1`（美术已合进 main）。试玩包 `Builds/macOS/NullSpace.app` 是 `08b268d` 构建（含镜座修复、桥频闪修复、美术石座），**不含** §2 的删圆圈和 MirrorPost 修复（main `6b1b66b` 之后要重新打包）。
- 用户试玩反馈已修：镜子底座能穿过 → 玩法侧八角鼓座碰撞（`04f312f`）+ 美术石座（`c6ffa57`，合并 `08b268d`）；拼图桥两端频闪 → 桥板渲染器抬高 5 mm（`04f312f`）。
- 录像工具 `Puzzles/FrameRecorder`（`6b4a0ef`）：构建参数 `-record <dir> -recordFps 60`（**必须 60**，30 会触发 #55），窗口模式运行，ffmpeg 合成。已出两段视频 `Screenshots/c5_video/`：`Ch5_Monument_DayNight.mp4`（11:20，白天线到 D → 入夜 → 五星 → 夜结局）、`Ch5_Monument_DayEnding.mp4`（6:19，白天线到白天结局）。命令见 §4。

## 2. 删掉地上的拼图提示圆圈（用户 2026-11-27：让玩家自己找位置）

`AnamorphGameplayBuilder` 不再画站位标记（环 + 三角）；第一次提示改由"看到拼图线条"触发（`AnamorphSystem.AnyFigureInView`，HUD 调用改名）；`hint.figure` 文案改为「线条只在一处才会对上。找到那里站定别动：画会变成实物。」（无新字形）。提交 `d10b6a7`（EditMode 3771，冒烟 + LevelC5 127/127，拼图 / 镜子 / 影子 / Boullée 36/36）。H1 地上的黑色同心圆是美术地面花纹，没动（用户没说要删）。

## 3. 待办（按顺序）

1. MirrorPost 高出鼓座那段不画：**已合并**（美术 `e04db95` → main `6b1b66b`；还没重新打包）。**等美术线的提交号**：35 根投影石柱的模型（`SM_Ch5_Caster_*`，构建日志里每根都报 "greybox kept"，视频里的大白方块就是它们）+ E5 西门门框 `SM_Ch5_DoorFrame_110x110x15`。收到后在 main 上 `--no-ff` 合并（不改关卡 JSON，美术线会证明碰撞不变）。
2. **合并后**：`PLAY=LevelC5 Tools/verify.sh smoke` → Release 构建 → 构建内 `-autoplay`（整链）与 `-autoplay -night`（可以就用录像那次当夜线验收）→ 重录两段视频 → 告诉用户。
3. **大厅穹顶过场没接进第 5 章（用户特意要求过，2026-11-27 发现）**：`Rendering/BoulleeDomeReveal`（进大厅几米后自动抬头、穹顶环一圈圈合拢、短暂黑暗、人造星空逐颗亮起；一次存档只放一次）只在 `Sandbox_Boullee_02` 生效。构建日志只有 `Sandbox_Boullee_02: dome reveal over Room_H (11 rings)`。原因：`BoulleeLevelStyle` 只在编译房间的 manifest 有 `report.dome.rings` 时才装过场，第 5 章 H1（domeMoat 形）的编译结果没有 `DomeRing_*`，于是静默跳过（连警告都没有）。要做：美术线让 H1 的编译出穹顶环（含 `@Night` 版本的关系：H1 有昼夜两版，过场结束态 = 人造星空，要和昼夜切换对齐），装上过场；顺手让"有穹顶却没环"时报警告。这属于美术线，交给 nullspace-76 的 subagent；主线验收时用构建内 `-tour` 或录像确认。
4. **#55（低优先）**：固定 30 fps 时自动通关在 D1 螺旋井第一级掉下去（只影响机器人；真人掉下去正好到井底，无影响）。三种改法都没成，已回退，详见 `Issues.md` #55。
5. **#54**：全量 PlayMode 并行时第 4 章道具声音断言偶发失败，单跑全过。
6. **推送**：main 比 origin 多约 60 个提交，等用户说「推送」。
7. 以后：E2/E3/E4/N4/W3（会缩放 / 旋转的房间）没有 Boullée 外观，编译器要加支持，另议。

## 4. 常用命令

```bash
# 构建内整链（无窗口）
"Builds/macOS/NullSpace.app/Contents/MacOS/NULL SPACE" -batchmode -nographics -autoplay -logFile $PWD/Logs/autoplay-chain.log
# 录夜线视频（含白天线前半）：窗口模式，后台
caffeinate -i -u open -W -g -n Builds/macOS/NullSpace.app --args -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 \
  -autoplay -night -record <frames_dir> -recordFps 60 -recordQuality 85 -logFile <dir>/player.log
# 录白天结局：把 -night 换成 -level Level_C5_Monument
ffmpeg -framerate 60 -i <frames_dir>/frame_%06d.jpg -c:v libx264 -crf 21 -pix_fmt yuv420p -movflags +faststart out.mp4
```

帧文件 1080p 约 105 KB/帧（夜线 4.3 GB），合成后删掉；磁盘余量约 35 GB。
