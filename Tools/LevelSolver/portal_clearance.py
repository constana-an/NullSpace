#!/usr/bin/env python3
"""Portal-door clearance (chapter 4 stage 3 audit, 2026-11-15): can the player actually *leave* through a teleport
door whose wall or slab backs onto another room?

Runtime facts this models (read from the code, not assumed):
- The trigger plane is the wall / slab centre plane (`DoorFrame.Center`, GreyboxRoomSolver: membrane at
  `normalDistance = size/2 + t/2`). `DoorTraversalSolver.HasCrossed` fires when a body point goes from behind the plane
  to on / after it. For an incompatible crossing that point is the capsule centre; for a seamless (gravity-compatible)
  one it is the eye (`DoorTraversalController.TryTriggerRoom`), which for a wall door is at the centre's depth and for
  a floor hatch is 0.75 m above the centre (the body has to sink 1.65 m + t/2 below the floor before it fires).
- Wall doors require the centre inside the opening shrunk by the radius; hatches only the axis (#39).
- So at the moment of crossing the capsule (r 0.35, h 1.8) pokes r − t/2 = 0.225 m past the outer face of a 0.25 m
  wall. `PlayerMotor` stops a capsule half a skin (0.01 m) short of any collider (`CastCapsule`). If another room's
  shell — wall, slab, window glass, or the membrane of a door that is sealed at that moment — is in that space, the
  body is stopped before its trigger point reaches the plane: the door can never be used to leave.
- Arrival is not affected: the exit box (`GetExitBox`) lies inside the target room.

What counts as clear behind the opening: the membrane of this door's *permanent* partner (a Fixed <-> Fixed initial
link; such links never change), an open doorway (`cuts` with `"open": true`). Everything else from other rooms is an
obstacle, including the membrane of a Reconfigurable / Fold socket (sealed whenever it is linked elsewhere) and an
uncut Cut panel.

Which doors: Fixed doors with an initial connection, every Reconfigurable and Fold socket (not locked Fixed pairs,
not Cut sockets — those are real openings). A door is checked in every reachable pose of its room in which it is
departable (LowWall / FloorHatch), against every reachable pose of each rotatable neighbour.

`violations(level)` returns one record per (door, pose) that is departable but blocked; `table(level)` returns every
checked (door, pose) with its clearance. Usage: python3 portal_clearance.py <level.json> [--all]
"""
import json
import sys

import numpy as np

import physical_model as pm
from pose24 import ALL24, turn

SKIN_GAP = 0.01        # PlayerMotor keeps half a skin (skinWidth 0.02) between the capsule and any collider
HEIGHT = 1.8           # PlayerTuning.height
EYE_OVER_CENTRE = pm.EYE - HEIGHT / 2   # 0.75: eye above the capsule centre
STEP = 0.05            # sampling of the body position inside the opening


def reachable_poses(room):
    if not room.axes:
        return [room.pose]
    seen, todo = {room.pose}, [room.pose]
    while todo:
        p = todo.pop()
        for axis in room.axes:
            for direction in (1, -1):
                q = turn(p, axis, direction)
                if q not in seen:
                    seen.add(q)
                    todo.append(q)
    return sorted(seen)


def _point_box_distance(points, lo, hi):
    d = np.maximum(np.maximum(lo[None, :] - points, points - hi[None, :]), 0.0)
    return np.sqrt((d * d).sum(axis=1))


def _capsule_clear(a, b, boxes):
    """Minimum distance from the capsule axis a-b (sampled) to any box, minus the radius."""
    pts = a[None, :] + np.linspace(0.0, 1.0, 23)[:, None] * (b - a)[None, :]
    best = np.inf
    for lo, hi in boxes:
        best = min(best, float(_point_box_distance(pts, lo, hi).min()))
    return best - pm.RADIUS


def _zone_of(level):
    return {rid: z['id'] for z in level.get('zones') or [] for rid in z.get('rooms') or []}


def _partners(level, model, door):
    """Possible partner sockets: the initial Fixed partner, or every same-kind socket of the same zone."""
    kind = door.kind.lower()
    if kind == 'fixed':
        for c in level.get('connections') or []:
            if door.sid in (c['a'], c['b']):
                return [c['b'] if c['a'] == door.sid else c['a']]
        return []
    zone = _zone_of(level)
    mine = zone.get(door.room.rid)
    return [s for s, d in model.doors.items() if s != door.sid and d.kind.lower() == kind
            and zone.get(d.room.rid) == mine]


