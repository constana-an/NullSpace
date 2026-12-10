# C6 雪乡 · 实机返修交接

Art-only follow-up to the 2026-12-10 player run. Base: `5a4ae54e`. This branch is separate from `main` and `fix/c6-review-v2`.

## Changes

- **FLIP / BATHG / COURT:** the far snow grid was coplanar with the playable floors. The near and mid rings also skipped any room straddling a ring edge. The exterior compiler now cuts all intersecting grounded-room footprints out of each ring, not just footprints fully contained in the ring. Rebuilt Exterior.fbx and the 2048 px Cycles light atlas (128 samples, 18,946 tris).
- **FLIP freight hatch:** at +90° the crate icon is now above the opening rather than down by the ice. Object-only jamb plaques are larger; scanner codes, ports and pass rules are unchanged.
- **COURT / YARD:** warmer local light at the courtyard lamp/thresholds and the snow-yard lantern, cool snow elsewhere. Added worn snow on the west side of the handling junction and on the walk from YARD's entry toward the covered gate. No new blockers or guidance UI.
- **POND:** the night slab uses the existing ice shader family with a slate body, edge frosting and sparse cracks. Broken water is less saturated and less reflective at its brightest points. Calm reflection stays on the original optics. Water levels, triggers, float geometry and pool collision are unchanged.

## Verification

- Blender 5.2.3 LTS compiled the exterior; the manifest reports FRESH. Imported old and new FBX and cast 81 vertical rays per room through the zero-height exterior snow plane. FLIP, BATHG and COURT each went from 81 hits to zero; YARD was zero in both. These tests do not measure the playable floor.
- Unity 6000.3.28f1 generated all 29 compiled rooms and the exterior, captured 10 fixed player-camera views, and built an isolated macOS player with zero build errors. Matched edits checked at upright, intermediate rotation and +90°, plus BATHG, COURT, YARD and the pond's three states. The frame captures use fixed poses and are not a second manual playthrough.
- No level layout diff and `Tools/art_check.py` passed. The boxes, standing gates, ice extents, plate and recovery physics are unchanged; the courtyard work improves where to stand and aim, not the mechanical tolerance of a deliberately off-axis push.
- Chat attachments: `NullSpace-C6-before-after.jpg` (before left, after right; FLIP/BATHG/COURT) and `NullSpace-C6-pond-dusk-night-dawn.jpg`. Comparison renders can also be found in this worktree under the ignored `Screenshots/C6_PlaytestFixes/` directory.

### Exterior mesh audit

The full flattened exterior reports the same 14 errors before and after (including the FBX material slot Unity replaces with the compiled material, and 241 existing coplanar pairs inside the backdrop). Splitting the snow grid adds 117 coincident boundary vertices and changes the existing back-to-back count from 890 to 903; accepted for the baked UV seams after checking all tested player views. This is a clean result for the room intrusion, not a claim that the whole backdrop is topology-clean.

### Stock-player route regression

The final macOS build passed the existing C6 autoplay through dusk, night, dawn and the descent goal (198.8 s, 26 traversals, 2 rotations, 4 connects, 0 resets). It sent the crate through the courtyard standing door into the BATHG plate, opened the staff passage, found the mountain gate in the calm reflection, and completed the walk-out. This validates the canonical path; it is not an off-axis box recovery test or another manual playthrough.
