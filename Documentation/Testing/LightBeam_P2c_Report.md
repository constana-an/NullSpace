# Light-beam runtime — P2c handoff

Implemented in `~/Dev/NullSpace-codex`, branch `ch3-p2c`. No commit was made. Unity was not launched; no scene generation, Unity test run or player build is claimed.

## Files

Added, with `.meta` files for assets:

- `Assets/_Project/Scripts/Puzzles/LightSensor.cs`: IPowerSource, two-edge 0.1 s debounce, change events, shell-local sensing data and Ivory/Peach Unlit material swaps.
- `Assets/_Project/Scripts/Puzzles/PhysicsBeamWorld.cs`: sorted Physics.RaycastAll blockers, explicit door planes and sensor discs, rigid door-ray mapping helper and disc intersection helper.
- `Assets/_Project/Scripts/Puzzles/LightBeamSystem.cs`: conditional LightBeams scene controller, FixedUpdate tracing, global rotation hold, commit/reset recomputation, pooled runtime prism meshes and hit quads.
- `Assets/_Project/Art/Shaders/SHD_LightBeam.shader`: hand-written URP HLSL, additive transparent Peach tint and soft edges.
- `Assets/_Project/Data/Levels/Sandbox_Beam_01.json`: fixed A → 8 m X-axis cube B → fixed C → EXIT room D; four apertures, three sensor gates and one pushable box.
- `Assets/_Project/Tests/EditMode/LightBeamRuntimeTests.cs`: six-face aperture cuts/rim names; multiple slab holes with a hatch; six-face sensor decor and shell metadata; frozen plain-room bytes and enum values; three rigid mapping cases; disc intersections; sensor debounce/reset events; sandbox validation.
- `Assets/_Project/Tests/PlayMode/LightBeamPlayTests.cs`: eight generated-scene robot scenarios covering startup power and bilingual scanner, placement/removal and logs, actual keyboard pushing, all four cube poses and global evaluation hold, connected/unpowered/forced-solid/held/sealed membranes, player/glass/trigger filtering and fixture blocking, immediate reset, and the full solution.
- `Documentation/Levels/Sandbox_Beam_01_Solution.md`: route, optional box demonstration, authored coordinates and pose table.
- `Documentation/Testing/LightBeam_P2c_Report.md`: this handoff.

Changed under `Assets/_Project/Scripts/` unless stated:

| Files | Change |
|---|---|
| Rooms/GreyboxRoomSolver.cs | Append ApertureFrame=18 and SensorSurface=19; subtract apertures from structure/paint; add four decorative rim bars and flush 0.8 m sensor squares; keep rotation paint clear of sensors. |
| Rooms/GreyboxRoomBuilder.cs | New material slots; shell-attached Aperture_id anchors; omit sensors from the solid Block/Tray fixture list. |
| Rooms/RoomShell.cs | Serialized local aperture/sensor metadata with ids, centres, normals, sizes and powers. |
| Editor/LevelGameplayBuilder.cs | Attach sensors and serialized Unlit materials; create LightBeams only for levels with apertures; serialize its shader material for build inclusion. |
| Editor/LevelPresentationBuilder.cs | Greybox Peach aperture rim and Ivory sensor material slots. Existing Paper/CompiledPaper/Art fallback paths already accept unknown parts and were left untouched. |
| Rooms/RoomGraphManager.cs | Find sensors alongside plates; OR their active states; preserve full sensor ids in PoweredBy; expose source recomputation for reset consistency. |
| Puzzles/PuzzleDirector.cs | Recompute immediately after shell, graph, objects, player and physics restoration, before PuzzleReset. |
| Puzzles/PlaytestLog.cs | Listen for sensor changes; write `[Playtest] beam level=Sandbox_Beam_01 sensor=<id> lit=1|0` only on edges. |
| UI/ScannerView.cs | Current-room sensor state/targets and sensor source labels through UiText. |
| Assets/_Project/Resources/UiStrings.json | Three bilingual scanner keys; the on/off keys include ●/○ so font subsetting includes both glyphs. |
| Assets/ThirdParty/NotoSansSC/NullSpaceSansSC-Regular.ttf and Documentation/ThirdPartyLicenses/UI_Font_Corpus.txt | Rebuilt subset and matching corpus: 335 codepoints, 76,612 bytes. |

## Verification performed

