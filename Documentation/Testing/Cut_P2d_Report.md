# CUT runtime — P2d handoff

Implemented in `~/Dev/NullSpace-codex`, branch `ch3-p2d`. No commit was made. Unity was not launched. Scene generation, Unity test execution, visual/audio acceptance and a player build remain unverified.

## Files

Added, with asset `.meta` files:

- `Assets/_Project/Scripts/Rooms/CutInteraction.cs`: frozen constants, aim/progress/event API, ICutAnimator, immediate target arbitration and cancellable Interact hold.
- `Assets/_Project/Data/Levels/Sandbox_Cut_01.json`: touching A→B→C route and optional A→D view detour; paired windows; scan/cut enabled, rotate/connect/fold disabled. Not added to Chapters.json.
- `Assets/_Project/Tests/EditMode/CutGeometryTests.cs`: ten cases covering six panel faces, exact named collision, visual-only decor, frozen non-Cut specs, sandbox validation and collision-union clearance, including stacked ceiling/floor cuts.
- `Assets/_Project/Tests/PlayMode/CutPlayTests.cs`: thirteen generated-scene robot tests for holds, cancellation, movement/jump hygiene, physical crossing/discovery, either side, locks, nearer interactables on the first press, reset during fade/hold, pause/focus, reduced motion, bilingual HUD/scanner, CONNECT exclusion, gamepad Interact, box passage and the complete solution. Keyboard changes use one event per frame; waits use game time, with RobotClock for bounded timeouts.
- `Documentation/Levels/Sandbox_Cut_01_Solution.md`: route, optional detour and exact adjacency calculation.
- `Documentation/Testing/Cut_P2d_Report.md`: this handoff.

Changed under `Assets/_Project/Scripts/` unless stated:

| Files | Change |
|---|---|
| Rooms/GreyboxRoomSolver.cs | Append CutPanel=20; exact wall/slab holes, full-thickness panel, Navy dashed outline/scissors and visual rough edges; omit frames, membranes and exterior gatehouses for Cut. |
| Rooms/GreyboxRoomBuilder.cs | Ivory panel material through the existing Wall slot; initial rough-edge visibility; only the main panel gets a BoxCollider under Collision. |
| Rooms/RoomGraphManager.cs | Listen to CutsChanged; synchronously disable both collider components and objects; invoke the animator for both ends; default URP alpha fade and timed hide/edge reveal; snapshot restoration cancels fades and restores original materials/collision. Prefer interior membership, then nearest interior within the requested margin. |
| Player/InteractionController.cs | Add RefreshTarget and TargetDistance; preserve the private Probe member and all existing names/visibility. |
| Player/PlayerInputController.cs | Tick Cut before movement using the existing Interact action; Suspend("cut_hold"); ability lock; mode, focus, pause and reset exclusion. No input asset change. |
| Puzzles/ObjectTraversal.cs | Physical edges relax the room clamp and never invoke object traversal mapping/counts. Physical openings also work when objectTraversal is false. |
| Puzzles/PuzzleDirector.cs | Cancel the hold immediately on RequestReset and in CancelModes; count Cuts per attempt and clear them on reset. |
| Puzzles/PlaytestLog.cs | Log graph cut commits as `[Playtest] cut level=<id> a=<id> b=<id>` and add cuts to level_complete. |
| Rooms/SpatialFeedbackAudio.cs | Procedural PlayCut paper/scissors sound with scene-lifetime cleanup. |
| Editor/LevelGameplayBuilder.cs | Add CutInteraction to the generated player only when the level contains Cut sockets; runtime references resolve at Start. |
| UI/HUDController.cs, Assets/_Project/UI/HUD.uss | Crosshair progress ring and binding-aware permanent-cut prompt; first-room CutLineSpotted hint and show:Cut support. |
| UI/ScannerView.cs | Current-room CUT / CUT ✓ rows; separate physical openings from ordinary link rows. |
| Assets/_Project/Resources/UiStrings.json | Six bilingual prompt/hint/scanner keys. Chinese copy reviewed with shuorenhua. |
| Tests/EditMode/NoHardcodedUiTextTests.cs | Include CutInteraction in the existing literal scan. |
| Assets/ThirdParty/NotoSansSC/NullSpaceSansSC-Regular.ttf; Documentation/ThirdPartyLicenses/UI_Font_Corpus.txt | Rebuilt matching subset/corpus: 344 codepoints, 80,364 bytes. |

Existing level JSON, Chapters.json, scenes, prefabs, Art, paper-style source and Tools/Blender were not edited. Existing LFS working-copy differences were left alone. Git status/diff require read-only LFS filtering overrides in this sandbox because the main repo's LFS temporary directory is outside the writable roots; this does not change repo configuration.

## Verification

