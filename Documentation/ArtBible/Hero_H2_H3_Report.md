# Hero room H2 (bake → Unity proof) and H3 (viability of a "Blender room compiler")

2026-11-07. Art line, hero benchmark for the chapter-3 paper style. Images: `img/s15/H1b_sheet.jpg` (hero vs
reference), `img/s15/H2_blender_vs_unity.jpg` (same camera: Cycles render vs Unity baked/unlit).

## H2: what was built

| Step | Tool | Result |
|---|---|---|
| Room geometry | `Tools/Blender/hero/*.py` (from room H data, `layout.py`) | 1 196 tris opaque room (joined, 17 submeshes), 2 548 tris real-time parts (membranes, glow seams, ink, labels, EXIT; text meshes are most of it) |
| UV | smart project 30° + pack islands | one atlas, 44 % fill, 420 m² surface → 132 texels/m at 4096 (7.6 mm/texel) |
| Bake | `bake_h2.py`: Cycles COMBINED, 256 spp + denoise, view transform baked in | **500 s** at 4096 on an M3 (Metal); 1024/16 spp test bake = 6 s |
| Export | FBX (room, membranes) + PNG atlas (7.5 MB) | `Builds/hero_h2/` (not in git) |
| Unity | `Editor/HeroBakeProof.cs` (batch, under the verify lock, in-memory scene, never saved), `Art/Shaders/SHD_HeroBaked.shader` (hand-written unlit HLSL) | imports to `Art/Hero/H2/`, renders the hero camera poses → `Screenshots/H2_unity_{a,b}.png`, stats `Logs/hero_h2_unity.json`; run: `Tools/Blender/hero/unity_h2.sh` (~10 s) |
| Texture memory | 4096² BC7 + mips | **22.4 MB GPU** (Unity editor profiler says 44.7 MB = CPU + GPU copy in the editor) |
| Draw calls | room | 1 (one material for all 17 submeshes could be merged to 1 submesh) |

**Unity vs Blender (same camera):** the baked look carries over almost completely: big-plane light/shade
alternation, warm sun spill, cool shadows, orange band folds, stepped skylight. Losses:
- **View-dependent light:** the skylight-edge sheen is weaker (the bake only stores diffuse; in Cycles it was view-dependent).
- **Seams:** faint dotted lines at atlas island borders, especially the 4 mm edge ribbons. Fix: bake margin 16 px, larger pack margin, or drop the ribbons from the atlas and draw them as real-time lines.
- **Post:** no bloom or colour-grading LUT in the proof. URP Bloom plus a LUT would close that.
- **Camera framing:** slightly off, which is calibration only.
- **Membranes:** in the proof they are flat colour: no view of the room behind, no glow.

Engine result ≈ 90 % of the Cycles hero, i.e. ≈ 6/10 of the concept reference (hero H1b scored 6–6.5).

**Fixed during H2:** proxy room R's south wall cut into the cornice pocket above H_02. In Cycles that hid the
problem; in the bake (and in Unity, which has no R) the pocket came out black. R now starts at 1.2 m behind the
wall, and H_02's charcoal reveal is 1.2 m deep.

## What must stay real-time (not in the atlas)

- **Membranes, all three states:**
  - sealed: flat slab;
  - connected: vellum with a glowing seam, plus the view of the connected room;
  - offline: grey vellum with ink lines.

  State changes at runtime. The "view through" should be an **interior-mapped / cubemap bake of the connected room** shown on the membrane (no portal rendering, GDD 11.1).
- **Lit and flashing parts:**
  - glow seams;
  - EXIT glow;
  - power lamps and cables (on / off);
  - door-frame selection flash and rejection flash (CONNECT / ROTATE);
  - tray plate (pressed);
  - labels.
- **The box:** it is movable, so it must not be baked. In this proof it is in the atlas, which is wrong for gameplay. It needs its own small texture plus a blob or real-time shadow. The player also casts no shadow on baked surfaces; options are a shadow-only directional light (URP shadowmask style) or blob shadows.
- **The exterior vista:** instanced cubes with the distance-haze shader (cheap), or a pre-rendered skybox for the far layers.

## H3: can a "Blender room compiler" do this for every non-rotating chapter-3 room?

**Yes, technically, with caveats.**

