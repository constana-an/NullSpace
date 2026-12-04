# Hand-made art parts

Source `.blend` files for the meshes in `Assets/_Project/Art/Models/Parts/*.fbx` (same base name).
Made for this project in Blender 5.2.3 by an AI agent (Codex) at the user's request (2026-12); project-owned, not
third-party. Export: FBX, Y up, apply unit scale, materials kept as named slots (the generator maps slot names to
the level style's materials, see `Assets/_Project/Scripts/Editor/ArtParts.cs`).

Placement lives in `Assets/_Project/Data/Styles/ArtParts.json`, never in the scenes. Sub-mesh names that runtime
code looks up (keep them when re-exporting): `PlateLightStrip`, `LightBarDiffuser`, `HighWindowCueRim`.

Chapter 6 mechanism parts (2026-12, from the user's Blender folder): `SM_SnowInn_WoodSnowBucket_080`
(`SnowBucketBody`, `SnowBucketFullMark`), `SM_SnowInn_BathValveWheel` (`PoolValveWheel`, `PoolValveMount`),
`SM_SnowInn_BathInletHandle` (`PoolInletLever`, `PoolInletMount`). Their moving pieces are re-parented onto the generated
mechanism nodes (`ArtParts.json` `parent` / `attach`), so keep the object names and pivots when re-exporting: the bucket
origin at the bottom centre (full-line band centred 0.64 m up), the wheel at the valve root (+Z axle), the lever pivot at
(0, 0, -0.10) of the inlet root (closed = along +X, open = +90 about Z).

## Codex batch 2026-12-03 (puzzle packs + two room packs)

Sources are the pack folders here (`ChapterPuzzleModels/`, `CloseupPuzzleModels/`, `CourtyardPuzzleModels/`,
`DescentPuzzleModels/`, `ImpossibleSpaceModels/`, `PuzzleLandmarkModels/`, `PuzzleSetPieces/`, each with `Model QA.json`
giving the intended spot and pivot) and the room packs `Tools/Blender/ch1_redo/{ShedHall,EachInsideTheOther}`. Every
part FBX is copied flat into `Art/Models/Parts/`; the two room packs go to `Art/Models/Parts/<Pack>/` with their tiling
textures and `Materials.json` (the handoff's `materialRecipes`; `ArtParts.json` `recipes` binds slot -> URP Lit + base
map in styles without their own part materials). Axes: Blender -Y front = Unity -Z, Blender Z = Unity Y.

Placed (all in `Data/Styles/ArtParts.json`):
- `Sandbox_Impossible_01` Shed Hall pack (courtyard, shed, hall, both frame sets); `_06` Each Inside the Other pack
  (courtyard, shed, gate + low walls, pedestal, hall, south portal, dais, hollow pillar, frames).
- `_02` Penrose floor plaques 1F-4F (behind the text signs) + step fascias on the three ledge drops; `_03` sideways
  observation frame (A east window) + flush glass edge (B west window = its floor); `_04` courtyard tower + three
  collapsed-corridor pieces; `_05` way-back bench + door casing on C/K linked door and K's plain gap; `_07` twin-room
  skylights (H, L, R) + floor photocells (L, R).
- Chapter 2: `Level_C2_A1_BoxOnly` window surrounds (H east/west), self-loop ridge in `C2_C1` (Ridge_L) and `C2_C2` (Ridge_H).
- Chapter 6 sandboxes: `Snow_01` loft lift (on Plat_A_1), eaves collector (Socket_E_01), two pulleys, reset toggle (on the
  lever grip); `Shoji_01` andon on Lamp_1 + three andon stands; `Melt_01` steam intake beside Socket_P_01; `Water_01`
  float deck on Float_B; `Footprints_01` bronze bell on the bell pivot.

Not placed yet (FBX staged in `Art/Models/Parts/` where it is a part; nothing references them):
- Chapter 6 main level (`Level_C6_SnowInn`, phase 4, rooms POND / LEDGE / COURT / YARD / BYARD / DESCENT / GATE / SIDE do
  not exist yet): snow partition, ice-lane kerbs, courtyard snow tunnel, bath floor hatch, bath inlet screen, footprint
  stone strip / veranda / timber gate, box receiving trim, mountain gate + rear plaque + rock screen, reflection window,
  pool rims, descent flight / landing, and the room packs `ch6/{PondToMountainGate,MountainGateDescent,SnowInnOpening}`.
- `ch6/FootprintLantern` pack and the veranda / inlet screen in the compiled sandboxes: the old lantern, veranda and screen
  are baked into the compiled inn shells (`compile_inn_room.py`), so they need a shell recompile that drops them first;
  the lantern also wants a `VisualFacing` node in `LevelGameplayBuilder.Ch6Footprints` (see its HANDOFF.md).
- Chapter 5 moon well (grate, outlet, seal, stone duct): Zone D night relay (`Grate_H1`, `Well_D2`) is designed but not built.
- Impossible-space concepts not built yet: comic #9 recurring desk, #10 ceiling paper-flower sensor, #11 fall-away cut
  cover, triptych doors; school #12 north-wing roof vista + courtyard flag platform. The per-part versions of the shed,
  hall column, portal pillar, yard gate, exit pedestal, hall partition and entry dais are superseded by the two room packs.