def _permanent_partner(level, model, door):
    if door.kind.lower() != 'fixed':
        return None
    for c in level.get('connections') or []:
        if door.sid in (c['a'], c['b']):
            other = c['b'] if c['a'] == door.sid else c['a']
            if model.doors[other].kind.lower() == 'fixed':
                return other
    return None


def _open_doorways(level):
    out = set()
    for pr in level.get('cuts') or []:
        if pr.get('open'):
            out |= {pr['a'], pr['b']}
    return out


def _candidate_doors(level, model):
    linked = {s for c in level.get('connections') or [] for s in (c['a'], c['b'])}
    for sid, d in model.doors.items():
        k = d.kind.lower()
        if k == 'cut':
            continue
        if k == 'fixed' and sid not in linked:
            continue          # locked pair (unconnected Fixed): never a doorway
        yield d


def _seamless_possible(level, model, door, pose):
    fr = door.frame(pose)
    for other in _partners(level, model, door):
        od = model.doors[other]
        for q in reachable_poses(od.room):
            if od.room is door.room:
                q = pose
            from beam_model import gravity_compatible
            if gravity_compatible(fr, od.frame(q), door.room.gravity, od.room.gravity):
                return True
            if od.room is door.room:
                break
    return False


def _obstacles(model, level, door, pose_of):
    """World AABBs of colliders behind the portal: other rooms' shells, plus (for a standing-door face) the same
    room's colliders on the far side of the panel (excluding the floor and the standing door's own membranes)."""
    keep_open = _open_doorways(level)
    partner = _permanent_partner(level, model, door)
    if partner:
        keep_open.add(partner)
    fr = door.frame(pose_of.get(door.room.rid)) if door.standing else None
    n = fr['normal'] if fr is not None else None
    c_n = float(np.dot(fr['center'], n)) if fr is not None else None
    out = []
    for room in model.rooms:
        if room is door.room:
            if not door.standing:
                continue
            for kind, name, lo, hi, sid in room.boxes(pose_of.get(room.rid)):
                if name == 'Floor' or sid in door.standing_sids:
                    continue
                if kind == 'membrane' and sid in keep_open:
                    continue
                max_n = float(np.dot(np.where(n > 0, hi, lo), n))
                if max_n <= c_n - fr['thickness'] / 2 + 1e-4:
                    continue
                out.append((lo - SKIN_GAP, hi + SKIN_GAP, room.rid, name, sid))
            continue
        for kind, name, lo, hi, sid in room.boxes(pose_of.get(room.rid)):
            if kind == 'membrane' and sid in keep_open:
                continue
            out.append((lo - SKIN_GAP, hi + SKIN_GAP, room.rid, name, sid))
    return out


