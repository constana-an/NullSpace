# V12-05 小屋天际线补丁复核（G3，Claude 接手）

分支 `v12/05-shed`（worktree `~/Dev/NullSpace-gpt05`），起点 `632911a2`。未启动 Unity / Blender。

## 改动文件

| 文件 | 来源 |
|---|---|
| `Assets/_Project/Scripts/Editor/ArtVista.cs` | 原补丁 + 本次一处小改（见下） |
| `Assets/_Project/Scripts/Editor/FirstLight.cs` | 原补丁，未改 |
| `Assets/_Project/Tests/EditMode/ExteriorArtTests.cs` | 原补丁，未改（新增 `ShedStreet_LandmarkStandsWest_AwayFromTheTransomSun`） |
| `Tools/BuildTour/v12_shed_views.json` | 原有机位文件（front / sky / west / home），一并提交 |
| `V12_REPORT.md` | 本报告 |

本次唯一代码改动：`ArtVista.ShedSkylineScheme` 可由环境变量 `NULLSPACE_SHED_SKYLINE=Spire|Cornices|Bridge` 覆盖（缺省 Spire，非法值回落 Spire）。理由：三套方案对比不用改代码；`GenerateCache` 已把 `NULLSPACE_*` 变量纳入指纹，切换会自动重新生成。

## 已跑的检查（事实）

1. **编译**：Unity 自带 Roslyn csc（`DotNetSdkRoslyn/csc.dll` + 自带 dotnet），引用主工作区 `Library/ScriptAssemblies`、`Managed/UnityEngine/*.dll`、Newtonsoft、OSXStandalone 扩展。`NullSpace.Editor`（115 个文件）**0 错误**；`NullSpace.Tests.EditMode` 对新编的 Editor 程序集编译 **0 错误**。补丁原样就能编过，没有需要修的编译错误。
2. **离线重放**（dotnet 控制台，加载真实 `UnityEngine.CoreModule`，从补丁里原样抽出 `FirstLight` 街道函数，复刻 `ArtVista.Build` 的近环随机序列）。校验：旧代码重放出 **4344** 顶点，与主工作区当前生成的 `MAT_Art_Opening_ShedStreet_Enamel.asset`（`m_VertexCount: 4344`）完全一致，重放可信。

| 方案 | 顶点（上限 8192） | 最高点 | 距院子正西 | 出生点看与门楣太阳的夹角 | 侵入 28 m 净空 |
|---|---|---|---|---|---|
| 旧 V11 | 4344 | (54.1, 49.1, 50.1) | — | — | 0 |
| **Spire（缺省）** | **3560** | (−66.1, 46.7, 0.9) | 0.8° | 83° | 0 |
| Cornices | 3696 | (−69.1, 47.2, 4.3) | 3.5° | 79° | 0 |
| Bridge | 4256 | 最高点仍是 1 号楼退台（测试对它 Ignore） | — | — | 0 |

   新测试 `ShedStreet_LandmarkStandsWest…` 在 Spire / Cornices 下按重放应通过（< 20°、> 60°）。
3. **几何**（`analyze.py` / `inter.py`，逐 quad / 逐盒）：
   - 共面：新增的共面对全部是"台阶顶面 / 下一级底面"这种被檐口盒包住的内部面，或廊桥端面埋在楼体内，和旧代码的 9 对同一模式；**没有外露的共面 z-fighting**。`SHD_FirstLight` 是 `Cull Off`，单面的冠饰两面可见。
   - 悬空：所有盒子都有下方支撑（尖塔 / 灯笼 / 檐口各级都埋入下层 3–6 cm）。
   - 穿插：楼梯核、机房、尖塔、金字塔与其他楼和旧天桥 **0 处相交**；Bridge 方案的廊桥只穿 5、6 号楼两端，灯笼在两楼空隙里。
   - 冠饰底座的条板插进尖塔顶帽，冠饰本身不悬空。
4. **约束核对**（读代码）：只有 `courtyard`（= `Level_C1M_02_ShedHall`）分支变化；`FirstLight` 街道函数只被这个分支调用；**没有新增或删除任何随机数调用**（塔的绘制从近环循环里挪到天桥之后，但它本来就不取随机数），所以中、远环和其他关卡的随机序列不变，也就不需要新种子。四个远景渲染器、地面、单材质槽（`PaintedSheet.Save` 一个材质）都保留；没有新 GameObject、灯或碰撞体。
5. **机位**：相机 FOV 是 75° 竖直。`west`（look −80 6）正对地标（方位差约 3°），尖塔顶仰角约 34°，在画面上缘内；`home`（(6.6, 3.4) yaw −104 pitch 6）地标偏 12°、仰角约 32°，在画面内。出生点正前方（北）的 3 号楼被判为"门楣背景楼"，画成安静的通高窄窗、平顶。

## 设计判断（判断，不是实测）

- **Spire 缺省是对的**：全环唯一的竖向细塔、也是最高点，顶上是小屋门楣半轮太阳的放大版，正西方向，回身（花园门出来 / `west`）时最容易认出；其余屋顶都压成"一个偏角机房"或平顶，对比成立。1080p 下塔身约 39 px 宽、冠饰约 85 px，不至于碎。
- Cornices：所有屋顶都错层，地标靠一个 30 m 高的四级台阶体突出，但"满屏错层"和 README"避免每栋楼都一样"相抵，地标不够独特。
- Bridge：廊桥在 11–21 m，低于相邻 35 m 的 5 号楼，只露出约 9 m 一段加 3.8 m 冠饰，转身时最难认。
- 明度分层：近环阴面去掉了窗格，只剩体量 + 一根楼梯核，向阳面窗间墙凸出 0.46 m，"近楼看窗间墙和阴面"成立；中、远环材质没动，远近分层依赖原有 `VistaMid/Far` 材质，需截图确认。
- 风险：Spire 冠饰亮色（中心光芒用 `Sun`）在 `home` 机位与北门楣太阳同屏（水平差约 11°、竖直差约 20°），门楣更大更近，应仍是主焦点；若截图里冠饰抢眼，把 `Crown` 的 `j == 3 ? Sun : tip` 换成 `tip` 即可。

## 主 agent 需要跑的命令（Editor 关闭，在 worktree 里）

```bash
cd ~/Dev/NullSpace-gpt05
# 1. 生成（第一次导入此 worktree 时先跑生成器）
t 1500 unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch -logFile Logs/generate.log
# 2. 证明其他关卡不变：在 main 与本分支各导出一次指纹后 diff，只应有 Level_C1M_02_ShedHall 的 Vista_Near 行变化
t 1500 unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut Logs/fp-shed -logFile Logs/fp.log
# 3. 测试
Tools/verify.sh auto      # 改了生成器 = 共享，会跑 EditMode（含 ExteriorArtTests）+ play
# 4. 三方案截图：构建后 -tour 用 Tools/BuildTour/v12_shed_views.json，-level Level_C1M_02_ShedHall；
#    换方案时设 NULLSPACE_SHED_SKYLINE=Cornices / Bridge 重新生成（Bridge 下新测试会 Ignore）
```

## 证据与撤销

- 重放工具与输出：`~/Dev/NullSpace/Builds/Visual12/Evidence/05-shed/review-g3/`（`harness_output.txt`、`build.sh`、`csc_check.sh`）。
- 撤销：`git -C ~/Dev/NullSpace-gpt05 revert <本分支提交>`，或直接不合并 `v12/05-shed`；只撤环境变量那处，把 `ShedSkylineScheme` 改回 `= ShedSkyline.Spire`。
