# NULL SPACE · 2026-12-04 overnight asset work

Approved work began ~04:57 UTC (23:57 Pittsburgh on December 3). Checkpoints run through 13:10 UTC (08:10 Pittsburgh). This is a work window, not a claim of eight hours of CPU or continuous hands-on work; record actual runs and offline time separately.

| UTC | Increment | Result |
| --- | --- | --- |
| 04:57–05:00 | Fix 18 FBXs at their source exporters and test production-style root scaling. | All 18 passed Blender roundtrip and Unity 5 mm post-placement tolerance. Existing metadata retained; corrected exports and scripts are in the project. Entry 95 and Snow Inn 625 collider records unchanged. See Screenshots/asset_scale_2026-12-04/. |
| 05:00–05:05 | Build a 128-sample exterior and compare four identical player-eye cameras. | 90,652 tris, 2048 light atlas. Colliders unchanged, but the old full-exterior architecture clashes with current room art. Rejected for production; see Screenshots/c6_exterior_candidate_2026-12-04/REVIEW.md. |
| 05:05 onward | Test 17 local pine replacements in Gate, Yard and Descent. | stage_local_pine_swaps.py reads the original art anchors and stages, rather than activates, position and size replacements. Compare all screenshots before merging. |
| In parallel | Prepare C1/C2 fixture placements with original door and window clearance. | Proposal only: Tools/Blender/WayfindingAndArtV2/ART_V2_PLACEMENT_CANDIDATE.json. Requires actual ArtParts material assignment and Unity review. |

Next sequences: local pine inspection and selective merge; fit rocks and horizon shapes with the same procedure; check live door-label readability without replacing the text source; test C1/C2 low-impact fixtures; then return to the trailer and storefront outstanding items. Append new verified increments and exceptions here; do not count passive wait or unverified outputs as work completed.

| 05:07 UTC | Unity local 17-pine topology and fit checks done. | 625 collider records unchanged. Current silhouettes look too thin and dark; not merged. Review in Screenshots/c6_pine_local_candidate_2026-12-04/. |

| 05:12–05:17 UTC | Promoted fuller pines and final strata rocks. | 17 pine/20 rock appearances at author anchors; separate four-viewport passes with 625 unchanged C6 collision records. Keep horizon and portal art. See Screenshots/c6_dense_pines_2026-12-04/ and Screenshots/c6_strata_rocks_2026-12-04/. |

| 05:16–05:18 UTC | Promoted five quiet wall details in Entry and Parcel. | 101 and 56 combined collider/live-TextMesh records unchanged; fixed inward axis in Unity. No floor seam or static signage was installed. See Screenshots/c1c2_quiet_detail_2026-12-04/. |

| 05:18–05:21 UTC | Final pine geometry check and four safe far vistas. | Blender Asset QA passes for all 3 snow pines and 3 strata rocks; fixed a near-coplanar branch-fan pair on two variants. Final Unity review preserved 625 C6 collision records, clear doorway, original sky and architecture. Screenshots/c6_far_peaks_2026-12-04/. |

| 05:20–05:25 UTC | Cedar faceboards and text fitting for 67 Snow Inn nameplates. | Explicitly cleared the thicker Yard wall and Gate post; photo QA confirms the previously clipped labels can be read. All record signatures match (live text content/flags, parent Z, original door frame material and collision). Enabled in project; no static text. Screenshots/c6_cedar_tags_2026-12-04/. |

| 05:24–05:27 UTC | Chapter-styled door plate faces in Entry and Parcel. | Two-level pilot verified at player scale. Original glyph text source, live arrows and colliders unchanged. See Screenshots/c1c2_chapter_plates_2026-12-04/. |

| 05:27–05:35 UTC | Project DoorLabelsTests regression. | Unity generated the full level catalog in the copy, then passed all 163/163 targeted EditMode cases, zero skipped. Evidence: Screenshots/overnight_asset_digest_2026-12-04/DoorLabelsTests_EditMode.xml. |

| 05:27–05:37 UTC | Three Steam-specific compositions re-rendered in Cycles. | Small, Header and Vertical PNGs with editable, portable packed .blend sources. Header v2 restores the entire threshold. No uploads. See Tools/Blender/ch1_redo/SteamCapsule/FormatVariants/. |

- 05:39 UTC: reviewed C3/C4 side-by-side readability captures. Structural equality passed (4/80 and 50/2005), but the new C4 red strip crosses the top glyphs, lowering contrast versus baseline; 401_e is partly occluded by foreground geometry in the review camera. Do not merge the current C4 candidate. Next: narrow and raise the enamel header in Blender (or keep the exact original thin colored strip and remap the FBX header to enamel), render an unobstructed socket, and repeat the visual/structural gate. C3 is readable and can be promoted separately after checking P_f2.

- 05:42 UTC: promoted the four folded paper boards in FirstCrease only. Both H-1 and P-2 photographed with clear live numbers, and the Unity proof preserves 80 combined frame, collision and live text records. C4 intentionally stays unchanged pending a narrower header. See Screenshots/c3_paper_plates_2026-12-04/.

- 05:44 UTC: narrowed the C4 raised header from 85 to 27 mm and restored clear separation between the strip and live uppercase numbers/arrows. Promoted 50 enamel faces (403-1 → G4-3 and 304-1 reviewed); 2,005 unchanged combined Unity records. Blender Asset QA: 264 triangles, no errors; wall-center pivot intentionally has a negative floor offset. Source/FBX and guide saved, no change to C5. Proof: Screenshots/c4_enamel_plates_2026-12-04/.

- 05:52 UTC: diagnosed first-person Snow Inn skyline artifacts as actual unrelated Shed/Hall walls. Two authored 444-triangle slate flanks now hide most of those shapes from the gate without any room visibility or gameplay change. Center and oblique camera reviews, Play Mode ray samples, no overlap with any playable room, 625 unchanged collider records. See Screenshots/c6_gate_flanks_2026-12-04/.

- 05:53 UTC: rendered and reviewed the Steam Library art pack: 600x900 capsule, 920x430 shared header, 3840x1240 text-free Hero, 1280x146 transparent logo. Native Blender source plus crop and placement proofs saved under SteamCapsule/LibraryAssets. Valve’s Library docs verified; no uploads.

- 05:54 UTC: rebased the Penrose 1F–4F wall plaques on unrelated concurrent registry changes (left those changes intact). Four original text signs now sit on the walls, 42 collider records match, and Play Mode ends at the original pose after a 1.55 m drop. See Screenshots/impossible/penrose_floor_plaques_2026-12-04/.

- 05:56 UTC: concurrent commits changed the production art registry, including taking out entries for models absent from a tracked baseline. Previously reviewed Trailer Kit and Engawa source files are still local, but do not treat them as active scene placements. Left the independent edits intact. Only verified authored visual entries are written on top of the exact latest baseline. The initial six-second Play Mode cut is evidence for that older local visual state, not a publishable trailer.

- 05:56 UTC: before/after EditMode and real sideways traversal passed, enabling only Box_B’s new mesh in Sandbox_Impossible_03. 58 unchanged colliders, identical 0.2000 m grounded push, original phase/blocked tint preserved. Proof Screenshots/impossible/sideways_crate_2026-12-04/.
