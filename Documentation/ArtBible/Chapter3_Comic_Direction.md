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
3. **Cast shadows are flat hard-edged shapes** (thresholded, no soft penumbra).
4. **Light shaft = flat pale-yellow wedge with its own outline**, its floor patch a flat yellow shape. It must be the clearest thing in the room (beam puzzles).
5. **Signal red `#D0352C` is reserved** for Reconfigurable door frames and game-critical red. Fixed frames / mullions are navy `#27406F`.
6. Membrane: two flat tones (pale cyan rim `#BFEDEB`, white core `#FFFFF4`).
7. Exterior through windows: flat Moebius-like desert with stepped mesas and a two-tone sky.

## Palette (from the concept script)

| Role | Hex | Role | Hex |
|---|---|---|---|
| North wall cream | `#F3E6C4` | Side walls sky blue | `#AED8EA` |
| Dado teal | `#3E9E9A` | Floor ochre / pale ochre (checker) | `#E3A94B` / `#F1DCAA` |
| Ceiling | `#F6EED6` | Beams | `#C98A42` |
| Accent red | `#D0352C` | Navy frames | `#27406F` |
| Plate / letters | `#FBF5E4` / `#1E2846` | EXIT teal / letters | `#2F8F83` / `#FBF5E4` |
| Sensor ring / eye | `#F2C53D` / `#FFF3B8` | Shaft tint | `#FFF09A` |
| Crate / band | `#D99A4E` / `#8E5A2E` | Leaves | `#6FAE4E` |

Because chapter 3 rooms rotate on two axes, a later step assigns wall colours per room face (not per world direction) so
every face stays distinguishable; the concept only shows one orientation.

## Next

Unity trial on one real chapter 3 room: toon shading + outline pass (hand-written HLSL, Render Graph feature), engine
screenshots in the same two shots plus frame time at native resolution, before rolling out to the 9 chapter 3 levels.
