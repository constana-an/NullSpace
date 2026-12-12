# V12 复测手册

[回到计划](README.md) · [分工和提示词](PROMPTS.md) · [当前状态](STATUS.md)

下列示例适用于当前 Mac 的 zsh，均从实际工程根目录执行。各节按需运行。命令中会启动窗口或写入工作区，先核对路径和权限。基线已在本机存在，本手册不依赖上个会话的临时目录或脚本。

## A　开工前检查

```zsh
cd "$HOME/Dev/NullSpace" || exit 1
pwd -P
git rev-parse --show-toplevel
git status --short --branch
git rev-parse HEAD
df -h .
cat ProjectSettings/ProjectVersion.txt
cat Builds/Visual11/version.txt
shasum -a 256 -c Documentation/Handoff/Visual12/V11.3.sha256
test -x 'Builds/Visual11/NullSpace.app/Contents/MacOS/NULL SPACE'
ls -l 'Builds/Visual11/Review/NullSpace-V11.html'
```

- **仓库现状**　V11.3 对应本地 `main` 的提交 `2087afa9`，没有同名 Git 标签。用 `git merge-base --is-ancestor 2087afa9 HEAD` 确认当前分支包含该提交。若本机以外的副本找不到它，先核对副本来源和同步状态。`V11.3.sha256` 只覆盖关键来源、测试和工具。哈希不同先查差异，可能是后续有效工作，禁止用旧文件覆盖。
- **路径**　不要回到同步盘下同名旧项目。`Builds`、`Logs`、部分场景和生成物受忽略规则影响。新工作树不会自动带上当前未提交改动。先在同一份工作区只读确认所有权，再决定隔离方式。若使用副本，保留当前工程的 `Assets`、`Packages`、`ProjectSettings`、`Tools`、`LocalFonts`、相关文档及未跟踪源文件，再核对散列。没有 Git 元数据的普通副本不适合运行依赖 Git 的自动影响分析。若使用 Git worktree，按桌面工作区规则创建和关联，再显式带入并核对所需改动。
- **空间和并发**　交接时约剩 11 GiB。开工时重查。优先单份编译、单路录制，先用 `SHARDS=1`。同一工程同一时间只允许一个 Unity 实例占用。发现锁先确认归属，别删锁或结束用户的进程。原始帧和缓存按轮次隔离。不得清理用户既有存档、旧包和不明来源目录。
- **工具**　先读 [CLAUDE.md](../../../CLAUDE.md)，核对 [GDD 修订](../../GDD/GDD_v1.1_amendments.md)、[美术管线](../../ArtBible/Blender_Asset_Pipeline.md)、[剧院房间契约](../../Architecture/C7_Opera_Compiled_Contract.md)和 [V11 报告](../../Testing/Visual11.md)。Unity 6000.3.28f1，URP，手写 HLSL，UI Toolkit，Mono。当前 V11 的临时打包和统计脚本不视为仓库工具。重建时可从 `Tools/Round8/package.py` 和 V11 的八个启动器读出已验证的参数，修改为独立 V12 存档目录。
- **保护现场**　保存启动时的 `git status`、本次要碰的文件副本、SHA-256 和生成前后的差异。跟踪新增文件及 `.meta`。不要使用全量暂存、重置、清理、跨分支覆盖。多人协作只回传自己负责的差异。若用户另有指令，以其指定的工作流和权限为准。
- **用户的工作约定**　写中文产品文案和文档前先读 `/Users/shijiean/.codex/skills/shuorenhua/SKILL.md`，交付前再按该技能审稿。如需 Blender，在 macOS 沙箱外运行 `/Applications/Blender.app/Contents/MacOS/Blender`。若既无法提权又无完整权限，停止这项操作，写明“Blender 没跑成”。不能改用内置 Python 或自行解析 FBX 充当验证。

## B　从同一份代码构建

编辑器关闭后，从实际开发副本执行。每个候选使用不同标签。下例为首次内部测试包，成功后检查输出日志和签名。不要让另一个任务同步改脚本、导入资源或重建场景。

```zsh
set -eu
unity_editor="/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity"
tag="v12.0.1"
dest="Builds/Visual12/$tag"
test -x "$unity_editor"
test -f ProjectSettings/ProjectVersion.txt
test ! -e Temp/UnityLockfile
test ! -e "$dest"
mkdir -p "$dest" Logs
"$unity_editor" -batchmode -quit -projectPath "$PWD" \
  -executeMethod NullSpace.EditorTools.BuildScript.BuildMacOS \
  -buildVersion "$tag" -buildOutput "$dest/NullSpace.app" \
  -logFile "$PWD/Logs/build-$tag.log"
grep -F '[BuildScript] Succeeded' "Logs/build-$tag.log"
test "$(cat "$dest/version.txt")" = "$tag"
test -x "$dest/NullSpace.app/Contents/MacOS/NULL SPACE"
codesign --verify --deep --strict "$dest/NullSpace.app"
```

