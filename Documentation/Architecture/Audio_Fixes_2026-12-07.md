# 任务单：音乐审阅后的修复（2026-12-07）

来源：lead 开的只读子代理对整个游戏音乐部分的审阅（基线 main，音乐最后一次提交 `0082750c`）。第 2、3 条 lead 已经对照代码核实；其余条目里标「可能」的，要先确认再修。

**谁做**：音乐线（`Scripts/Audio/**`、`Audio/**`、音频相关测试）。可以交给音乐会话，或者由 lead 开 subagent 执行。
**怎么交付**：按下面的顺序做，每完成一组就跑 `Tools/verify.sh auto`，全绿后本地提交（逐个 `git add` 明确路径，暂存后立刻提交）。不推送。最后把每条的结果写在本文件末尾的「完成记录」里：改了什么、测试名、没做的原因。

## 规则

- 在 `~/Dev/NullSpace` 工作；别的会话也在这个工作区里，只改本单涉及的文件。
- 不改玩法、关卡 JSON、生成器。Unity 进程查看规则见 CLAUDE.md「已知坑」：不要用 `pgrep -fl`，也不要 `pkill`。
- 每条修复都要有测试（EditMode 优先），或者写清楚为什么测不了。新测试单项 ≥ 20 s 要标 `[Exhaustive]`。
- 听感上的改动（淡出时长、收束段）在构建里实际听一遍，并在完成记录里说明听的是哪一关、哪个状态。

## P1：试玩里听得到的问题

### 1. 换区 / 换幕时现场合成铺底，导致卡帧（可能）
- **现象**：每条 16 s 立体声铺底在第一次需要时，才在主线程同步合成。按 EditMode 实测估算，第 1–3 章每条约 0.3 s，第 5 章每条约 0.6 s。合成发生在这几处：
  - 第 1–3 章第一次进可旋转房间，生成 Suspended 铺底：`ChamberMusicDirector.cs:193-198, 405-415`；
  - 第 4 章：`SchoolMusicDirector.cs:311, 456`；
  - 第 5 章：`MonumentMusicDirector.cs:254, 266, 938`，Bloom 在 945；
  - 第 6 章第一次换区或换幕：`SnowInnMusicDirector.cs:521, 1066`。
- **先确认**：在构建里（Development + Profiler，或 `-devtools` 的 F3 面板）走一次第 5 章换区，记下卡帧时长。
- **修法**（二选一，写明选了哪个和理由）：
  - (a) 关卡开始时分帧预合成：浮点运算放到 `Task`，只把 `AudioClip.Create` / `SetData` 放回主线程，每帧最多做一条；
  - (b) 离线把铺底烘成 WAV 放进 `Audio/`，Director 直接加载（要进许可登记：自有作品，生成脚本入库）。
- **验收**：换区 / 换幕那一帧的主线程音频开销 < 5 ms（构建里测）；首次进入关卡的加载时间不能明显变长（写出前后数字）。

### 2. `ChamberDecks.Crossfade` 被打断时音量跳变（已确认）
- **位置**：`ChamberEngine.cs:372-379`。交叉淡化做到一半再调用一次时，`m_Blend = 0f`：正在淡出的那层音量瞬间跳回 1，正在淡入的那层跳到 0。
- **触发**：在可旋转房间和普通房间之间、或在区域边界来回走。第 1–4 章和第 6 章都会触发；第 5 章用 `1-m_Blend` 承接，没有这个问题。
- **修法**：
  - 回到原来那一层时，用 `m_Blend = 1 - m_Blend` 承接；
  - 换成第三个 clip 时，从两层当前的权重开始淡，不能有一帧跳变。
  - 最好让第 5 章也改用共享的 `ChamberDecks`，去掉重复实现。
- **测试**（EditMode）：反复调用 `Crossfade` / `Tick`，断言 A、B 两层的音量在相邻两次 Tick 之间的变化不超过 `dt / crossfadeSeconds` 对应的量。要覆盖「回到原层」和「换第三个 clip」两种情况。

### 3. 实际发声数上限 32，没有优先级（已确认上限；超限是估算）
- **位置**：`ProjectSettings/AudioManager.asset` 里 `m_RealVoiceCount: 32`。全项目没有任何地方设置 `AudioSource.priority`。
- **估算**：第 6 章峰值可能超过 32（14 个音符声部、2 层铺底、动机、3 条环境循环、底噪 2 条、SFX 池 16、循环音效，再加章末 9 个声部）。
- **修法**：`m_RealVoiceCount` 改成 64。设置优先级：
  - 铺底和底噪 0–32（最高）；
  - 旋律音符 64–96；
  - 交互 SFX 128；
  - 远处 / 装饰性循环 160+。
- **先测**：在第 6 章峰值场景下（三幕高潮、章末）用 `AudioSettings` / Profiler 记录 playing voices 的峰值，写进完成记录。
- **注意**：`ProjectSettings` 属于共享运行时，改了会让 `auto` 跑 `play`，这是预期的。

### 4. 音乐层的 dt 不封顶（可能）
- **位置**：`GameClock.cs:22` 直接返回 `Time.unscaledDeltaTime`。场景加载帧或卡帧后的下一帧：
  - `AmbientDirector.cs:334` 的淡入一步跳满；
  - 各 Director 的 `TickQueue` 把积压的音符在同一帧一起放出。
