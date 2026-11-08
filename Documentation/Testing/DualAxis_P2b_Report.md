# Dual-axis runtime — P2b handoff

Implemented in the `NullSpace-codex` worktree on `ch3-p2b`. Changes are uncommitted. Unity was not launched; scenes, PlayMode tests and builds were not run.

## Files

Added, with `.meta` files for assets:

- `Assets/_Project/Data/Levels/Sandbox_DualAxis_01.json`: fixed A → dual-axis 8 m cube B → fixed C, two initial fixed connections, EXIT in C, SCAN/ROTATE enabled and CONNECT disabled.
- `Assets/_Project/Tests/EditMode/DualAxisRotationTests.cs`: 24-pose × six-door class table; direct placement versus world-axis transactions; 100 mixed turns, prediction, rollback and reset; selected-axis band and player/box overlap; passenger stasis; JSON initialTurns; exact legacy quarter-turn values; six-face cross paint and envelope; door/tray clipping; single-axis marking bytes/order; Fold doorway rejection and reclassification.
- `Assets/_Project/Tests/PlayMode/DualAxisPlayTests.cs`: generated-scene robot tests for V and gamepad D-pad down, binding-driven bilingual HUD, axis/landing lines, movement hygiene, X+ then Z+, selected-axis band rejection/recovery, reset, single-axis V ignore, a real MovableBody on both axes and the full intended sandbox route. Keyboard helpers issue one state event per frame.
- `Documentation/Levels/Sandbox_DualAxis_01_Solution.md`: poses, controls, route and one-axis shortcuts.
- `Documentation/Testing/DualAxis_P2b_Report.md`: this report.

Changed:

| File under `Assets/_Project/Scripts/` unless stated | Change |
|---|---|
| `Rooms/RoomShell.cs` | Serialized allowed axes and stable current/initial pose indices; dual-axis pose placement/reset from the fixed pivot; legacy single-axis placement and quarter-turn values retained; dual-axis quarter-turn getters return −1. |
| `Rooms/RoomRotationTransaction.cs` | Allowed-axis membership; selected-axis band check; canonical dual-axis target pose and root position. Existing inverse-delta player/passenger overlap and stasis paths now accept either axis. Public Begin/Check/Predict signatures are unchanged. |
| `Rooms/RoomRotationController.cs` | SelectedAxis, CycleAxis and AxisChanged; first-axis entry; per-axis direction validation and confirmation. |
| `Rooms/RoomRotationPreview.cs` | SetAxes; bright selected and faded other world-axis lines; selected-axis door/fixture landing outlines and arrows. |
| `Rooms/GreyboxRoomSolver.cs` | Dual-axis-only cross paint on all six faces, disjoint strip union clipped around doors/trays, four axis discs. The legacy marking body is unchanged. |
| `Player/PlayerInputController.cs` | Read RotateAxis only in preview; device scheme tracking for its binding label. |
| `UI/HUDController.cs` | Dual-axis preview shows the selected axis and switch binding; existing single-axis hint stays unchanged. |
| `Puzzles/PlaytestLog.cs` | Successful/rejected rotate events append axis and pose; rejected preview entry identifies the containing room when available. |
| `Assets/Settings/NullSpaceControls.inputactions` | RotateAxis: keyboard V and gamepad D-pad down. |
| `Assets/_Project/Resources/UiStrings.json` | One bilingual key, `rotate.axis`. |
| `Assets/ThirdParty/NotoSansSC/NullSpaceSansSC-Regular.ttf` | Rebuilt subset; the character corpus remains unchanged because the new Chinese characters were already covered. |

`RoomRotationMath` already implements world-axis deltas, inverse-delta overlap inputs and root-from-pivot placement; no signature or source change was needed there. Generation/reset already route through RoomShell.Configure/ResetPose, so no generator or PuzzleDirector changes were needed.

## Verification performed