def door_clearance(model, level, door, pose, pose_of=None):
    """Best clearance (m, > 0 = the body can reach its trigger plane) over body positions inside the opening, and the
    obstacle that limits the best position. None if the door is not departable in this pose."""
    cls = door.door_class(pose)
    if cls not in ('LowWall', 'FloorHatch'):
        return None
    pose_of = dict(pose_of or {})
    pose_of[door.room.rid] = pose
    fr = door.frame(pose)
    g = door.room.gravity
    up = -g
    n, right, dup = fr['normal'], fr['right'], fr['up']
    obstacles = _obstacles(model, level, door, pose_of)
    # Only boxes near the opening matter.
    reach = 2.5
    near = [(lo, hi, rid, name, sid) for lo, hi, rid, name, sid in obstacles
            if np.all(hi > fr['center'] - reach) and np.all(lo < fr['center'] + reach)]
    seamless = _seamless_possible(level, model, door, pose)
    trigger_over_centre = EYE_OVER_CENTRE if (seamless and cls == 'FloorHatch') else 0.0
    best = (-np.inf, None)
    if cls == 'LowWall':
        # lateral axis in the door plane perpendicular to gravity; vertical = up
        lat = right if abs(np.dot(right, g)) < 0.5 else dup
        lat_half = (fr['w'] if lat is right else fr['h']) / 2
        v_half = abs(np.dot(dup, g)) * fr['h'] / 2 + abs(np.dot(right, g)) * fr['w'] / 2
        lowest = fr['center'] - up * v_half
        sill_slack = 2 * v_half - HEIGHT
        lats = np.arange(-(lat_half - pm.RADIUS), lat_half - pm.RADIUS + 1e-9, STEP)
        feet = np.arange(0.0, max(0.0, sill_slack) + 1e-9, STEP) if sill_slack > 0 else [0.0]
        for a in lats:
            for f in feet:
                centre = lowest + up * (f + HEIGHT / 2) + lat * a      # centre on the trigger plane
                p0 = centre - up * (HEIGHT / 2 - pm.RADIUS)
                p1 = centre + up * (HEIGHT / 2 - pm.RADIUS)
                c = _capsule_clear(p0, p1, [(lo, hi) for lo, hi, *_ in near])
                if c > best[0]:
                    best = (c, None)
    else:
        # floor hatch: the body drops feet first; the trigger point (centre, or eye if seamless) reaches the plane
        half_r, half_u = fr['w'] / 2, fr['h'] / 2
        for a in np.arange(-(half_r - pm.RADIUS), half_r - pm.RADIUS + 1e-9, STEP):
            for b in np.arange(-(half_u - pm.RADIUS), half_u - pm.RADIUS + 1e-9, STEP):
                centre = fr['center'] + right * a + dup * b - up * trigger_over_centre
                p0 = centre - up * (HEIGHT / 2 - pm.RADIUS)
                p1 = centre + up * (HEIGHT / 2 - pm.RADIUS)
                c = _capsule_clear(p0, p1, [(lo, hi) for lo, hi, *_ in near])
                if c > best[0]:
                    best = (c, None)
    # name the obstacle nearest to the best body position's capsule (for messages)
    clearance = best[0]
    blocker = None
    if clearance <= 0:
        # report the obstacle that intrudes deepest into the space just behind the opening
        depth = pm.RADIUS - fr['thickness'] / 2 + trigger_over_centre + 0.02
        probe_c = fr['center'] + n * (fr['thickness'] / 2 + depth / 2)
        half = np.abs(right) * fr['w'] / 2 + np.abs(dup) * fr['h'] / 2 + np.abs(n) * depth / 2
        lo_p, hi_p = probe_c - half, probe_c + half
        vol = []
        for lo, hi, rid, name, sid in near:
            ov = np.clip(np.minimum(hi, hi_p) - np.maximum(lo, lo_p), 0, None)
            if np.all(ov > 0):
                vol.append((float(np.prod(ov)), rid, name, sid))
        if vol:
            vol.sort(reverse=True)
            blocker = vol[0][1:]
    return dict(socket=door.sid, room=door.room.rid, pose=pose, cls=cls, seamless=seamless,
                trigger='eye' if trigger_over_centre else 'centre', clearance=round(float(clearance), 4),
                blocker=blocker)


def table(level, path=None):
    model = pm.LevelModel(level)
    rot_rooms = [r for r in model.rooms if r.axes]
    rows = []
    for door in _candidate_doors(level, model):
        poses = reachable_poses(door.room)
        # static doors next to a rotatable room: check against each pose of that room
        neighbour_sets = [{}]
        if not door.room.axes:
            fr = door.frame(door.room.pose)
            for rr in rot_rooms:
                lo, hi = rr.outer_bounds()
                if np.all(hi > fr['center'] - 2.5) and np.all(lo < fr['center'] + 2.5):
                    neighbour_sets = [{rr.rid: q} for q in reachable_poses(rr)]
        for pose in poses:
            for npose in neighbour_sets:
                rec = door_clearance(model, level, door, pose, npose)
                if rec is None:
                    continue
                rec['neighbour_pose'] = npose
                rows.append(rec)
    return rows


_CACHE = {}


def violations(level):
    key = json.dumps(level, sort_keys=True)
    if key not in _CACHE:
        _CACHE.clear()
        _CACHE[key] = [r for r in table(level) if r['clearance'] <= 0]
    return _CACHE[key]


def _clearance_with(model, level, door, pose, pose_of, membranes):
    """Clearance when only solid / glass boxes plus the named neighbour membranes are obstacles."""
    pose_of = dict(pose_of or {})
    pose_of[door.room.rid] = pose
    saved = _obstacles

    def only(model_, level_, door_, pose_of_):
        return [o for o in saved(model_, level_, door_, pose_of_) if o[3] != 'mem' or o[4] in membranes]
    globals()['_obstacles'] = only
    try:
        return door_clearance(model, level, door, pose, pose_of)
    finally:
        globals()['_obstacles'] = saved



