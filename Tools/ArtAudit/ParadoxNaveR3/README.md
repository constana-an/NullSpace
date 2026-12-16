# Sanctuary nave R3 — review-only aperture study

This tool does **not** update the production level, models, gameplay, materials or colliders. It temporarily installs a development runtime hook and builds a cloned Unity scene with exactly two readable render-mesh copies. The imported collider remains on the original mesh for all modes. Standard Unity 6000.3.28f1, with the macOS editor in the repository's usual Hub location.

```bash
# The output app path must not already exist; keep any existing reviewed app.
bash Tools/ArtAudit/ParadoxNaveR3/build_review.sh

# Offline ray repro: source FBX/Cliffs only, not a runtime visibility benchmark.
/Applications/Blender.app/Contents/MacOS/Blender -b -t 2 --python-exit-code 1 \
  --python Tools/ArtAudit/ParadoxNaveR3/splay_rays.py -- \
  "$PWD/Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/ParadoxV103_Lookdev.fbx"

# Copy the local review launcher next to the app's build directory.
cp Tools/ArtAudit/ParadoxNaveR3/Open_Review.command 'Builds/SanctuaryCinematicR3/Open Sanctuary R3 Study.command'
```

Double-click the launcher for the medium synchronized cut, or append `baseline` from Terminal for an unchanged comparison. `splay` leaves the backing uncut; `sync-s`, `sync-m`, `sync-l` give three synchronized depths; `rim-s` and `rim-m` are rejected one-light alternatives. All modes use independent local save profiles. This is not a campaign distribution; it contains only the Sanctuary scene.

Run the [matched view](../../BuildTour/c7_sanctuary_cine_r3_nave.json) / [actual walking](../../BuildTour/c7_sanctuary_cine_r3_walk.json) input using the existing BuildTour runner with `-sanctuaryR3` and the chosen key. The contact sheet utility expects `checks/native-readable/{baseline,sync-m}` and `checks/native-rim/sync-m/opener-reference.png`; it uses the matching screenshot paths from the handoff. The short video utility expects the `checks/native-motion/{baseline,sync-m}` captures at 30 FPS. The R3 report explicitly distinguishes geometry rays, matched screenshots and in-engine movement; none is a human blind playtest.