`BuildScript` 会先执行 `BuildSceneGuard.GenerateAndCheck`。美术层通过生成器和运行时呈现控制，禁止手改 `.unity` 或 `.prefab`。若涉及可走区域附近的美术，在改动前后各运行一次 `NullSpace.EditorTools.LevelSceneFingerprint.GenerateAndDumpBatch`，传入不同的 `-fingerprintOut` 目录。检查文件非空、场景集合完整，再逐场景比较 `Collision` 行和门框、Socket。正式水庭副本和运行时添加的对象另查碰撞、层级、烘焙引用，不能仅凭生成器指纹判定。

## C　运行独立游戏包

在同一个 zsh 会话内先执行本节，再执行 D 或 E。重开终端时重新执行本节，记下新的 `out`。基线用 `A`，候选用 `B`，后者路径对应 B 节示例。若只跑基线，暂不需要候选包。

```zsh
set -eu
test -f Tools/BuildTour/detail-motion.py
A="$PWD/Builds/Visual11/NullSpace.app/Contents/MacOS/NULL SPACE"
B="$PWD/Builds/Visual12/v12.0.1/NullSpace.app/Contents/MacOS/NULL SPACE"
out="$(mktemp -d /private/tmp/nullspace-v12.XXXXXXXX)"
echo "$out"
ns12_tour() {
  local player="$1" dir="$2" level="$3" mode="$4"
  shift 4
  test -x "$player" || return 1
  test ! -e "$dir" || return 1
  mkdir -p "$dir/profile" || return 1
  "$player" -operaCandidateProfile "$dir/profile" -level "$level" \
    -tour "$mode" -tourOut "$dir" -screen-fullscreen 0 \
    -screen-width 1920 -screen-height 1080 -frametimes \
    -logFile "$dir/run.log" "$@" >"$dir/console.txt" 2>&1 || return 1
  grep -Fq '[Tour] PASS' "$dir/run.log" || return 1
  grep -Fq '[Tour] start 1920x1080 vSync=1' "$dir/run.log" || return 1
  if grep -E 'reason=paused|focus=False|focus=lost|\[Tour\] FAIL|^Shader error|^ERROR:|^[A-Za-z.]+Exception:' "$dir/run.log"; then
    echo "Discard this sample and rerun in a fresh folder: $dir" >&2
    return 1
  fi
  echo "Checked $dir"
}
```

自动路线有独立存档，但显示、语言、声音等偏好仍可能跨进程保持。先确认两版相同。检查覆盖层、暂停画面、测试目标与版本，脚本通过仅表示已完成基础检查。每次失效都换新目录保留原日志。

## D　不录屏的性能实验

先把未修改基线的首次运行单列出来。每行是一个可独立复用的示例，不要把所有行混成同一组。D 节不能带 `-record`、固定录制帧率或录屏软件。关掉后台构建，保持显示器唤醒和窗口焦点。

```zsh
ns12_tour "$A" "$out/A/transition-01" Level_C5_Monument transition
ns12_tour "$A" "$out/A/opera-01" Level_C7_Opera opera -tourInput straight
ns12_tour "$A" "$out/A/mirror-01" Level_C4_School shots \
  -tourShots "$PWD/Tools/BuildTour/c4_mirror.json"
python3 Tools/BuildTour/hall-benchmark.py > "$out/bench.json"
ns12_tour "$A" "$out/A/hall-01" Level_C1M_02_ShedHall shots \
  -tourShots "$out/bench.json" -aa smaa-high
```

单独做诊断。`-nothroughview` 和 `-noplanarmirror` 只用于隔离成本，关闭效果的结果不计入候选版通过数据。

```zsh
ns12_tour "$A" "$out/diagnostic/door-off-01" Level_C5_Monument transition -nothroughview
ns12_tour "$A" "$out/diagnostic/angle-01" Level_C7_Opera opera -tourInput angle
ns12_tour "$A" "$out/diagnostic/hold-01" Level_C7_Opera opera -tourInput stop
```

候选包生成后两版使用相同参数。建议每个性能场景每版至少一轮首次观察和五轮复跑，交替先后，记录运行顺序和进程启动次数。首次观察说明此前是否启动过相同包或跑过相关场景。重开进程和新建存档不能清空系统、驱动与渲染缓存，不把它们叫作完全冷启动。不要删系统缓存来制造差异。单独报告首次值、复跑中位数、最差值和每次原始值。