def blocking_profile(level):
    """{(socket, own pose, neighbour pose key): (solid_blocked, frozenset(membrane sids that block when sealed))} for
    every candidate door / departable pose. Membranes of cut panels count as membranes (open once cut)."""
    model = pm.LevelModel(level)
    rot_rooms = [r for r in model.rooms if r.axes]
    out = {}
    for door in _candidate_doors(level, model):
        neighbour_sets = [{}]
        if not door.room.axes:
            fr = door.frame(door.room.pose)
            for rr in rot_rooms:
                lo, hi = rr.outer_bounds()
                if np.all(hi > fr['center'] - 2.5) and np.all(lo < fr['center'] + 2.5):
                    neighbour_sets = [{rr.rid: q} for q in reachable_poses(rr)]
        for pose in reachable_poses(door.room):
            for npose in neighbour_sets:
                base = _clearance_with(model, level, door, pose, npose, frozenset())
                if base is None:
                    continue
                key = (door.sid, pose, tuple(sorted(npose.items())))
                if base['clearance'] <= 0:
                    out[key] = (True, frozenset())
                    continue
                full = door_clearance(model, level, door, pose, npose)
                if full['clearance'] > 0:
                    out[key] = (False, frozenset())
                    continue
                # which neighbour membranes block on their own
                pose_of = dict(npose)
                pose_of[door.room.rid] = pose
                cands = {o[4] for o in _obstacles(model, level, door, pose_of) if o[4] and
                         np.all(o[1] > door.frame(pose)['center'] - 2.5) and np.all(o[0] < door.frame(pose)['center'] + 2.5)}
                blocking = frozenset(s for s in cands
                                     if _clearance_with(model, level, door, pose, npose, {s})['clearance'] <= 0)
                out[key] = (False, blocking or frozenset(cands))
    return out


def apply_physical_filter(lv, level):
    """Wrap a solve.Level's `traversable` so a player departure through a door is refused when, in that state, the
    space behind it is blocked: by another room's solid shell, or by the membrane of a socket that is not open (open =
    connected and powered, or a cut pair that is cut / open). Returns the profile used."""
    profile = blocking_profile(level)
    rot = [r for r in lv.rooms.values() if r.axes] if isinstance(lv.rooms, dict) else []
    plain = lv.traversable

    def traversable(state, a, b, body='player', *args, **kw):
        if body == 'player':
            d = lv.doors[a]
            pose = state.poses[lv.room_index[d.room.rid]]
            npose = ()
            if not d.room.axes:
                for (sid, p, nk) in [k for k in profile if k[0] == a and k[1] == pose]:
                    if nk:
                        rid = nk[0][0]
                        npose = ((rid, state.poses[lv.room_index[rid]]),)
                    break
            entry = profile.get((a, pose, npose))
            if entry is not None:
                solid, mems = entry
                if solid:
                    return False
                if mems:
                    partners = lv.partners(state)
                    powered = lv.powered(state)
                    for s in mems:
                        if not (s in partners and s in powered):
                            return False
        return plain(state, a, b, body, *args, **kw)
    lv.traversable = traversable
    return profile


def describe(level_id, r):
    who = f"blocked by {r['blocker'][0]} ({r['blocker'][1]}" + (f" {r['blocker'][2]}" if r['blocker'][2] else '') + ')' \
        if r['blocker'] else 'blocked'
    pose = f" pose {r['pose']}" if r['pose'] else ''
    npose = ''.join(f" ({k} pose {v})" for k, v in (r.get('neighbour_pose') or {}).items())
    return (f"Level '{level_id}': door '{r['socket']}' in room '{r['room']}'{pose}{npose} ({r['cls']}, trigger on the "
            f"{r['trigger']}) cannot be left: {who}; best capsule clearance {r['clearance']:.3f} m "
            f"(needs > 0 to reach the trigger plane)")


def main():
    show_all = '--all' in sys.argv
    rc = 0
    for path in [a for a in sys.argv[1:] if not a.startswith('--')]:
        level = json.load(open(path))
        rows = table(level)
        bad = [r for r in rows if r['clearance'] <= 0]
        print(f"{'FAIL' if bad else 'OK  '} {path}: {len(rows)} departable (door, pose) checked, {len(bad)} blocked")
        for r in (rows if show_all else bad):
            print('   ', describe(level.get('levelId'), r) if r['clearance'] <= 0 else
                  f"{r['socket']:<22} {r['room']:<6} pose {r['pose']:>2} {r['cls']:<10} {r['trigger']:<6} "
                  f"clear {r['clearance']:.3f} {r.get('neighbour_pose') or ''}")
        rc |= bool(bad)
    sys.exit(rc)


if __name__ == '__main__':
    main()
