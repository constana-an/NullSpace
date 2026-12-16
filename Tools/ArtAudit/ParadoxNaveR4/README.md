# Sanctuary nave R4 — matched stone sections

Development-only. The official level, assets, gameplay, and collision do not change. The Unity builder works in a scratch scene with preview meshes. In Blender we match exactly 528 triangles from the existing casing per targeted window before trying any replacement; the rest of the room is unchanged. Review meshes use the existing NorthGallery stone material.

Run bash Tools/ArtAudit/ParadoxNaveR4/build_review.sh from the project root on macOS. It will use Blender 5.2 and Unity 6000.3.28f1, reimport the generated meshes, and create a signed local review app. It refuses to overwrite an existing review app. Open the shortcut under Builds/SanctuaryCinematicR4 for the section candidate. To compare, run it with r3, quiet, key, rhythm, arch, arch-rhythm, bond-soft, or bond-strong. It uses isolated saves and does not contain any other chapter.

Use the [fixed views](../../BuildTour/c7_sanctuary_cine_r4_nave.json), [keyboard route](../../BuildTour/c7_sanctuary_cine_r4_walk.json), and [masonry band views](../../BuildTour/c7_sanctuary_cine_r4_bond.json) with the existing BuildTour workflow and the option -sanctuaryR4. The geometry diagnostic check_pair_view.py expects the shipped Lookdev FBX path followed by the scratch folder holding the generated samples. It performs an offline sightline check against the original canyon source, not a runtime screen-coverage benchmark.

The two media scripts expect the recorded paths from the handoff. The video aligns by image position, not stopwatch. Review package and comparisons are not production acceptance.
