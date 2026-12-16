# R7 Paradox Sanctuary façade / stair lightwell

Review mode **`terrace`**. `base` retains R6's high bell tower, but not the R7 façade. `stock` is canonical scene art. The two wholly framed openings (`bay` and `loggia`) are alternative art, not final. None changes the real puzzle, existing physics or summit trigger.

To generate from this worktree, with Blender 5.2 and Unity 6000.3.28f1:

```sh
r="$PWD/Builds/SanctuaryCinematicR7"
t="$PWD/Tools/ArtAudit/ParadoxFacadeR7"
mkdir -p "$r/gen"
bl=/Applications/Blender.app/Contents/MacOS/Blender
"$bl" -b --factory-startup --python-exit-code 1 \
 --python Tools/ArtAudit/ParadoxBelfryR6/r6_bell_axis.py -- "$r/gen"
"$bl" -b --factory-startup --python-exit-code 1 \
 --python "$t/r7_stair_window.py" -- "$r/gen"
"$t/build_review.sh"
"$t/Open_Review.command" terrace
"$t/run_walk.sh"
```

The builder takes the repo verification lock, copies the formal scene for review, then removes its scratch folder and temporary editor/runtime scripts. It does not commit any binary assets. The C# clipper interpolates the existing rendering surface at the six boundary planes (lightmap UV channels, normals, tangents and other per-vertex data), not physics. The old artwork root still has 66 collision components.

`front_survey.py` reads the FBX and collision envelope. `trace_black_bay.py` reconstructs the earlier black wall from selected screen rays. It intentionally reports the two blocking pre-R7 layers (the outside ashlar and mortar bed) rather than pretending those hits measured the released opening. Run each against the game's `Assets/_Project/Art/ParadoxSanctuary/V10_3` folder. For the trace, also supply the R7 generated directory.

Fixed cameras: `Tools/BuildTour/c7_sanctuary_cine_r7_views.json`. Separate real main and offset paths: `c7_sanctuary_cine_r7_walk.json` and `c7_sanctuary_cine_r7_flanks.json`. The Dev build uses fresh profiles and scripted view directions, not a forced camera sequence in ordinary play.

`make_storyboard.py` and `make_walk_pair.py` require Pillow, NumPy and ffmpeg; the recorded side-by-side is silent and made at a fixed capture rate, not a measurement of frame performance. See [the handoff](../../../Documentation/GDD/c7/HANDOFF_Sanctuary_Cinematic_R7.md).