- Standalone Roslyn compilation of **Runtime, Editor, the entire EditMode assembly and the entire PlayMode assembly: exit 0**. Uses Unity 6000.3.28f1's bundled NetCoreRuntime/dotnet and DotNetSdkRoslyn/csc.dll, installed engine DLLs, the main repo's Bee response options and imported package assemblies. Editor/tests reference the newly compiled Runtime/Editor assemblies. Output: `/private/tmp/nullspace-p2c-compile`; driver: `/private/tmp/p2c_compile.py`.
- Existing SpeedLinesView.cs:48 obsolete UI Toolkit property warning remains. The standalone source-generator invocation reports informational USG0001 for the omitted Unity additional file. No C# errors.
- **1,157 BoxSpecs across all 49 fixed rooms in the 18 previous levels match HEAD bit-for-bit**, including order, names, enum values, centre/size/rotation/collision float bits and collider flags. Rotating-room execution needs Unity native quaternion methods and is excluded from this standalone comparison. Existing single/dual-axis paths add only sensor-conditional paint holes; those branches are skipped for prior levels.
- Invoked **9 new native-independent EditMode cases** outside Unity: all six aperture faces, multiple slab holes/hatch, the frozen plain-room bytes and disc intersection checks. Also invoked the **16 existing LightBeamSolver cases**, **10 existing debounce-math cases**, **8 existing Fold geometry/aim cases**, and the UI copy literal scan. All pass. Driver: `/private/tmp/p2c_pure_checks.py`.
- Sandbox structure passes LevelLayout.Validate after clearing only B's allowedAxes in the temporary harness, which bypasses the unavailable native rotation-pose path. Structural/decor counts without rotation paint are A=20, B=35, C=25, D=13. The actual authored JSON retains its X axis. Full JsonUtility import and native pose validation remain for Unity.
- Independent ray/AABB checks use the compiled solver's sandbox BoxSpecs, all four integral X poses, centre rays, radius-0.4 discs and rigid socket basis mapping. They confirm A/D lit in all poses, B lit only in X+, A blocked by the placed box, and C_02 → D_Far in two segments. Driver: `/private/tmp/p2c_sandbox_rays.py`. These checks omit rotation paint and do not substitute for Unity Physics or PlayMode.
- `Tools/LevelSolver/check_level_json.py` accepts the sandbox. Its generic wing-B warnings about boxes and enabled rotation are expected for this combined-mechanic sandbox.
- Bilingual keys are unique/nonempty with matching placeholders. The rebuilt TTF covers the full Chinese table, printable ASCII and both scanner state glyphs. Used the existing `/private/tmp/nullspace-font/venv/bin/python` and `/private/tmp/NotoSansSC-wght.ttf`; no dependency was installed.
- `git diff --check` passes with LFS filtering disabled for the read-only check. Normal git status/diff tries to use the main repo's LFS temporary directory, outside the writable sandbox. Existing LFS image/PDF/Blender working-copy differences were left alone.

No previous level JSON, Chapters.json, Blender source, Paper/CompiledPaper source, existing shader, scene or prefab was edited. Only the requested new beam shader was added under Art.

## Interpretations

- Aperture centres are on the wall/slab centre plane, matching socket planes. Wall elevation means aperture centre height. The 4 cm Peach rims sit outside the clear hole and are decorative; the surrounding structural wall remains the blocker. Multiple openings subtract independently. Aperture-free rooms keep the legacy solver operations and ordering.
- Sensor squares are an allowed greybox presentation of the 0.8 m disc. The sensing disc remains circular. Visuals project 6 mm from the face; the analytic plane is 8 mm into the room to resolve the coincident wall/floor hit consistently. All sensor/beam presentation has no colliders.
- Physics filters triggers, all PlayerMotor descendant colliders and WindowGlass. Ordinary bodies, walls, door-frame colliders and fixtures remain blockers. Connected membranes are skipped even when unpowered, player/object restricted or forced solid for rearming. Held-closed ends on either side and sealed membranes block.
- Door planes must be tested analytically because open membranes can have inactive colliders. Mapping uses DoorTraversalSolver.RigidPoint/RigidRotation without gravity redirection and advances 1 mm along the outgoing ray to avoid self-intersection. Open physical Cut edges continue in world space; Cut's runtime is outside P2c.
- The system holds both Traces and sensor states/timers while any RoomRotationTransaction is open, including explicit Recompute requests. Commit recomputes geometry at once; normal sensor changes still debounce. Only FixedUpdate contributes debounce time. Reset bypasses debounce after all restoration and recomputes source-controlled graph power even when a sensor's lit state did not change.
- First startup activation takes 0.1 s. Sun data is world-fixed; aperture/sensor centres and normals follow RoomShell, including RoomPose rotations. Max length, facing threshold and four-hop limit remain the frozen P1 solver values.
- PoweredBy preserves the legacy first-source/plate-short-label behavior; sensor ids are returned intact. Controlled power still uses the OR of every source.

## Not done / Unity handoff

No known P2c code or sandbox scope was deliberately omitted. Runtime visual acceptance and actual playability are **unverified** until Unity runs:

1. Generate scenes; compare all prior scene fingerprints byte-for-byte, including rotating rooms.
2. Run EditMode and PlayMode, including LightBeamRuntimeTests and LightBeamPlayTests, with Tools/verify.sh play. The new tests compile but have not executed in Unity; timings and the keyboard push route may need tuning after that run.
3. Import/compile the HLSL shader, inspect apertures, sensor swaps and beam/hit meshes in greybox, and check runtime asset inclusion in a Release build.
4. Open `-level Sandbox_Beam_01` in the build and follow the solution; run the existing regression autoplay/build acceptance separately.

The frozen contract's art bake switch, paper-flower animation and chapter content are owned by later/art work. P2c supplies the requested named greybox presentation.

## Sandbox solution

Leave A's box clear, walk A_01 → B_01, stand near the cube centre and commit X+. Wait for B_Pose to light, then walk B_02 → C_01. C's beam already reaches D_Far through C_02 → D_01, opening that gate. Cross it and reach D's EXIT. For the blocking demonstration, push A's box east through its beam and keep pushing until the beam is clear again. Reset restores all three gates, the box and the initial cube pose. See the solution note for coordinates and all four states.