| 要比较的内容 | 从日志读什么 | 不能混用的指标 |
| --- | --- | --- |
| 切章 | `[Tour] transition … firstFrameMs`、`phase=advance`、`[FrameTimes] unload/handoff/firstCamera`、`[HandoffAudio]` | 点击到首帧、恢复移动、最长单帧是三件事。用 `[LevelFlow] Loading Level_C6_SnowInn` 分段，再找 `through=initial` |
| 过门 | `[Passage] sceneMs` 所在的 route 行、`inputMs`，以及 `phase=crossing/street/court` | `crossing` 比门后落地时刻覆盖更长。耗时按阶段列出，不能只报全程平均 |
| 镜面 | `mirror_face`、`mirror_away`、`mirror_face2` 三段，每段约 8 秒 | 分清反射相机提交时间和真正的 GPU 耗时 |
| 大厅 | `[FrameTimes] segment=Room_HALL` 的帧数、均值、P95、P99、最大值、`over33` | `ALL` 混入入场过程。`over33` 按探针定义统计 |
| 长帧 | `spike` 的帧号、所在房间、时间与相邻事件 | 录像里的帧时含图片写盘。与不录屏数据分表 |

V11 的 [timing.csv](../../../Builds/Visual11/Review/timing.csv) 可作表头参考。每条新记录另加完整构建号、运行顺序、是否首次、开关、路线哈希、有效性、无效原因和日志相对路径。若 `gpuMs` 一直为 0，写“没有有效 GPU 计时”。

## E　固定步长画面与运动检查

在 C 节定义的会话内运行，每条路线用独立目录。`py` 需要 NumPy 和 OpenCV。若当前 Python 缺依赖，先查本机已有环境。V11 使用的解释器为 `~/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3`。

```zsh
py=python3
if ! "$py" -c 'import cv2, numpy' 2>/dev/null; then
  py="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
fi
"$py" -c 'import cv2, numpy'
ns12_motion() {
  local player="$1" group="$2" route level
  mkdir -p "$group"
  for route in sky glass glaze; do
    case "$route" in
      sky) level=Level_C1M_02_ShedHall ;;
      glass) level=Level_C4_School ;;
      glaze) level=Level_C6_SnowInn ;;
    esac
    "$py" Tools/BuildTour/detail-motion.py "$route" > "$group/$route.json"
    ns12_tour "$player" "$group/$route" "$level" shots \
      -tourShots "$group/$route.json" -aa smaa-high -recordClean \
      -record "$group/$route/movie" -recordFps 30 -recordQuality 98
  done
  "$py" Tools/BuildTour/measure-detail.py "$group/glass" "$group/glaze" "$group/sky" > "$group/detail.csv"
  "$py" Tools/BuildTour/measure-detail.py --glare "$group/glass" > "$group/glare.csv"
}
ns12_motion "$A" "$out/A-motion-01"
```

候选用 `ns12_motion "$B" "$out/B-motion-01"`。改动涉及的路线建议各做三次。仅定位冰面时可把循环收窄到 `glaze`，同时把分析命令改为只读 `glaze`，跳过 `--glare`。加 `-noplanarmirror` 的测试必须另存。`detail-motion.py taps` 用来补查开水和关水，确认日志出现 `[Props] tap on` 和 `tap off`。

```zsh
d="$out/A-seam-01"
ns12_tour "$A" "$d" Level_C1M_02_ShedHall shots \
  -tourShots "$PWD/Tools/BuildTour/hall-motion.json" -aa smaa-high \
  -record "$d/movie" -recordFps 24 -recordQuality 99
"$py" Tools/BuildTour/measure-seam.py --check "$d" > "$d/seam.csv"
"$py" Tools/BuildTour/measure-seam.py --walk "$d" > "$d/walk.csv"
d="$out/A-opera-film-01"
ns12_tour "$A" "$d" Level_C7_Opera opera -tourInput trailer -tourPhotos \
  -recordClean -record "$d/movie" -recordFps 24 -recordQuality 94
```

- 慢转固定 1920 × 1080、垂直视野 75°、SMAA 高，每帧 0.06°。起止 PNG 和 JPEG 帧号要连续。每条路线取 90 帧、89 对相邻帧和 88 组三帧。`isolated_20_rate` 是中间像素比前后都亮或都暗超过 20 级的比例，原始小数乘 100 后才是百分数。`over_30_rate` 是相邻帧绝对差超过 30 级的比例。以独立轮次为样本，别把像素数当成样本量。
- 录像压缩、真实反射和光照变化都能造成残差。帧号按慢转起点对齐，另看实际纹理。镜框和水管的高亮阈值为 245。每次构图或视野有变化，确认原采样框仍覆盖目标。若改分析法，保留旧口径并给 A、B 都重算。
- 大厅 `--check` 的代码容许少量跳变，V11 历史成绩更严格。退化时逐帧检查该列是否出现贯穿亮线。平移路线不要直接套用纯转头重投影。

