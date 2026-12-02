# Hand-made art parts

Source `.blend` files for the meshes in `Assets/_Project/Art/Models/Parts/*.fbx` (same base name).
Made for this project in Blender 5.2.3 by an AI agent (Codex) at the user's request (2026-12); project-owned, not
third-party. Export: FBX, Y up, apply unit scale, materials kept as named slots (the generator maps slot names to
the level style's materials, see `Assets/_Project/Scripts/Editor/ArtParts.cs`).

Placement lives in `Assets/_Project/Data/Styles/ArtParts.json`, never in the scenes. Sub-mesh names that runtime
code looks up (keep them when re-exporting): `PlateLightStrip`, `LightBarDiffuser`, `HighWindowCueRim`.
