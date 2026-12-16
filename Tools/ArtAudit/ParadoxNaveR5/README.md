# R5 sanctuary director study

**Review mode: `door-open`.** Only the preview player contains the R5 scene copy. Main remains untouched.
The equivalent in-player modes `base`, `gap-soft`, `gap-wide`, `reveal`, `roll`, `roll-open`, and `door` are experiment controls.
Only `base` and `door-open` are the final comparison. The brick bank wing and staircase-only geometry were rejected.

From the repository root, in this isolated worktree:

```sh
r="$PWD/Builds/SanctuaryCinematicR5"
tools="$PWD/Tools/ArtAudit/ParadoxNaveR5"
mkdir -p "$r/gen"
python3 "$tools/r5_cleft.py" Assets/_Project/Resources/Sanctuary/Terraces.bytes "$r/gen"
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
  --python "$tools/r5_architecture.py" -- "$r/gen"
"$tools/build_review.sh"
"$tools/Open_Review.command" door-open
```

The generators need NumPy and Blender 5.2, respectively. The Unity editor path in the script matches the tested local Unity 6000.3.28f1 installation. The build takes the repository verification lock; open a separate source worktree if Unity is already building this one. The build time terrain selector and authoring script are restored on exit. Unity's generated importer metadata or a generated Performance Testing Resources file is not part of this art patch. The app is a local signed Development Build, not a release candidate for distribution.

The control and candidate must use the same 75° FOV, 1280×720, starting lane and route. The routes `Tools/BuildTour/c7_sanctuary_cine_r5_views.json` and `c7_sanctuary_cine_r5_walk.json` verify the fixed cameras and six actual control edges respectively; `c7_sanctuary_cine_r5_offset.json` is the additional rail lane challenge from the rejected wall study. Existing `-tour shots` and `-record` switches drive the native player. Set `-sanctuaryR5 base` or `-sanctuaryR5 door-open` and an isolated `-operaCandidateProfile` for each run. Review outputs are assembled by the Python storyboard and paired-walk scripts; these require Pillow and, for video, ffmpeg and NumPy.

`r5_terrain_probe.py` and `wing_clearance.py` document the underlying visibility and physical envelope checks. The new fixtures add zero colliders and were not copied to the formal scene. The terrain source still runs the original navigation, mesh cells and shaders; only the local render mesh's Y coordinates in cliff/tree regions change. See the [handoff](../../../Documentation/GDD/c7/HANDOFF_Sanctuary_Cinematic_R5.md) for results and limits.
