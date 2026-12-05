"""Chapter 6 §2.1 / §2.6: deterministic box sliding on ice floors (active with model: ch2 + rooms[].iceFloors[])."""
from dataclasses import dataclass
import math
import numpy as np

from beam_model import rigid_rotation
from physical_model import NORMAL, object_exit_position, v3
from pose24 import ALL24

OVERLAP_EPSILON = 1e-4
PLANE_TOLERANCE = 0.1
MIN_GROUND_DOT = 0.7
THRESHOLD_TOUCH = 1e-3


@dataclass(frozen=True, order=True)
class SlideLeg:
    source: str
    target: str
    center: tuple
    direction: tuple
    disarmed: tuple


@dataclass(frozen=True)
class IceLoop:
    legs: tuple[SlideLeg, ...]

    def doors(self):
        return [[leg.source, leg.target] for leg in self.legs]


def has_ice_floors(raw):
    return any(r.get('iceFloors') for r in (raw.get('rooms') or []))


def footprint_overlaps(c2, h2, rect):
    rc, rh = rect
    return (rh[0] + h2[0] - abs(c2[0] - rc[0]) > OVERLAP_EPSILON
            and rh[1] + h2[1] - abs(c2[1] - rc[1]) > OVERLAP_EPSILON)


def distance_on_ice(c2, h2, dir2, rects):
    """Exact port of IceSlideMath.DistanceOnIce: travel along dir2 until footprint leaves all rects."""
    if not rects:
        return 0.0
    k = 0 if abs(dir2[0]) >= abs(dir2[1]) else 1
    sign = 1.0 if dir2[k] > 0 else -1.0
    s = 0.0
    exact_reach = 0.0
    for guard in range(len(rects) + 1):
        at = (c2[0] + dir2[0] * s, c2[1] + dir2[1] * s)
        reach = s
        any_hit = False
        for rc, rh in rects:
            if not footprint_overlaps(at, h2, (rc, rh)):
                continue
            any_hit = True
            exit_d = sign * (rc[k] - at[k]) + rh[k] + h2[k]
            if s + exit_d > reach:
                reach = s + exit_d
        if not any_hit:
            return exact_reach if guard > 0 else 0.0
        exact_reach = reach
        if reach <= s + OVERLAP_EPSILON:
            return exact_reach
        s = reach - OVERLAP_EPSILON * 0.5
    return exact_reach


def snap_axis(vec, pose_matrix, up):
    """Port of IceSlideMath.SnapAxis: project perpendicular to up, snap onto dominant room axis."""
    up = np.asarray(up, float)
    up = up / np.linalg.norm(up)
    flat = np.asarray(vec, float) - up * float(np.dot(vec, up))
    if float(np.dot(flat, flat)) < 1e-8:
        return None
    best = None
    best_dot = 0.0
    for col in range(3):
        axis = pose_matrix[:, col]
        if abs(float(np.dot(axis, up))) > 0.5:
            continue
        d = float(np.dot(flat, axis))
        if abs(d) > abs(best_dot):
            best_dot = d
            best = axis
    if best is None:
        return None
    out = best * (1.0 if best_dot > 0 else -1.0)
    return out / np.linalg.norm(out)


def _thresholds_for_floor(room, c_local, sz_local):
    """Port of C# IceFloorLayout.Thresholds(RoomLayout) for Floor ice."""
    out = []
    t = room.t
    x0, x1 = c_local[0] - sz_local[0] * 0.5, c_local[0] + sz_local[0] * 0.5
    z0, z1 = c_local[2] - sz_local[2] * 0.5, c_local[2] + sz_local[2] * 0.5
    for door in room.doors:
        if door.standing or not door.upright_floor() or door.kind.lower() in ('cut', 'fold'):
            continue
        side = door.wall
        n = np.array(NORMAL[side], float)
        along_x = side in ('North', 'South')
        inner = float(np.dot(room.pivot + n * (room.size * 0.5), n))
        edge = (z1 if n[2] > 0 else -z0) if along_x else (x1 if n[0] > 0 else -x0)
        if abs(edge - inner) > THRESHOLD_TOUCH:
            continue
        along0, along1 = (x0, x1) if along_x else (z0, z1)
        lo = max(along0, door.offset - door.w * 0.5)
        hi = min(along1, door.offset + door.w * 0.5)
        if hi - lo <= THRESHOLD_TOUCH:
            continue
        depth = t  # the whole wall (C# IceFloorLayout.Thresholds)
        mid = (inner + depth * 0.5) * (n[2] if along_x else n[0])
        tc = np.array([(lo + hi) * 0.5, 0.0, mid]) if along_x else np.array([mid, 0.0, (lo + hi) * 0.5])
        tsz = np.array([hi - lo, 0.0, depth]) if along_x else np.array([depth, 0.0, hi - lo])
        out.append((tc, np.array([0.0, 1.0, 0.0]), tsz * 0.5))
    return out