## F　自动化测试和里程碑

先核对 `Tools/verify.sh` 及项目说明。以下为不同阶段的可选入口，按任务范围选用。执行前检查本机写入权限、磁盘和 Unity 锁。测试分支只要有零项、未解释的跳过、范围跑错或失败，都要检查 XML 后再报告。

```zsh
python3 Tools/art_check.py
SHARDS=1 Tools/verify.sh auto
```

针对性 PlayMode 使用项目脚本的正则过滤，以下示例覆盖重点风险。在正则里追加新增测试，避免漏跑。按需要另跑 EditMode，确认 `ExteriorArtTests`、`SchoolDressingTests`、`AudioFixesTests`、`OperaStyleTests`、`ThroughViewFaceMaskTests` 和新增断言。

```zsh
SHARDS=1 EXHAUSTIVE='OperaStreetPassageTests|ParadoxSanctuaryPlayTests|SandboxSnowInnIcePlayTests' \
  FILTER='^NullSpace\.Tests\.PlayMode\.(LevelC1M02PlayTests|LevelC4MirrorPlayTests|SchoolPropsPlayTests|LevelC4SchoolThroughViewPlayTests|SandboxSnowInnIcePlayTests|SandboxSnowInnWaterPlayTests|OperaStreetPassageTests|ParadoxSanctuaryPlayTests|SettingsDisplayPlayTests)\.' \
  Tools/verify.sh play-only
```

交付里程碑按仓库要求跑 `SHARDS=1 SOLVER=1 Tools/verify.sh full`、正式构建和构建内 `-autoplay`。先核对 `AutoplaySession` 对应的关卡范围和日志，使用独立存档、独立的绝对日志路径，必要时保持屏幕唤醒。自动通关不能代替本轮画面、C7 过门和真实输入检查。耗时可能以小时计。耗时长时保留进程、日志和恢复方法。确实无法完成的检查明确列为未验证，不能写成已通过。

**验收时回填**　版本号、输出位置、测试通过/失败/跳过数、实际有效样本数、受影响的画质档和平台、首轮与复跑的差异、已知问题、下一条可执行命令。V11 的 4,674 项编辑器、156 项运行测试和 13 项学校复测属于不同批次，存在重复覆盖，不能相加当作 V12 全套测试数。

## G　从哪个文件开始查

下表的路径都从 `Assets/_Project/` 算起。先看调用关系，再决定要改哪些文件。文件名只提供线索，实际瓶颈要靠采样确认。

| 步骤 | 先打开 | 要核对的事情 |
| --- | --- | --- |
| 00–01 | `Scripts/UI/GameMenuView.cs`、`Scripts/Core/LevelFlow.cs`、`Scripts/Rendering/FrameTimeProbe.cs` | 切章请求、场景激活、玩家可操作的时刻各由谁记录 |
| 01 | `Scripts/Rendering/MembraneThroughView.cs` | 哪扇门最先捕获，哪部分已经分帧，何时把完整结果交给玩家看 |
| 02 | `Scripts/Puzzles/LevelFlowDirector.cs`、`Scripts/Puzzles/BuildTourOpera.cs` | 两次通过 113 的去向，自动演示与实际流程有什么区别 |
| 02、04 | `Scripts/Playtests/ParadoxStreetArrival.cs`、`Scripts/Playtests/OperaStreetLight.cs`、`Resources/SHD_OperaMasonry.shader` | 什么时机调整落点、放置灯光、替换石材和首次渲染 |
| 03 | `Art/Shaders/SHD_SnowInn_Ice.shader`、`Scripts/Editor/SnowInnLevelStyle.cs`、`Scripts/Rendering/PlanarMirror.cs` | 逐项区分冰面细节、几何边界和倒影变化。先定位再改 |
| 04 | `Scripts/Editor/ParadoxCampaignScene.cs`、`Scripts/Editor/ParadoxWalkTestBuilder.cs` | 正式包和测试场景各自使用哪个生成入口 |
| 05–06 | `Scripts/Editor/ArtVista.cs`、`Scripts/Editor/FirstLight.cs` | 天际线轮廓、光照和前景如何影响开场路径及回望 |

若要单独观察锁帧以外的性能余量，可在独立诊断中使用 `-novsync`。它会同时解除垂直同步和帧率上限。把这类结果单列，不能混入 C、D 节的常规样本。