The hero is already fully procedural from room data: walls with fold lines, slits, corner folds, the cornice/vault/skylight from ring rules, and door frames from door data. A compiler would run per room:

1. room JSON
2. layout (walls, doors, windows, fixtures)
3. shell + vault + frames (seeded, with optional per-room art overrides)
4. bake
5. FBX + atlas
6. Unity import by the presentation layer

Collision stays with `LevelGameplayBuilder`; the only collider change is the proud door frames (numbers sent to the lead).

**Cost per room:**
- **Bake:** 4096/256 ≈ 8 min on the M3; 2048/128 ≈ 2 min.
- **Chapter rebake:** a 10-room chapter is 20–80 min. Cache per room by hash(room JSON + style version).
- **Requirement:** builds then need Blender on the build machine, or the atlases checked in (LFS, 3–8 MB per room).

**Memory:**
- A 4096 atlas is 22 MB per room. With 3–5 rooms loaded, that is 70–110 MB: fine on PC, too heavy as a default.
- **Recommended split** (also sharper):
  - a lighting-only lightmap at 1024–2048 (1.4–5.6 MB);
  - × a shared tileable paper albedo/fibre texture (one 1024 for all rooms; grain stays crisp, which the 7.6 mm bake cannot do);
  - × per-face tone in vertex colour.
- This needs the bake to be split into DIFFUSE light only (no colour) plus albedo, a small change to `bake_h2.py`.

**Triangles:** about 1.2 k per room plus about 2.5 k real-time parts. Not an issue.

**Rotatable cubes:**
- Their light changes when they rotate, so a bake is only valid if **every light that reaches the interior is attached to the shell**: the cube's own lamps, no windows (already forbidden), and doors closed or ignored.
- That matches the ROTATE design (shell-fixed lamps), so rotatables can be baked in shell space and stay correct after any turn.
- Relief inside rotatables must stay ≤ 3 cm, so their look comes from tone + shading-normal panels + bake, not deep folds.
- External sunlight through an open door into a rotatable would be wrong after a turn. That is minor; it can be accepted or faked with a real-time light.

**What stays real-time:** the list above, plus anything that moves or changes state, and the exterior.

**Risks:**
- **Doors change lighting:** opening or closing doors changes the bounce light, e.g. the orange spill. Ignore it; it is subtle.
- **Re-bake on every edit:** any layout change needs a re-bake, which is a tooling-latency cost.
- **Blender becomes a build dependency.**
- **Atlas seams:** need care, i.e. margins and ribbons drawn as lines.
- **Design effort:** the compiler gives every room the same grammar. Rooms the user wants to feel special still need per-room overrides (vault type, fold lines, skylight shape), about 0.5–1 h of art direction per room.

**Recommendation:** go, as the presentation path for non-rotating chapter-3 rooms:
- lighting-only lightmap + shared paper detail texture;
- membranes and state objects real-time;
- rotatable cubes baked in shell space with shell-only lights.

Next concrete step if approved:
- split the bake (lighting / albedo);
- an importer in the presentation layer that replaces `PaperPartRenderer` output for rooms that have a compiled bake;
- one room end-to-end in `Sandbox_Paper_01`.

## Room compiler v1 in the engine (2026-11-07, user decision: GO, atlases in the repo via LFS)

Images:
- `img/s15/H3_unity_vs_blender.jpg`: Unity real-time frames of Room_H in Sandbox_Paper_01, shown next to the Blender hero.
- `Screenshots/H3_unity_{a,b,c,d}.png`: the Unity frames on their own.

