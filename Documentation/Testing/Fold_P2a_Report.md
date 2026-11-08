# FOLD runtime — P2a handoff

Implemented on `ch3-p2a` in `NullSpace-codex`. Changes are uncommitted. No Unity Editor, generation, PlayMode session, or build was run.

## Files added

All asset additions include `.meta` files.

- `Assets/_Project/Scripts/Rooms/SocketAim.cs`: shared doorway-plane aiming and occlusion, with a pure intersection helper.
- `Assets/_Project/Scripts/Rooms/FoldController.cs`: frozen selection API, occupancy checks, atomic graph commit, timed holds, animator interface/default, highlights and feedback.
- `Assets/_Project/Data/Levels/Sandbox_Fold_01.json`: three rooms, five Fold sockets, one initial fold, one crate, a high ledge, two discovery windows and EXIT.
- `Assets/_Project/Tests/EditMode/FoldGeometryTests.cs`: sandbox validation, six panel orientations, names, collision clearance, presentation contract/initial visibility, non-Fold baseline and aim mathematics.
- `Assets/_Project/Tests/PlayMode/FoldPlayTests.cs`: nine robot scenarios covering input selection/cycling/gaze, holds, movement hygiene, traversal and completion, same-room traversal, disjoint-pair eviction, crate/player occupancy rejection, locked FOLD, reset during animation, reduced motion and mode exclusion.
- `Documentation/Levels/Sandbox_Fold_01_Solution.md`: intended solution and occupancy demonstration.
- `Documentation/Testing/Fold_P2a_Report.md`: this handoff.

## Files changed

Paths below are relative to `Assets/_Project/Scripts/` unless stated otherwise.

| Area | Files | Change |
|---|---|---|
| Geometry and presentation | `Rooms/GreyboxRoomSolver.cs`, `Rooms/GreyboxRoomBuilder.cs`, `Rooms/IRoomPartRenderer.cs`, `Editor/LevelPresentationBuilder.cs` | Appended enum values; Fold-only cuts, full-thickness Ivory panels with dashed creases, flush visual Peach frames, authored visibility and materials. |
| Art compatibility | `Editor/ArtPartRenderer.cs` | Replaced the unknown-part exception with a plain wall-material box. Paper already falls back to this renderer; CompiledPaper delegates to Paper. Their existing parts retain their rendering paths. |
| Runtime | `Rooms/ConnectController.cs`, `Rooms/RoomGraphManager.cs`, `Rooms/DoorTraversalController.cs`, `Puzzles/ObjectTraversal.cs` | Shared aiming; Fold state/holds; synchronous closure and rearming; both body classes respect holds. |
| Input | `Player/PlayerInputController.cs`, `Assets/Settings/NullSpaceControls.inputactions` | F / right-stick press, ability lock, CONNECT/FOLD exclusion, modal input suspension and binding labels. |
| Generation/reset | `Editor/LevelGameplayBuilder.cs`, `Puzzles/PuzzleDirector.cs` | Conditional Fold object and references; copy abilities; cancel/reset holds; attempt fold count. |
| UI | `UI/HUDController.cs`, `UI/ScannerView.cs`, `Assets/_Project/Resources/UiStrings.json` | Mode prompts, toasts, Fold discovery hint, panel states, target list and active folds; 18 bilingual keys. |
| Logs/audio | `Puzzles/PlaytestLog.cs`, `Rooms/SpatialFeedbackAudio.cs` | Commit/rejection logs, completion fold count, procedural fold/unfold paper swishes. |
| Copy regression | `Assets/_Project/Tests/EditMode/NoHardcodedUiTextTests.cs` | Include FoldController in the existing literal scan. |
| Font | `Assets/ThirdParty/NotoSansSC/NullSpaceSansSC-Regular.ttf`, `Documentation/ThirdPartyLicenses/UI_Font_Corpus.txt` | Rebuilt subset and matching corpus. |

Existing level JSON, `Resources/Chapters.json`, `Art/**`, `Scripts/Rendering/**` and `Tools/Blender/**` were not edited. Pre-existing LFS binary differences in the worktree were left alone. Git's local `status.showUntrackedFiles` is `no`; use `git status --untracked-files=all` to include the additions in review.

## Verification performed

