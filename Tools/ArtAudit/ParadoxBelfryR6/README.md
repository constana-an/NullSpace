# R6 belfry / summit director study

Review mode: **`high`**. `base` preserves the source campaign exactly in the same DEV build; `arcade` is the rejected lower outline. R6 is intentionally isolated. It does not include the optional R5 scene experiments or modify the canonical chapter.

From this repository root, with Blender 5.2 and the project's configured Unity 6000.3.28f1:

```sh
r="$PWD/Builds/SanctuaryCinematicR6"
t="$PWD/Tools/ArtAudit/ParadoxBelfryR6"
mkdir -p "$r/gen"
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup \
  --python-exit-code 1 --python "$t/r6_bell_axis.py" -- "$r/gen"
"$t/build_review.sh"
"$t/Open_Review.command" high
"$t/run_walk.sh"
```

The builder acquires the repository verification lock. Its temporary editor/runtime scripts and the scratch scene copy are removed after packaging; the old stage and FBXs are not edited. No new colliders are included; the source artwork-root collider count remains 66. `scout_exported.py` surveys the visible meshes in `Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/ParadoxV103_Lookdev.fbx`, not the center-origin detached source objects.

Compare the same 75° FOV. `Tools/BuildTour/c7_sanctuary_cine_r6_scout.json`, `c7_sanctuary_cine_r6_views.json`, and `c7_sanctuary_cine_r6_bell_look.json` give the ungraded fixed cameras. The separate `c7_sanctuary_cine_r6_walk.json` moves the original player motor through 17 waypoints. Camera cues are for the test, not in the game. Independent profiles are necessary; do not run two recorded players at once. `verify_walk.py` requires the original summit event and matching positions.

`make_storyboard.py` and `make_walk_pair.py` assemble the proof with Pillow/NumPy/ffmpeg. The side-by-side recorder has no audio and does not estimate runtime performance. View actual stills or the game to judge quality.

See the [R6 handoff](../../../Documentation/GDD/c7/HANDOFF_Sanctuary_Cinematic_R6.md).