class SlideHelper:
    def __init__(self, ch2):
        self.ch2 = ch2
        self.l = ch2.l
        self.room_patches = {}
        for rid, room in self.l.rooms.items():
            patches = []
            for fl in room.raw.get('iceFloors') or []:
                face = (fl.get('face') or 'Floor').capitalize()
                outward = np.array(NORMAL[face], float)
                inward = -outward
                plane = room.pivot + outward * (room.size * 0.5)
                c_raw = v3(fl['center'])
                c_local = c_raw + outward * float(np.dot(plane - c_raw, outward))
                sz_local = np.abs(v3(fl['size'])) * (1.0 - np.abs(outward))
                patches.append((c_local, inward, sz_local * 0.5))
                if face == 'Floor':
                    patches.extend(_thresholds_for_floor(room, c_local, sz_local))
            self.room_patches[rid] = patches

    def active_rects(self, state, rid, center, half):
        room = self.l.rooms[rid]
        pose = state.poses[self.l.room_index[rid]]
        matrix = ALL24[pose]
        up = -room.gravity
        axes = [i for i in range(3) if abs(up[i]) < 0.5]
        u_idx, w_idx = axes[0], axes[1]
        bottom_up = float(np.dot(center, up)) - half
        rects = []
        for c_local, n_local, half_local in self.room_patches.get(rid, ()):
            w_normal = matrix @ n_local
            if float(np.dot(w_normal, up)) <= MIN_GROUND_DOT:
                continue
            w_center = room.world_point(c_local, pose)
            if abs(float(np.dot(w_center, up)) - bottom_up) > PLANE_TOLERANCE:
                continue
            w_half = np.abs(matrix) @ half_local
            rects.append(((float(w_center[u_idx]), float(w_center[w_idx])),
                          (float(w_half[u_idx]), float(w_half[w_idx]))))
        return rects, u_idx, w_idx

    def is_on_ice(self, state, rid, center, half):
        rects, u_idx, w_idx = self.active_rects(state, rid, center, half)
        c2 = (float(center[u_idx]), float(center[w_idx]))
        return any(footprint_overlaps(c2, (half, half), r) for r in rects)

    def _collider_distance(self, colliders, center, half, direction, up):
        from ch2_model import MAX_STEP_OVER, cast_distance, overlaps
        up_idx = int(np.argmax(np.abs(up)))
        up_sign = 1.0 if up[up_idx] > 0 else -1.0
        bottom_up = float(center[up_idx] * up_sign) - half
        lift_start = center + up * 0.02
        best = math.inf
        for _, _, lo, hi, _ in colliders:
            d = cast_distance(lift_start, half, direction, lo, hi)
            if not math.isfinite(d):
                continue
            c_top = float(hi[up_idx] if up_sign > 0 else -lo[up_idx])
            c_bot = float(lo[up_idx] if up_sign > 0 else -hi[up_idx])
            if c_top <= bottom_up + MAX_STEP_OVER + 1e-4 and c_bot >= bottom_up - 0.1:
                step_lift = max(0.02, c_top - bottom_up + 1e-3)
                probe = center + direction * (d + 1e-3) + up * step_lift
                if not any(overlaps(probe, max(0.005, half - 1e-4), l2, h2) for _, _, l2, h2, _ in colliders):
                    continue
            if d < best:
                best = d
        return best

    def _support_distance(self, colliders, center, half, direction, up, u_idx, w_idx):
        up_idx = int(np.argmax(np.abs(up)))
        up_sign = 1.0 if up[up_idx] > 0 else -1.0
        bottom_up = float(center[up_idx] * up_sign) - half
        support_rects = []
        for _, _, lo, hi, _ in colliders:
            c_top = float(hi[up_idx] if up_sign > 0 else -lo[up_idx])
            c_bot = float(lo[up_idx] if up_sign > 0 else -hi[up_idx])
            if abs(c_top - bottom_up) <= PLANE_TOLERANCE and c_bot <= bottom_up + 0.05:
                support_rects.append((
                    (float(lo[u_idx] + hi[u_idx]) * 0.5, float(lo[w_idx] + hi[w_idx]) * 0.5),
                    (float(hi[u_idx] - lo[u_idx]) * 0.5, float(hi[w_idx] - lo[w_idx]) * 0.5),
                ))
        c2 = (float(center[u_idx]), float(center[w_idx]))
        dir2 = (float(direction[u_idx]), float(direction[w_idx]))
        return distance_on_ice(c2, (half, half), dir2, support_rects)

    def _next_door(self, state, bid, rid, center, size, direction, disarmed):
        partners = self.l.partners(state)
        best = None
        for sid in self.l.by_room[rid]:
            fr = self.l.frame(state, sid)
            if float(np.dot(direction, fr['normal'])) <= 0.5:
                continue
            d_cross = float(np.dot(fr['center'] - center, fr['normal']))
            if d_cross <= 0.0:
                continue
            if not self.ch2.on_door_side(state, sid, center):
                continue
            if not self.ch2.open_for_box(state, bid, sid, disarmed):
                continue
            crossing = self.ch2.box_crossing(state, sid, center, size)
            if crossing is None:
                continue
            b = partners.get(sid)
            if not b:
                continue
            target = self.l.frame(state, b)
            if size > min(target['w'], target['h']) + 0.002:
                continue
            if best is None or d_cross < best[0]:
                best = (d_cross, sid, b, fr, target, crossing)
        return best

    def slide_from(self, state, bid, rid, center, direction, disarmed):
        """Run deterministic ice slide from (rid, center, direction). Returns (next_state, events)."""
        size = self.l.objects[bid].get('size', 1)
        half = size * 0.5
        start_center = center.copy()
        events = []
        doors_crossed = []
        legs = []
        seen = {}

        while True:
            key = (rid, tuple(np.round(center, 5)), tuple(np.round(direction, 3)), frozenset(disarmed))
            if key in seen:
                cycle = tuple(legs[seen[key]:])
                # Anchor at a canonical rotation so either entry into the same loop gives one box spot.
                loop = IceLoop(min(cycle[i:] + cycle[:i] for i in range(len(cycle))))
                events.append(dict(box=bid, iceLoop=loop.doors()))
                return self.ch2.place(state, bid, loop, ()), events
            seen[key] = len(legs)

            room = self.l.rooms[rid]
            up = -room.gravity
            rects, u_idx, w_idx = self.active_rects(state, rid, center, half)
            c2 = (float(center[u_idx]), float(center[w_idx]))
            dir2 = (float(direction[u_idx]), float(direction[w_idx]))
            d_ice = distance_on_ice(c2, (half, half), dir2, rects)
            if d_ice <= 0.0:
                break

            colliders = list(self.ch2.colliders(state, rid, bid, player=False, disarmed=disarmed, center=center))
            d_col = self._collider_distance(colliders, center, half, direction, up)
            d_sup = self._support_distance(colliders, center, half, direction, up, u_idx, w_idx)
            d_stop = min(d_ice, d_col, d_sup)

            door_hit = self._next_door(state, bid, rid, center, size, direction, disarmed)
            if door_hit is None:
                # ObjectTraversal.Clamp (SYS-15): without an open door ahead the room clamp holds the box inside the
                # interior, before it reaches a solid membrane in the middle of the wall.
                world_half = np.abs(ALL24[state.poses[self.l.room_index[rid]]]) @ (room.size / 2)
                d_stop = min(d_stop, max(0.0, float(np.dot(world_half, np.abs(direction))) - half
                                         - float(np.dot(center - room.pos - room.pivot, direction))))
            if door_hit is not None and door_hit[0] <= d_stop + 1e-6:
                d_cross, sid, b, fr, target, crossing = door_hit
                if self.ch2.exit_blockers(state, b, bid):
                    # Runtime: held where the step that would have crossed began (at most one step short of the plane).
                    center = center + direction * d_cross
                    events.append(dict(box=bid, source=sid, target=b, reason='ExitBlocked', automatic=True))
                    break
                arrival = object_exit_position(fr, target, crossing, size)
                target_rid = self.l.doors[b].room.rid
                events.append(dict(box=bid, source=sid, target=b, automatic=True, arrival=arrival.tolist()))
                doors_crossed.append([sid, b])
                legs.append(SlideLeg(sid, b, key[1], key[2], tuple(sorted(disarmed))))
                disarmed = self.ch2.rearm(state, bid, arrival, set(disarmed) | {b})
                target_pose = state.poses[self.l.room_index[target_rid]]
                new_dir = snap_axis(rigid_rotation(fr, target) @ direction,
                                    ALL24[target_pose], -self.l.rooms[target_rid].gravity)
                rid = target_rid
                center = arrival
                if new_dir is None or not self.is_on_ice(state, rid, center, half):
                    break
                direction = new_dir
                continue

            center = center + direction * d_stop
            break

        next_state = self.ch2.settle_box(state, bid, rid, center, disarmed, events)
        final_center = self.ch2.position(bid, next_state.boxes[self.l.box_ids.index(bid)])
        if doors_crossed or float(np.linalg.norm(final_center - start_center)) > 1e-4:
            events.append(dict(box=bid, slide={'from': start_center.tolist(), 'to': final_center.tolist(), 'doors': doors_crossed}))
        return next_state, events

    def after_connect(self, state, events):
        partners = self.l.partners(state)
        for bid, spot in zip(self.l.box_ids, state.boxes):
            if not isinstance(spot, IceLoop):
                continue
            # If one edit breaks several legs, resolve from the first changed
            # leg in canonical order. The loop spot has no time or phase.
            leg = next((leg for leg in spot.legs if partners.get(leg.source) != leg.target), None)
            if leg is None:
                continue
            rid = self.l.doors[leg.source].room.rid
            state, slid = self.slide_from(state, bid, rid, np.array(leg.center), np.array(leg.direction),
                                          frozenset(leg.disarmed))
            events.extend(slid)
        return state

    def after_push(self, state, bid, old_spot, new_spot):
        rid = self.l.spots[bid][new_spot]['room']
        old_pos = self.ch2.position(bid, old_spot)
        new_pos = self.ch2.position(bid, new_spot)
        half = self.l.objects[bid].get('size', 1) * 0.5
        if not self.is_on_ice(state, rid, new_pos, half):
            return state, []
        pose = state.poses[self.l.room_index[rid]]
        direction = snap_axis(new_pos - old_pos, ALL24[pose], -self.l.rooms[rid].gravity)
        if direction is None:
            return state, []
        i = self.l.box_ids.index(bid)
        return self.slide_from(state, bid, rid, new_pos, direction, state.disarmed[i])

    def after_box_via(self, state, bid, source_sid, target_sid, arrival):
        """§2.6: a push through a door that ends on the far side's ice slides on there (MovableBody.ArriveAt); whether
        the near side is ice does not matter."""
        half = self.l.objects[bid].get('size', 1) * 0.5
        target_rid = self.l.doors[target_sid].room.rid
        if not self.is_on_ice(state, target_rid, arrival, half):
            return None, []
        fr = self.l.frame(state, source_sid)
        target = self.l.frame(state, target_sid)
        target_pose = state.poses[self.l.room_index[target_rid]]
        direction = snap_axis(rigid_rotation(fr, target) @ fr['normal'],
                              ALL24[target_pose], -self.l.rooms[target_rid].gravity)
        if direction is None:
            return None, []
        i = self.l.box_ids.index(bid)
        disarmed = self.ch2.rearm(state, bid, arrival, set(state.disarmed[i]) | {target_sid})
        return self.slide_from(state, bid, target_rid, arrival, direction, disarmed)