- **修法**：只在音乐 / 环境声层把 dt 封顶为 0.1 s，例如加一个 `AudioClock.Delta`。不要改 `GameClock`，玩法也依赖它。
- **测试**：EditMode 喂一个 2 s 的 dt，断言淡入只前进 0.1 s 的量、同一 Tick 最多放出预定数量的音符。

### 5. Reset 时声部硬停
- **位置**：
  - `ChamberMusicDirector.cs:135`
  - `SchoolMusicDirector.cs:176`
  - `MonumentMusicDirector.cs:208`
  - `SnowInnMusicDirector.cs:354, 374`（第 6 章读档）
- **修法**：`StopAll` 改成 0.15 s 线性释放后再 Stop，和 PuzzleDirector 的 0.2 s 淡出对齐。读档和区域重置也走同一条路径。
- **测试**：PlayMode 或 EditMode 模拟：Reset 后 0.05 s 时声部音量 > 0，0.2 s 时 = 0 并已停止；Reset 之后不会把旧音符重新放出来。

### 6. 第 3 章章末没有收束音乐（已确认）
- **位置**：`ChapterOutroDirector.cs:140-141` 只为第 4、5 章的 staged shot 配了章末音乐。第 3 章 F3 俯瞰环绕时，室内乐只是被压到 0.14（`ChamberMusicDirector.cs:166-167`）。
- **修法**：给第 3 章做一段 6–10 s 的收束：
  - 用第 3 章自己的调式和乐器（钟琴 / 五声音阶），落在主和弦；
  - 在镜头开始上升时进入，和章节通关带对齐。
  - 第 1 章由 06 片尾接管（那里按设计只剩风声），不在本单范围；如果你觉得也需要，写进完成记录，由 lead 决定。
- **验收**：构建里 `-tour outro -level <第 3 章最后一关>` 听一遍，记录收束开始和结束的时刻。

## P2：测试和许可

### 7. 补测试
- `ChamberMusicDirector`：
  - 暂停（timeScale = 0、`GamePause`）时声部挂起，恢复后继续；
  - Music 音量为 0 时所有音乐声部静音（包括铺底和动机）；
  - Reset 后队列清空。
- 第 4、5、6 章 Director 至少各有一条「Music 音量 0 → 全静」的断言。
- 第 6 章雪声、温泉、蒸汽三条循环：设成静音后要在 0.3 s 内静下来。现在 `SnowInnMusicDirector.cs:940-1000` 是按 0.04–0.15/s 慢慢变的，要 1.7–2.5 s，需要改成「目标音量 × 设置音量」立即生效，缓变只作用于目标音量。

### 8. 许可登记补全（`Documentation/ThirdPartyLicenses/README.md`）
- VSCO 20 个文件补 SHA-256（README.md:13）。
- 取样对照表补上第 1–3 章新增 10 个采样（glock / marimba / flute / clarinet / pizz）的上游路径（README.md:26-39）。
- Kenney Impact 镜像那批和 Kenney RPG 补 SHA-256（README.md:11-12）。
- 只登记，不换素材。`art_check` 不管音频，自己逐个核对文件确实在 git 里。

## P3：小问题（时间够就做）

9. **每帧 GC**：
   - `AmbientDirector.cs:335` 每帧调 `GetActiveScene().name`，改成在场景加载事件里缓存；
   - `SnowInnMusicDirector.cs:561` 每帧 `RemoveWhere` lambda，改成缓存的委托或手写循环；
   - 有 `IReadOnlyCollection` foreach 装箱的地方，改成具体类型。
10. **暂停时底噪和风声继续响**，其他音乐都暂停：统一成暂停时把底噪和风压低到 ×0.4，不要完全停（暂停菜单里有一点空气感）。在 `S8C_Audio_Design.md` 里写一句规则。
11. **风声规律**：`AmbientDirector.cs:628-629` 的风是 8 s 循环、固定种子，阵风周期严格 4 s。改成：
    - 周期在 5–11 s 之间随机；
    - 阵风强度随机；
    - 循环加长到 ≥ 30 s，或者改成实时调制。
    目标是在 20 分钟的大关里听不出固定节拍。
12. **命名**：
    - `ChamberBed` 移到 `ChamberBed.cs`，`ChamberDecks` 移到 `ChamberDecks.cs`（类名 = 文件名）；
    - 共用的 `SoundId.MonumentPianoA3` 这类名字，如果改名牵涉太广，就在 SoundId 里加注释说明是共用的，不强制改。
13. **孤立数据**：`LevelAudioMoods.json` 里 11 行指向不在章节表里的关卡（`Level_C2_*`、`C1_B2_TheRelay`）。先确认这些关卡文件是否还存在、是否还被测试引用：
    - 关卡已删的，删掉对应行；
    - 关卡还在、只是不在章节表里的，保留并加注释。
    - 删之前在完成记录里列清单。
14. **范围外的音效**：`GreyboxPlatformPresenter.cs:49` 的平台嗡声固定 0.22，不受主音量和音效音量控制。改成走 `AudioBus` 的 SFX 音量。

## 不在本单范围

- 四个 Director 合并成基类：先修 bug。重复逻辑的清单（ResolveReferences、静止检测、暂停、开场动机、outro 压低、PadVoice ×2、HasChamberBank、样本参考频率 ×3）留作下一轮的重构依据；本单只在第 2 条顺手让第 5 章改用共享的 `ChamberDecks`。
- 新作曲、换乐器、调响度平衡。

## 完成记录

（执行者填写：条目编号 → 结果 / 提交 / 测试名 / 构建里听的位置 / 没做的原因）
