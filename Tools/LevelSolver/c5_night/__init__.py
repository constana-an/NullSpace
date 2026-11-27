"""Night line of Level_C5_Monument (contract Documentation/Architecture/Ch5_Night_Amendment.md, design
Documentation/GDD/c5/Level_C5_Night_v0.1.md §3). One module per zone so the zones can be worked on in parallel:
each module's `apply(rooms, extra, night)` adds that zone's night content and touches nothing else.

  rooms : {roomId: room dict} as built by gen_c5_monument (fixtures / apertures may be appended or edited
          only for rooms of the module's own zone)
  extra : gen_c5_monument.EXTRA (level-level lists: figures, shadowSurfaces, pits, ...); append only
  night : {'nightStars': [...], 'nightGoal': None | {...}}; append your zone's star (at most one per zone)

Rules for every zone module: daytime content, geometry and par do not change; every night figure / surface carries
`time`; new fixtures keep the room gaps and door trigger zones (gen self_check); see contract §3-§5.
"""
from . import zone_s, zone_h, zone_w, zone_e, zone_d, zone_n

ZONE_MODULES = (zone_s, zone_h, zone_w, zone_e, zone_d, zone_n)


def apply_all(rooms, extra, night):
    for m in ZONE_MODULES:
        m.apply(rooms, extra, night)
