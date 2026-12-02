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