- Standalone Roslyn compilation: **Runtime, Editor, entire EditMode and entire PlayMode assemblies all exit 0**. Used Unity 6000.3.28f1's bundled `NetCoreRuntime/dotnet` and `DotNetSdkRoslyn/csc.dll`, the main repo's Bee response options, `Library/ScriptAssemblies` package DLLs and installed engine DLLs. Editor/tests reference the newly compiled Runtime/Editor assemblies. Output is under `/private/tmp/nullspace-p2a-compile`, not either repo's Library.
- Existing `SpeedLinesView.cs:48` obsolete UI Toolkit property warning remains. The standalone source-generator invocation also reports informational USG0001 about the omitted Unity additional file; no C# errors.
- Sandbox: **`LevelLayout.Validate` passes** using the compiled runtime with Newtonsoft field hydration in a console harness. `SolveBoxes` produces 60 / 58 / 28 BoxSpecs for A / B / C. Unity's `JsonUtility` import still needs the lead's generation check.
- Geometry regression: compiled the original HEAD solver alongside the current solver. **987 BoxSpecs across all 44 non-rotating rooms in the 16 existing levels match bit-for-bit**, including order, names, enum values, centers, sizes, rotations, collision sizes and collider flags. Rotating-room validation requires Unity native quaternion calls, so the standalone harness skips those rooms. Full scene fingerprints were not generated.
- Invoked **8 pure EditMode cases** outside Unity: six panel poses, the non-Fold golden baseline and SocketAim intersection checks. All pass. Invoked the existing UI literal scan, including FoldController: pass.
- Bilingual table: unique/nonempty keys and matching placeholder sets pass. Shipped TTF covers the complete Chinese table and printable ASCII.
- Font rebuild succeeded with the existing `/private/tmp/nullspace-font/venv/bin/python` and `/private/tmp/NotoSansSC-wght.ttf`: **330 codepoints, 75,552 bytes**. The default `python3` lacked fontTools; no new dependency was installed.
- `git diff --check` passes.

The temporary compile/check drivers are `/private/tmp/p2a_compile.py` and `/private/tmp/p2a_pure_checks.py`. They are not project additions. The lead still needs `Tools/verify.sh play`, full scene fingerprints, generated-scene inspection, PlayMode tuning and a playable build check. No Unity test pass or visual acceptance is claimed here.

## Contract interpretations

- Source/target selection freezes move/jump through `Suspend("fold_…")`. **Folding itself allows movement**, following frozen §1.3's explicit timing; other gameplay verbs are unavailable until it finishes.
- Holds are installed before `RoomGraph.Fold` raises events. The old pair's newly sealed ends become solid synchronously. New ends retain the sealed presentation for 0.5 seconds, or zero under ReducedMotion, and both player and object traversal gate on either end's hold. `Folded` reports the successful graph commit; mode exits after release.
- Only old endpoints that will actually become sealed are occupancy blockers. Reused endpoints remain open in the resulting graph, matching P1's `CheckFold` semantics. The overlap box uses current `DoorFrame` orientation and full wall thickness plus 0.05 m on every side, filtering to the player's capsule and `MovableBody` colliders.
- Fold openings cut exactly the 2.2 m aperture. `frameThickness` adds no structural frame or empty frame-width gap for Fold. The four frame bars sit inside the opening, are wall-thick and visual only. Panels and crease strips are decor too; the existing membrane collider provides the seal.
- CONNECT retains aiming at any socket so its existing fixed/non-reconfigurable rejection remains available. FOLD filters its source to Fold sockets and supports discovered same-room targets. A stationary gaze does not override keyboard/wheel target cycling.
- Folding cannot be cancelled with Back/Exit. Reset or disabling the controller can clear its hold; snapshot restoration additionally clears every manager hold. The default animator is a no-op; art can replace it through `Animator`.
- The frozen rejection enum has no separate “outside room” or “no targets” members. Those selection failures use `UnknownSocket` and `NotDiscovered`, respectively, with localized guidance. No enum additions were made.
- The ledge is 1.5 m high, under a panel whose sill is 1.6 m. The 0.1 m clearance keeps it outside the doorway validation volume and above the normal jump height.

## Sandbox solution summary

Discover B_01 through A's north window. Fold A_01 ↔ A_02, replacing the initial B_02 ↔ C_01 pair. Leave the crate at A_01 and attempt A_02 ↔ B_01 to demonstrate atomic occupancy rejection. Exit selection, push the crate north along the west wall, then walk through A_01 to the high ledge at A_02. Drop down, fold A_01 ↔ B_01 and enter B. Discover C_01 through B's north window, fold B_02 ↔ C_01, enter C and reach EXIT. Reset restores the initial fold, crate, discovery and spawn.