**Pipeline** (Blender runs only on the user's machine when a room is re-baked; builds never need it):

| Step | File | Output |
|---|---|---|
| room compile | `Tools/Blender/hero/compile_room.py <level.json> <roomId> [--res 2048] [--samples N]` | `Art/Compiled/<level>/<room>/Room.fbx` (objects `Shell` + `DoorFrame_<socket>_Baked`, UV0 = lightmap, vertex colour = per-face paper albedo), `Light.exr` (lighting only, half float), `manifest.json` |
| vista compile | `Tools/Blender/hero/vista_compile.py <level.json> [--pano 4096]` | `Art/Compiled/<level>/Vista/Pano.exr` (far layers, equirect HDR) + `Near.fbx` (70 open-fronted cube rooms) + manifest |
| shared fibre | `Tools/Blender/hero/fibre_texture.py` | `Art/Textures/TEX_PaperFibre.png` (1024, seamless) |
| cache key | `manifest.hash = sha256(level JSON, LF line endings + roomId + style version + hash of the compiler scripts)` | checked again in Unity (`CompiledRoom.HashOf`); stale or missing bake → Paper_v1 shell, with a warning |

**Unity side:**
- `Editor/CompiledPaperStyle.cs` wraps Paper_v1. `LevelPresentationBuilder.Create` maps Paper_v1 to `CompiledPaperStyle(PaperLevelStyle)`.
- Paper_v1 decorates the level unchanged. Then, for each non-rotating room with a valid bake, the wrapper:
  - hides Paper_v1's shell renderers (walls, floor, ceiling, window frames, vault, wall folds, its frames);
  - adds `CompiledShell` plus `DoorFrame_<socket>_Baked`. The baked frames are direct children of Geometry, so the CONNECT frame flash (`_BaseColor` property block) still finds them.
- The FBX axis fix-up is solved against the socket head bars: a 180° Y turn, mean error 0.9 m (= the head-bar offset). A failed solve falls back to Paper_v1.
- Level-wide, only when a compiled room exists:
  - **Membranes:** connected ones get the through-view material.
  - **Light and shadows:** the sun is aligned with the Blender sun, so real-time shadows (box, player shadow-only capsule) fall the same way as the baked light.
  - **Post volume:** `ArtVolume_Profile_PaperCompiled` (generated, gitignored) at priority 20: Neutral tonemapping, bloom, mild split-toning, −1 EV, contrast +22.
- **Vista:** for any paper level with a valid Vista bake, the panorama becomes the skybox (`Skybox/Panoramic`) and Near.fbx is drawn with `SHD_PaperVista`, replacing Paper_v1's PaperVista.

**Shaders** (hand-written HLSL):
- `SHD_PaperCompiled`: lightmap × vertex albedo × triplanar fibre (none on charcoal), real-time main-light shadow at 0.45 strength, `_BaseColor` flash tint; DepthOnly and DepthNormals passes so SSAO works.
- `SHD_PaperMembraneView`: box-projected cubemap of the partner room seen through the door-pair remap, plus vellum, Fresnel and glowing edges.
- `SHD_PaperVista`: sun + sky + the panorama's distance haze.

**Runtime:**
- `Rendering/MembraneThroughView.cs` captures each partner room once into a 256 cubemap (membranes hidden during the capture).
- It re-captures when a room's pose changes (ROTATE) and re-binds when a partner changes (CONNECT / Reset).
- It reads gameplay state and never changes it.

**Real-time, not baked:**
- membranes (three states plus the through-view);
- box (Paper_v1 crate, casts real-time shadows onto the bake);
- tray plate, EXIT, lamps and cables, labels;
- the player's shadow (shadow-only capsule);
- glass (clean pane with a soft rim; Paper_v1's mullion lines are not drawn in compiled rooms).

**Collision:** untouched. LevelGameplayBuilder owns it; the frames are visual only and stand proud of the flush frame colliders.

**Cost** (Room_H, M3):

| Item | Value |
|---|---|
| Room bake | 2048 lightmap: 128 spp 47 s (visible speckle: Cycles does not denoise bakes); **1024 spp 316 s (clean, used)** |
| Room geometry | 754 triangles (shell + 3 frames), 1 material |
| Lightmap | 2048² BC6H + mips = 5.6 MB GPU; `Light.exr` 9.9 MB in LFS |
| Vista bake | panorama 4096×2048 128 spp 71–121 s; Near.fbx 9 231 triangles, 1 material (3 submeshes) |
| Vista memory | panorama BC6H, no mips: 8 MB GPU (2.3 MB `Pano.exr` in LFS); far layer = 4 169 cubes for zero runtime triangles |
| Through-view | 256² ARGBHalf cubemap = 3.1 MB per captured room; 6 renders once at start and on CONNECT / ROTATE |
| Shared fibre | 1024² (BC4/BC1) < 1 MB |

The 60 fps vSync cost has **not** been measured in a build: the sandbox has no autoplay and gameplay code is not mine to change. It is expected to be lighter than Paper_v1, which drew more geometry and ran its own vista.

**Window:** Room_H east window = 5.4 × 2.6 m loggia, sill 0.25 m (user-approved).
- Data change in `Data/Levels/Sandbox_Paper_01.json`, checked first in isolation with `check_level_json.py`.
- The compiler reads the size and sill from the data, and the splay adapts to them.

**Invariants:** fingerprint pair from one snapshot of the shared tree. "base" = the same snapshot with only these changes reverted. Every level except Sandbox_Paper_01 is byte-identical; Sandbox_Paper_01 has presentation-only changes and 0 Collision lines (final run: 16 / 17 levels byte-identical; Sandbox_Paper_01 20 presentation lines, 0 Collision). EditMode 2764 / 2764.

## H3 v2: diagnosis of the Unity ↔ Blender gap (2026-11-07, after the user's 40–60 vs 80–90 read)

User verdict on `img/s15/H3_unity_vs_blender.jpg`: Blender 80–90, Unity 40–60. My earlier "85–90 %" was wrong. From now on: itemised differences only, no percentages.

Images:
- `img/s15/H3_ablation_v2.jpg`: ablation evidence.
- `img/s15/H3_unity_vs_blender_v2.jpg`: the four shots after the fixes, same layout as v1. The v1 sheets are kept.

### Difference list, v1 (before the fixes)

| Shot | Difference | Impact |
|---|---|---|
| all | **Tone mapping / grading**: URP Neutral + split-tone + contrast gave grey-beige whites, muddy shadows, pale orange. Blender uses AgX "Medium High Contrast" | **big** |
| a, b | **Light balance of the bake**: the bake scene had no exterior, so ≈ 0.7 EV more sky light reached the room. Faces sat in the shoulder of the curve → the folds read flat | **big** |
| all | **Bake noise**: Cycles does not denoise bakes; 128 spp left visible speckle | **big** (at 128 spp) / medium |
| a, d | Paper_v1's real-time objects: navy sealed slabs and dark crate frame dominate the frame; label plates about 3× the hero's | medium |
| b | Skylight shaft: the hero's bright sunlit / fill-lit edge glows are missing | medium |
| a, d | Charcoal frames show speckle (small atlas islands, little denoise effect) | small–medium |
| c | Paper_v1 glass drew dark mullion bars across the loggia (fixed in v1.1) | medium (fixed) |
| c | Near vista cubes lit by an analytic shader, flatter than Cycles; panorama a little hazier | small–medium |
| d | Through-view shows room R clearly through a blue vellum; the hero's vellum is a glowing white sheet (different design target, H_01 nest variant in Blender) | small |
| all | No view-dependent light (sheen / specular): tested in Blender by turning specular, sheen and SSS off. **Same image, so it does not matter here** | none |
| all | Fibre grain: visible in Unity, invisible in the 1080p Blender frames. Lowered and removed on charcoal | small |

### Ablation (each factor switched separately; evidence in `H3_ablation_v2.jpg`)

1. **Tone mapping.** Unity's raw linear HDR frame passed offline through Blender's own AgX view (same exposure +0.25) looks much closer to the hero than the Unity v1 frame (Neutral + grading).
   - So the post curve was the single biggest source.
   - Turning post off (no tone mapping) makes it clip and wash out.
2. **Light balance.** Rendering (not baking) the bake scene from the hero camera:
   - without the exterior: vault mean 207 / std 16 (hero: 181 / 21);
   - with the exterior cubes: 183 / 20.
   - The hero renders always had thousands of exterior cubes around the room; they occlude a large part of the sky dome. The bake scene did not.
   - Checked and ruled out:
     - the window size (old 3 × 1.6 m window: still 208 / 12);
     - sky strength (0.12 still flat);
     - sun direction or sun off (still flat);
     - the camera-only sky boost;
     - lost shading normals: a real bug, fixed, but a small effect.
3. **Post-process items:**
   - Fibre off: barely visible at 1080p.
   - Real-time shadow off: no visible change in these shots (no box / player in the sunlit areas).
   - Bloom off: very small change.
   - These three are not gap sources.

### Fixes (v2)

- **Exact Blender display transform in Unity**: `tools/agx_lut.py` bakes Blender's AgX MHC into a 32³ LUT (`Art/Textures/TEX_PaperAgX_LUT.png`).
  - Checked against Blender on a Unity HDR frame: **0.15 % mean / 0.8 % p99 error**.
  - `PaperLut.hlsl` is applied at the end of SHD_PaperCompiled / SHD_PaperVista / new SHD_PaperSky (panorama).
  - The paper volume now has tone mapping **off** (Paper_v1's own profile also uses none) plus bloom only.
  - Paper_v1's real-time objects keep their designed look.
  - A first polynomial AgX fit (1.1 % mean error) lifted the darks and was replaced.
- **Bake with the exterior present**: `compile_room.py` places the same exterior as `vista_compile.populate()` (it exists in game as Near.fbx + panorama) before baking. Not exported.
- **Bake noise**: 1024 spp + OpenImageDenoise in a separate Blender process after the bake (`tools/denoise_exr.py`). Room_H 2048: 606 s bake + 3 s denoise.
- **Shading normals kept** across the bake-time face deletion (bmesh dropped custom normals).
- **Paper_v1 real-time objects in compiled levels**: grey sealed slab (#8A8D92, hero), lighter crate faces, label plates ×0.6. These use material copies; Paper_v1's materials are untouched.

Result, v2 vs hero, luminance (5th / 50th / 95th percentile):

| Shot | Blender | Unity v1 | Unity v2 |
|---|---|---|---|
| a | 88 / 175 / 215 | 45 / 170 / 193 | 56 / 164 / 211 |
| b | 141 / 179 / 210 | (washed) | 141 / 170 / 201 |

The v2 dark end in (a) is lower than Blender's because Paper_v1's dark slabs, labels and crate are darker than the hero's props.

### What remains

1. **Shaft glow (b, medium)**: the hero's bright edges in the skylight shaft come from the fill light sitting inside the shaft.
   - In the bake they are weaker: the shaft faces are small in the atlas, and the denoise softens them.
   - Fix candidates: more texels for the shaft (per-object UV scale), or an emissive "light-well" strip baked as geometry.
2. **Charcoal speckle (a, d, small–medium)**: small islands with dark albedo.
   - Fix: give the frames their own higher-density islands (UV scale per material), or skip the fibre and bake at a higher sample count for those islands.
3. **Paper_v1 labels / crate / offline vellum (a, medium)**: still Paper_v1 designs, only recoloured.
   - The hero props would need their own real-time versions (small label tags, folded box).
   - The box is gameplay-coloured (`MovableBodyVisuals`), so it needs care.
4. **Vault warmth (a, b, small)**: Unity's vault reads slightly warmer than Blender's.
   - Likely the per-face albedo stored in 8-bit sRGB vertex colours plus the bake's indirect colour.
   - Fix: check the vertex-colour path, or store albedo per material instead.
5. **Glass (c, small)**: Paper_v1's glass mesh has mullion submeshes; with the clean pane they show as faint ghost lines. Fix: a compiled glass quad of my own.
6. **Near vista lighting (c, small)**: analytic, not baked.
   - Fix: bake the near cubes' lighting too (per-cube lightmap atlas, about 2 MB).

### What "bake + real-time" structurally cannot do, and the alternatives

- **View-dependent sheen / specular**: tested; the paper material is effectively diffuse, so nothing is lost here. If a later style needs it: an analytic GGX term from the sun direction in SHD_PaperCompiled, using a baked directional-dominant light (bake one more texture: dominant light direction).
- **Volumetric light shafts / haze inside rooms**: not in the bake; Unity would need a cheap screen-space god-ray pass or baked cone geometry (additive, camera-facing). Not needed for the current shots.
- **Moving occluders' contact shadows** (box, player): real-time shadow-only at 0.45 strength approximates them; a true AO from the box needs a small decal / blob (cheap) or screen-space AO on the paper renderer.
- **Light that changes with game state** (opening a door, ROTATE): the bake is static. State-driven changes stay real-time (membrane glow, lamps); a rotatable room bakes in shell space with shell-fixed lights.

Gates after v2: EditMode 2764 / 2764. Fingerprint pair (one snapshot, base = only these changes reverted): 16 / 17 levels byte-identical; Sandbox_Paper_01 33 presentation lines, 0 Collision.
