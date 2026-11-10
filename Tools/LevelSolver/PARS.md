# Level pars and replay records

Commit status: staging is blocked by the filesystem sandbox. `git add -A`
cannot create `/Users/shijiean/Dev/NullSpace/.git/worktrees/NullSpace-par/index.lock`
(`Operation not permitted`). The linked worktree stores its index there, outside
the writable roots. No commit was created and nothing was pushed. Suggested
commit message:

```text
Add per-level move pars and replay best records

Export move-only solver minima with explicit autoplay fallbacks, preserve
legacy save records, and show best times and moves/par in level selection
and completion UI with bilingual copy and regression coverage.

Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>
```

All 28 authored levels have a par: 24 solver minima and four explicit autoplay
fallbacks. **No solver minimum is below an autoplay main-route count.** All 24
comparable counts match. These are minima in the documented discrete solver
model; the four fallback counts are authored solutions, not mathematical proofs.

Only successful ROTATE, CONNECT, FOLD and CUT commits count. Traversals,
walking, pushing, self-loop crossings and rejected/retried attempts cost zero.
Level 05's main route uses two CONNECT commits, not the number of fall loops.

| Level | Par | Source | Solver minimum | Autoplay main |
| --- | ---: | --- | ---: | ---: |
| `Level_01_Entry` | 0 | solver | 0 | 0 |
| `Level_02_Rotation` | 1 | solver | 1 | 1 |
| `Level_03_Connection` | 2 | solver | 2 | 2 |
| `Level_04_Gravity` | 3 | autoplay | — | 3 |
| `Level_05_Recursion` | 2 | autoplay | — | 2 |
| `Level_06_Outside` | 4 | autoplay | — | 4 |
| `Level_C1_B1_BurnTheBridge` | 3 | solver | 3 | 3 |
| `Level_C1_B2_TheRelay` | 3 | solver | 3 | 3 |
| `Level_C2_A1_BoxOnly` | 1 | solver | 1 | 1 |
| `Level_C2_A2_TwoSizes` | 1 | solver | 1 | 1 |
| `Level_C2_B1_Dump` | 1 | solver | 1 | 1 |
| `Level_C2_B2_TwoTurns` | 3 | solver | 3 | 3 |
| `Level_C2_C1_Conveyor` | 0 | solver | 0 | 0 |
| `Level_C2_C2_DoubleBack` | 2 | solver | 2 | 2 |
| `Level_C2_F1_Tipping` | 4 | solver | 4 | 4 |
| `Level_C2_F2_SortingOffice` | 4 | solver | 4 | 4 |
| `Level_C2_T1_Parcel` | 0 | solver | 0 | 0 |
| `Level_C2_T2_Chute` | 0 | solver | 0 | 0 |
| `Level_C2_T3_Handoff` | 2 | solver | 2 | 2 |
| `Level_C3_A1_Crosswise` | 3 | solver | 3 | 3 |
| `Level_C3_A2_Gimbal` | 5 | solver | 5 | 5 |
| `Level_C3_B1_LightRoute` | 2 | solver | 2 | 2 |
| `Level_C3_B2_ShadowPlay` | 2 | solver | 2 | 2 |
| `Level_C3_C1_MeasureTwice` | 3 | solver | 3 | 3 |
| `Level_C3_C2_PaperWeight` | 2 | solver | 2 | 2 |
| `Level_C3_T1_FirstCrease` | 2 | solver | 2 | 2 |
| `Level_C3_T2_SelfFold` | 2 | autoplay | — | 2 |
| `Level_C3_T3_TwoTickets` | 3 | solver | 3 | 3 |

Autoplay evidence is the successful main `Run()` routes in
`Assets/_Project/Scripts/Puzzles/*Autoplay*.cs`, including shared route helpers.
Fallback reasons:

- `Level_04_Gravity`: pose-dependent pushing and tray capture are outside the legacy model.
- `Level_05_Recursion`: goal is an elevated ledge in an already reachable room; needs mid-air reconnect.
- `Level_06_Outside`: exterior goal and side gravity are outside the model.
- `Level_C3_T2_SelfFold`: self-fold reaches an elevated ledge; room state cannot represent player height.

The exporter uses `solve.Level` and the existing sidecars, with 0–1 BFS so a
longer abstract route may win if it uses fewer counted moves. Unexpected
unsolvability or the state cap aborts instead of silently falling back.
Regenerate with the numpy interpreter described in README; `--check` regenerates
and compares without writing. Changing gameplay abstractions still requires
review against Unity, as described in the solver README.

Implemented behavior:

- `bestMoves = -1` means unknown; missing fields in old flat save records are
  explicitly migrated before JsonUtility reads them, preserving genuine zeroes.
  Best seconds and moves are independent minima. The old completion overload
  records time without overwriting a known move count.
- Completed menu rows show best `m:ss` and moves/par, including an unknown marker
  for legacy records with no move count. Unplayed rows have no stats. A filled
  circle means best moves <= par; hollow means above par or unknown. Chapter
  headers count par reaches against all levels. Rows scroll within the menu.
- Per-level completion stats include current moves/par and saved best time.
  A NEW BEST tag appears if either record improved; ties do not qualify.
- The chapter-complete screen lists aggregate totals and wing counts, not level
  rows, so its stats stay unchanged. Issue #17's immediate next-level transition
  is unchanged. Its implementation would be straightforward with these saved
  records, `StatsText` and the completion improvement flag already available.

Public API added:

- `LevelPars.TryGetPar(string, out int)` and pure `LevelPars.Parse(string)`.
- `GameProgress.LevelRecord.bestMoves` and
  `GameProgress.MarkCompleted(string, float, int)`.
- `LevelFlowDirector.RecordImproved` (read-only).
- `MainMenuView.RowText(string)` and `ChapterParText`.
- `GameMenuView.NewBestText`; the existing `StatsText` now includes moves/par
  and the saved best time.

Verification:

- Full export succeeded for all 28 levels; coverage and nonnegative values checked.
- Four new Python regression tests passed: weighted move minimum, all four counted
  verbs, zero-cost cycles/failure/caps, and missing/stale/current `--check` results.
- Standalone execution of the production C# parser passed with the shipped 28-level
  table plus zero/missing/negative/fractional/quoted/source/unknown/duplicate checks.
- All runtime, EditMode-test and PlayMode-test C# sources compile with Unity's
  bundled Roslyn 4.3.1, its managed/netstandard DLLs, and the permitted read-only
  ScriptAssemblies. Only existing warnings remain.
- JSON bilingual/duplicate-key checks, UXML XML parsing and `git diff --check` passed.
- Unity was not launched: native JsonUtility save migration, PlayMode execution,
  visual layout/scrolling and text rendering await the lead's `Tools/verify.sh`
  and visual review. The EditMode save regression exercises the actual load path;
  robot tests use game-time waits, one key event per frame, GeneratedScenesSetup,
  defaults and an isolated progress path through LevelRobotFixture.

Chinese copy was reviewed with shuorenhua. New CJK characters relative to the
old UiStrings table: **佳 录 数 步 纪 达**. All CJK characters in the new strings:
佳 准 到 已 录 数 新 时 最 未 标 步 用 纪 达. Font assets under Art were left untouched;
the lead needs to include the six new characters when rebuilding the subset.

Scope notes: all edits stay within ownership. Four fallback levels are explicit
in the exporter; no mechanics, generated scenes/prefabs, Art, pause-menu logic,
HUD or theme styles changed. MainMenu.uxml changes only the level-row container
into a ScrollView and constrains its panel so additional stat lines fit.

Files touched (including Unity metadata):

- `Assets/_Project/Resources/LevelPars.json`
- `Assets/_Project/Resources/LevelPars.json.meta`
- `Assets/_Project/Resources/UiStrings.json`
- `Assets/_Project/Scripts/Core/GameProgress.cs`
- `Assets/_Project/Scripts/Core/LevelPars.cs`
- `Assets/_Project/Scripts/Core/LevelPars.cs.meta`
- `Assets/_Project/Scripts/Puzzles/LevelFlowDirector.cs`
- `Assets/_Project/Scripts/UI/GameMenuView.cs`
- `Assets/_Project/Scripts/UI/MainMenuView.cs`
- `Assets/_Project/Tests/EditMode/GameProgressMovesTests.cs`
- `Assets/_Project/Tests/EditMode/GameProgressMovesTests.cs.meta`
- `Assets/_Project/Tests/EditMode/LevelParsTests.cs`
- `Assets/_Project/Tests/EditMode/LevelParsTests.cs.meta`
- `Assets/_Project/Tests/PlayMode/LevelParsPlayTests.cs`
- `Assets/_Project/Tests/PlayMode/LevelParsPlayTests.cs.meta`
- `Assets/_Project/UI/LevelFlow.uss`
- `Assets/_Project/UI/MainMenu.uxml`
- `Tools/LevelSolver/PARS.md`
- `Tools/LevelSolver/README.md`
- `Tools/LevelSolver/export_pars.py`
- `Tools/LevelSolver/tests/test_export_pars.py`