- Standalone Roslyn compilation of **Runtime, Editor, the entire EditMode assembly and the entire PlayMode assembly: exit 0**. Used Unity 6000.3.28f1's bundled `NetCoreRuntime/dotnet`, `DotNetSdkRoslyn/csc.dll`, engine DLLs, the main repo's Bee response options and `~/Dev/NullSpace/Library/ScriptAssemblies` package DLLs. Editor/tests reference the newly compiled assemblies. Driver: `/private/tmp/p2b_compile.py`; output: `/private/tmp/nullspace-p2b-compile`.
- Existing `SpeedLinesView.cs:48` obsolete UI Toolkit property warning remains. The standalone source-generator invocation reports informational USG0001 for the omitted Unity additional file. No C# errors.
- **1,133 BoxSpecs across 47 fixed rooms in the 17 prior levels, including P2a's Fold sandbox, match HEAD bit-for-bit** in order, names, parts, centres, sizes, rotations, collision sizes and flags. Rotating-room execution requires Unity native quaternion calls and was not run in this harness. Driver: `/private/tmp/p2b_pure_checks.py`.
- Source comparison confirms that the pre-P2b single-axis AddRotationMarkings body remains byte-identical after the new dual-axis branch. The new EditMode fixture additionally checks the frozen empty X-cube marking bytes and legacy shell values when Unity runs it.
- Eight native-independent P2a EditMode cases still pass: six Fold panel orientations, non-Fold golden geometry and socket aim. The existing UI literal scan passes.
- An independent integral rotation model confirms all 144 entries in the new door-class table and the sandbox route `0 → 1 → 6`, including the one-axis shortcuts.
- `Tools/LevelSolver/check_level_json.py` accepts the new sandbox. It emits its generic “wing B should disable rotate” warning; this is a rotation sandbox. The compiled runtime's `LevelLayout.Validate` and JsonUtility import still need the lead's Unity run.
- Bilingual keys are unique/nonempty with matching placeholders; RotateAxis has the required keyboard/gamepad bindings. Font subset rebuild succeeded with `/private/tmp/nullspace-font/venv/bin/python Tools/subset_ui_font.py /private/tmp/NotoSansSC-wght.ttf`: **330 codepoints, 75,552 bytes**. Complete UI font coverage passes. System `python3` lacks fontTools; no dependency was installed.
- `git diff --check` passes with the LFS filter disabled for this read-only check. Normal git status/diff attempts to write the main repo's LFS temporary directory, which the sandbox disallows. Pre-existing LFS working-copy differences were left alone.

## Interpretations and audit

- Axes remain world/cell axes in every pose. Dual-axis animation interpolates from the current transform, while commit uses RoomPose's canonical rotation and recalculates the root from the fixed pivot. Pose reports the committed state during animation; rollback restores it.
- Preview entry retains the existing §1.5 validation for Axes[0]. After entry, selecting an invalid second axis keeps preview open, draws both axes without invalid landings, and gives the usual rejection feedback. The player can cycle back. If only the opposite direction is valid, axis cycling selects it; otherwise direction is retained. Each new preview starts at Axes[0].
- Cross paint is the union of three centre great-circle bands, producing two crossing strips per face. Paint does not overlap itself at the centre, clips the same door/tray cuts, and adds no colliders. Axis discs remain shell-attached paint for both authored axes. The preview lines show the fixed world axes.
- Single-axis placement, reset, prediction, preview widths/colours and marking operations retain their legacy computation. Scene fingerprints still need generation in Unity; raw scene serialization gains pose/axis metadata.
- Audited `QuarterTurns`, `.Axis`, `AxisWorld` and `initialQuarterTurns` across Scripts. Remaining autoplay quarter-turn assertions target named existing single-axis levels. ArtCapture's AxisWorld use targets its existing single-axis prototype shot. ArtArchitecture's Axis use only selects decorative trim and does not block dual-axis gameplay. ArtExteriorBuilding's Face.Axis is an unrelated mesh-coordinate index. These read-only files were left unchanged. This work does not extend the separate level solver or add a build autoplay for the sandbox.
- No existing level JSON, Chapters.json, Art assets, Rendering source or Blender source was changed by this task. No scenes or prefabs were edited. The existing P1 frozen types/names remain intact.

## Remaining work

1. **The sandbox demonstrates both axes but does not force both.** Under the frozen rules, X+ alone exposes a usable floor hatch, and Z+ alone makes the exit a low wall door. Door placement alone cannot prevent the one-axis floor-hatch route in this open cube. An additional puzzle constraint needs a design decision; none was invented here. This is an unmet part of scope item 7, not a claimed acceptance pass.
2. Lead: run `Tools/verify.sh play`, generate/compare the existing scene fingerprints, inspect greybox/HUD visuals, tune PlayMode timing as needed and check the sandbox in a playable build. The new tests have compiled but have not executed in Unity. No PlayMode, drift-physics or visual pass is claimed.

## Sandbox solution

Walk A_01 → B_01 and into B's centre. Q/R commits X+, pose **1**; Q/V/R commits Z+, pose **6**. B_02 is now a low east-wall door with centre `(4.125, 1.25, 0)` and a 0.15 m threshold. Walk through to C_01, then onto EXIT. Reset restores pose **0**, initial connections and the spawn in A. Full pose table and shortcut details are in the solution note.
