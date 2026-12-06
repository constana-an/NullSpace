# 2026-12-04 Unity scale handoff

Corrected the FBX file-unit export of 8 Snow Inn nature meshes and 10 wayfinding / Art_v2 meshes. The mesh, materials, pivots, and requested dimensions are unchanged. Blender roundtrip and original metric QA JSON match. In a separate Unity project copy all 18 matched authored bounds within 5 mm after placement reset the model root scale to the instance scale; this is an extra post-placement check. Ch6 has 625 and Entry 95 identical collision records before and after preview placement.

See `Screenshots/asset_scale_2026-12-04/` for Unity captures and import QA. Those are previews, not production placements. The C6 preview overlays new nature on some existing background pieces; use the dedicated exterior compiler review when actually replacing them. Review plate orientation, dynamic text and Art_v2 fixture placement before committing production scene entries. No scene JSON, gameplay, collider, portal colors, or .meta GUIDs were changed by this scale fix.

Next: compare the full C6 baked exterior candidate against the current yard, entry trail and mountains from at least three player-height views. Preserve authored gameplay blockers and silhouettes rather than stacking new trees onto the old compiled geometry.