- **Standalone Roslyn compile: Runtime, Editor, complete EditMode and complete PlayMode assemblies all exit 0.** Uses Unity 6000.3.28f1's bundled NetCoreRuntime/dotnet and DotNetSdkRoslyn/csc.dll, main-repo Bee response options, Library/ScriptAssemblies package references and installed engine DLLs. Editor/tests reference the newly compiled assemblies. Driver: `/private/tmp/p2d_compile.py`; output: `/private/tmp/nullspace-p2d-compile`.
- Existing SpeedLinesView.cs:48 obsolete UI Toolkit warning remains. The standalone invocation also emits informational USG0001 about Unity's omitted additional file. No C# errors.
- **1,215 BoxSpecs across all 52 fixed rooms in the 19 previous levels match HEAD bit-for-bit.** Comparison includes order, names, enum values, centre/size/rotation/collision float bits and collider flags. Rotating-room execution requires Unity native quaternion functions and was excluded; the changed geometry paths are conditional on Cut.
- Invoked the six new pure panel-face cases, the frozen non-Cut checks and the stacked ceiling/floor tunnel check outside Unity. All pass.
- Hydrated the actual sandbox with Newtonsoft field deserialization, then ran the compiled C# **LevelLayout.Validate** with no edits to the sandbox. It passes. Collision-union checks confirm all three complete 2.2 m tunnel volumes are clear after removing only the corresponding panels. BoxSpec counts are A=356, B=364, C=193, D=193. Driver: `/private/tmp/p2d_checks.py`.
- The expanded UI literal scan passes. Bilingual keys are unique/nonempty with matching placeholders. The rebuilt TTF covers the entire Chinese table, printable ASCII and the new checkmark. Used the existing fontTools environment and upstream TTF under `/private/tmp`; installed no dependency.
- Grepped tests for reflection on touched member names; no visibility changes or member renames were made.
- `git diff --check` passes with LFS filtering disabled for the read-only check.
- **Legacy checker limitation:** `Tools/LevelSolver/check_level_json.py Assets/_Project/Data/Levels/Sandbox_Cut_01.json` exits 1: `Door 'Socket_A_01' has unknown kind.` That Python checker predates Cut. It was left outside this runtime phase; authoritative C# layout validation passes. No solver support or shortest-path tool result is claimed.

## Interpretations

- Collision opens at the successful end of the 0.8 s hold. Both panels remain visible only for the 0.6 s presentation fade. Reduced motion passes 0 seconds to ICutAnimator and hides both immediately. RoomGraphManager.Animator is the presentation replacement hook. The default clones materials per distinct source material per panel, retains original references for Reset, and never edits shared assets. Unknown paper shader properties are skipped; final hide still works.
- The main `CutPanel_<socketId>` BoxSpec alone is structural. Dashes/scissors use existing Navy BandLine material; rough edges use Ivory SensorSurface material. All decor is visual only and stays outside the clear opening after cutting. No new Art asset was needed.
- In levels with cuts, player membership uses the existing 0.6 m margin. FindRoomContaining first checks true interiors. If none contains the point, it chooses the smallest squared distance to a room's interior box among margin matches; exact ties use ordinal room id. For A/B, ownership switches near the shared outer-face plane x=4.25; once x≥4.5, B's actual interior wins over A's margin. The continuous floor spans both walls. Discovery follows membership. Boxes retain their current room across the narrow gap and switch on entering the next interior; their clamp permits the open tunnel. Neither body class teleports through a physical edge. Cut endpoints are non-rotatable by existing validation, and rotation's interior check is unchanged.
- The Cut aim test is evaluated before movement/input dispatch, not from last frame's cached target. SocketAim supplies doorway-plane occlusion; a fresh InteractionController probe gives any nearer IInteractable the press. Cut panels themselves are not IInteractable.
- Suspend("cut_hold") clears move/jump input every holding frame. Looking and scanning remain available. Release, loss of aim/range, reset, pause, focus loss or disabled input cancels progress; a fresh press is required to start again. ROTATE, CONNECT, FOLD and traversal states prevent starting a hold. No public/private visibility was changed for Suspend or Probe.
- Logs and attempt counts listen to graph commits, including cuts initiated outside the player component. CutDone reports successful player holds. Snapshot restoration does not log a new cut.
- D is an optional view detour, not a forced deadlock. Choosing it first costs another cut and a return walk; the direct route needs two cuts. All choices remain recoverable through Reset.

## Unity handoff / not done

No requested runtime feature was deliberately omitted. These acceptance checks cannot be completed here:

1. Generate scenes and compare all prior fingerprints byte-for-byte, including rotating rooms. Run the full EditMode and PlayMode suites with Tools/verify.sh play. The new tests compile but have not executed in Unity.
2. Inspect the default fade, progress ring, dashed/scissors markers, rough edges, paired windows and procedural sound. UXML/USS layout, shader variants and native physics require Unity. Paper-specific curl/drop art is beyond this greybox fade.
3. Build macOS Release, open `-level Sandbox_Cut_01`, follow the solution, and run existing build/autoplay regressions. No build or runtime playability pass is claimed.
4. Update the legacy Python validator/solver for Cut in its own solver phase.

## Sandbox solution

Cut A_01↔B_01, walk east into B, cut B_02↔C_01, walk north into C and onto EXIT. Two cuts, zero door traversals. A_02↔D_01 is the optional view detour. The solution note gives the exact coordinates and touching-wall calculation.
