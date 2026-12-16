# NULL SPACE

正式工程在 `~/Dev/NullSpace` 及其独立工作树。不要在 iCloud 旧副本开发或构建。先确认本轮目标、工作树、已有改动和最近有效的验收证据。按任务查[具体做法和样例](Documentation/Handoff/TaskTemplates.md)，不用重读整套交接。

## 改哪里

- 当前可玩范围查 [Chapters.json](Assets/_Project/Resources/Chapters.json)、对应关卡、代码和测试。设计查本章已确认的契约及修订，再查 [GDD v1.1](Documentation/GDD/GDD_v1.1_amendments.md) 和 v1.0。旧交接里的进度、路径与批准仅限原任务。发现实现与设计不符时保留差异和依据。
- Unity 6000.3.28f1，Mono，URP 手写 HLSL + Render Graph，Input System，自研 Kinematic Motor，UI Toolkit。界面文案用 `UiText` 和 `Resources/UiStrings.json`，中英都看。
- 修改关卡先找生成源。脚本生成的 JSON 改上游脚本，其余改 `Assets/_Project/Data/Levels/` 或对应 ScriptableObject。重新生成，不手改 .unity / .prefab。生成场景不入库，`PF_Player.prefab` 仍跟踪。
- `LevelSceneGenerator` 编排，`LevelGameplayBuilder` 管碰撞和玩法，`ILevelStyle` 管表现。同名 `BoxSpec` 渲染件不加碰撞体。保留 Socket、视线和通路。ROTATE 只转壳，玩家支持六轴 Up，标准门洞为 2.2 m 正方形，CONNECT 原子替换。详见[工程约定](Documentation/Architecture/Engineering.md)。

## 怎样算通过

- 游戏改动先复现，再沿同一存档、输入和路线复验，覆盖相邻行为、失败恢复及 Reset。保护玩家存档。按[测试分级](Documentation/Testing/Verification.md)跑 `Tools/verify.sh auto`，核实本轮实际执行的用例和日志。零用例或未命中目标均不能报通过。纯文档核对路径、命令和事实。
- 修复时把原故障留成会失败的项目测试。按[回归清单](Tools/regressions.json)登记触发文件、复现路线和必跑用例。自动选测会核对本轮 XML。命中清单外的文件时按[验证手册](Documentation/Testing/Verification.md)指定案例。画面和手感另看实机。
- 交一关或一章前覆盖该章慢档，里程碑跑 `SOLVER=1 Tools/verify.sh full`、实际构建和包内 `-autoplay`。画面看实际机位，音视频要回放。交付附可复验入口、结果与缺口，区分自动测试、目标机实测和真人试玩。
- 美术按[资产流程](Documentation/ArtBible/Blender_Asset_Pipeline.md)核对授权、灰盒批准、资产 QA、碰撞指纹、实景对照和烘焙。Blender 用沙箱外的 `/Applications/Blender.app/Contents/MacOS/Blender`，有沙箱先申请提权。无法取得权限就停止并报告“Blender 没跑成”。禁止用内置 Python 或自行解析 FBX 替代。
- 可直接下载明示允许商用和修改的素材。优先 CC0，CC-BY 须署名。拒用来源不明或从游戏、影视提取的资产。下载时在[许可表](Documentation/ThirdPartyLicenses/README.md)登记来源 URL、作者、许可、SHA-256、修改和用途。

## 共用工程

只改分配的范围。仅在用户要求时开子代理，并行开发用独立工作树。登录、接受许可、重大取舍和删除测试交用户决定。`verify.sh` 与 `publish_itch.sh` 共用 `Logs/.verify.lock`，直接调用 Unity 批处理需先独占同一把锁，结束后只释放自己的锁。

本地提交逐个指定本次文件，核对暂存差异后立即提交，不夹带其他会话的改动。推送或发布须用户明确授权。
