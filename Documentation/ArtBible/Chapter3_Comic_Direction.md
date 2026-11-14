# Chapter 3 art direction — G "Ligne claire" comic (decided 2026-11-13)

Replaces the folded-paper direction (`Chapter3_Paper_Direction.md`, dropped 2026-11-12).

## Decision

- 12 Blender concept directions were rendered on the same room and two shots: A–F (round 3) and G–L (round 4).
  Overviews: `img/c3_comic/round3_A-F_overview.jpg`, `img/c3_comic/round4_G-L_overview.jpg`.
- **Chapter 3 = G, ligne claire comic.** Reference: `img/c3_comic/G_1.jpg`, `G_2.jpg`.
  The user wants the **cheerful palette kept as is** (do not mute or desaturate it).
- **Chapter 5 = B, Boullée monument** (reserved): `img/c3_comic/ch5_B_1.jpg`, `ch5_B_2.jpg`.
- Concept scripts: `Tools/Blender/c3_style_G_{ligneclaire,room,post}.py` (others `c3_style_*.py`, shared `concept_common.py`).

Why G for chapter 3: chapter 3 teaches four mechanics (FOLD, dual-axis rotation, light beam, cut), and flat per-wall
colours + outlines keep orientation and object states readable (after two rotations the player can tell walls apart by colour);
strong contrast with Art_v2 of chapters 1–2; cheap in URP.

## Picture language (the rules to keep in engine)

1. **One uniform black contour** (ink `#1D1B20`) on every silhouette, crease and material boundary; constant screen width.
2. **Flat fills with exactly one shade step** (lit / shade, shade is a cooler lavender-tinted darker tone). No gradients, no texture noise, no PBR gloss.
   Shade = lit × (0.79, 0.80, 0.93); compiled crates use half that step (`cpalette.SHADE_DEPTH`, 2026-11-13) so their
   shaded side stays wood, not brown.
3. **Cast shadows are flat hard-edged shapes** (thresholded, no soft penumbra).
4. **Light shaft = flat pale-yellow wedge with its own outline**, its floor patch a flat yellow shape. It must be the clearest thing in the room (beam puzzles).
5. **Signal red `#D0352C` is reserved** for Reconfigurable door frames and game-critical red. Fixed frames / mullions are navy `#27406F`.
6. Membrane: two flat tones (pale cyan rim `#BFEDEB`, white core `#FFFFF4`).
7. Exterior through windows: flat Moebius-like desert with stepped mesas and a two-tone sky.
8. **Ceiling: no beams.** The ceiling is plain cream `#F6EED6`, drawn unlit (never the grey-lavender shade tone), with only
   the ink line where it meets the walls. Decided 2026-11-13 after the first chapter 3 playtest ("the ceiling beams are
   ugly"; variants compared in `Screenshots/c3_comic_v4/ceiling/options.jpg`, the user chose A). Rotating cubes get no
   painted mark on their ceiling either.

## Palette (from the concept script)

| Role | Hex | Role | Hex |
|---|---|---|---|
| North wall cream | `#F3E6C4` | Side walls sky blue | `#AED8EA` |
| Dado teal | `#3E9E9A` | Floor ochre / pale ochre (checker) | `#E3A94B` / `#F1DCAA` |
| Ceiling (unlit, no beams) | `#F6EED6` | | |
| Accent red | `#D0352C` | Navy frames | `#27406F` |
| Plate / letters | `#FBF5E4` / `#1E2846` | EXIT teal / letters | `#2F8F83` / `#FBF5E4` |
| Sensor ring / eye | `#F2C53D` / `#FFF3B8` | Shaft tint | `#FFF09A` |
| Crate / band | `#D99A4E` / `#8E5A2E` | Leaves | `#6FAE4E` |

Rotating cubes use the same concept palette as every other room (Comic_v3, 2026-11-13: six face colours were too rich).
A turned cube is read from structure, not hues: the checker floor stays on the initial floor face, the teal dado runs only
along the four initial walls, and one framed picture hangs on one wall. (The flat painted ceiling stripes that were a cue
until 2026-11-13 are gone with the ceiling beams, rule 8.)

## Next

Unity trial on one real chapter 3 room: toon shading + outline pass (hand-written HLSL, Render Graph feature), engine
screenshots in the same two shots plus frame time at native resolution, before rolling out to the 9 chapter 3 levels.
