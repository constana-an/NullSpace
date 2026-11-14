#!/usr/bin/env python3
"""Ch3-aware offline checks around Tools/LevelSolver/check_level_json.py (which predates Fold/Cut/apertures/sensors)."""
import sys, json, copy, io, contextlib
HERE = __import__('pathlib').Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import numpy as np
import check_level_json as C
from physical_model import Room, NORMAL, TANGENT

NEW_TRIGGERS = {'FoldPanelSpotted', 'CutLineSpotted'}; NEW_SHOWS = {'Fold', 'Cut'}

def projected(d):
    p = copy.deepcopy(d)
    for r in p['rooms']:
        for dr in r['doors']:
            if dr.get('kind') in ('Fold', 'Cut'): dr['kind'] = 'Fixed'
    p['hints'] = [h for h in p.get('hints', []) if h['on'] not in NEW_TRIGGERS and h['show'] not in NEW_SHOWS]
    return p

def face_rect_of_box(side, lo, hi):
    if side in ('Ceiling', 'Floor'): return (lo[0], lo[2], hi[0], hi[2])
    if side in ('North', 'South'): return (lo[0], lo[1], hi[0], hi[1])
    return (lo[2], lo[1], hi[2], hi[1])

def overlaps(a, b): return a[0] < b[2] and a[2] > b[0] and a[1] < b[3] and a[3] > b[1]

def door_cut(room, d):
    """Room-local AABB of DoorCut (GreyboxRoomSolver.DoorCut)."""
    t = room.t; s = room.size
    f = 0.0 if d.kind.lower() in ('fold', 'cut') else d.raw.get('frameThickness', 0.15)
    if d.hatch:
        y = s[1] + t / 2 if d.wall == 'Ceiling' else -t / 2
        up = d.local_up(); across = abs(np.cross(up, [0, 1, 0]))
        hx = (abs(up[0]) * d.h + across[0] * d.w) / 2 + f; hz = (abs(up[2]) * d.h + across[2] * d.w) / 2 + f
        c = np.array([d.offset, y, d.offsetZ]); h = np.array([hx, t / 2, hz])
        return c - h, c + h
    mn_a, mx_a, mn_v, mx_v = d.wall_opening_box()
    tan = np.array(TANGENT[d.wall], float); n = np.array(NORMAL[d.wall], float)
    nd = (s[2] if d.wall in ('North', 'South') else s[0]) / 2 + t / 2
    lo = tan * mn_a + n * nd - abs(n) * t / 2 + np.array([0, mn_v, 0])
    hi = tan * mx_a + n * nd + abs(n) * t / 2 + np.array([0, mx_v, 0])
    lo2, hi2 = np.minimum(lo, hi), np.maximum(lo, hi)
    # tangent component: lo uses mn_a, hi uses mx_a; fix normal axis
    return lo2, hi2

def trigger_zone(room, d):
    lo, hi = door_cut(room, d)
    inward = -np.array(NORMAL[d.wall], float)
    lo, hi = lo.copy(), hi.copy()
    for i in range(3):
        if inward[i] > 0: hi[i] += 0.8
        elif inward[i] < 0: lo[i] -= 0.8
    return lo, hi

def check(d):
    errs = []
    for r in d['rooms']:
        room = Room(r); s = room.size; rid = r['roomId']
        rot = bool((r.get('rotation') or {}).get('allowedAxes'))
        def face_box(side):
            lo = np.array([-s[0] / 2, 0, -s[2] / 2]); hi = np.array([s[0] / 2, s[1], s[2] / 2])
            return face_rect_of_box(side, lo, hi)
        aps = r.get('apertures', [])
        for a in aps:
            side = a['wall']; sz = a.get('size', 1.2)
            if not 0.6 <= sz <= 2.2: errs.append(f"{rid}/{a['id']}: size")
            v = a.get('offsetZ', 0) if side in ('Ceiling', 'Floor') else a.get('elevation', 0)
            rect = (a.get('offset', 0) - sz / 2, v - sz / 2, a.get('offset', 0) + sz / 2, v + sz / 2)
            fb = face_box(side)
            if not (rect[0] >= fb[0] and rect[2] <= fb[2] and rect[1] >= fb[1] and rect[3] <= fb[3]): errs.append(f"{rid}/{a['id']}: does not fit face")
            for dd in room.doors:
                if dd.wall == side and overlaps(rect, face_rect_of_box(side, *door_cut(room, dd))): errs.append(f"{rid}/{a['id']}: overlaps door {dd.sid}")
            for b in aps:
                if b is not a and b['wall'] == side:
                    vb = b.get('offsetZ', 0) if side in ('Ceiling', 'Floor') else b.get('elevation', 0); sb = b.get('size', 1.2)
                    if overlaps(rect, (b.get('offset', 0) - sb / 2, vb - sb / 2, b.get('offset', 0) + sb / 2, vb + sb / 2)): errs.append(f"{rid}/{a['id']}: overlaps aperture {b['id']}")
            for w in r.get('windows', []):
                if w['wall'] == side:
                    wr = (w.get('offset', 0) - w['width'] / 2, w.get('elevation', 0), w.get('offset', 0) + w['width'] / 2, w.get('elevation', 0) + w['height'])
                    if overlaps(rect, wr): errs.append(f"{rid}/{a['id']}: overlaps window")
        for f in r.get('fixtures', []):
            c = np.array([f['center'][k] for k in 'xyz'])
            if f['type'] == 'Sensor':
                side = f['face']; n = np.array(NORMAL[side], float)
                inner = np.array([0, s[1] / 2, 0]) + n * s / 2
                if abs((c - inner) @ n) > 1e-3: errs.append(f"{rid}/{f['id']}: not on {side} inner surface")
                half = (1 - abs(n)) * 0.4
                rect = face_rect_of_box(side, c - half, c + half)
                fb = face_box(side)
                if not (rect[0] >= fb[0] and rect[2] <= fb[2] and rect[1] >= fb[1] and rect[3] <= fb[3]): errs.append(f"{rid}/{f['id']}: sensor does not fit")
                for dd in room.doors:
                    if dd.wall == side and overlaps(rect, face_rect_of_box(side, *door_cut(room, dd))): errs.append(f"{rid}/{f['id']}: sensor overlaps door {dd.sid}")
                for a in aps:
                    if a['wall'] == side:
                        v = a.get('offsetZ', 0) if side in ('Ceiling', 'Floor') else a.get('elevation', 0); sz = a.get('size', 1.2)
                        if overlaps(rect, (a.get('offset', 0) - sz / 2, v - sz / 2, a.get('offset', 0) + sz / 2, v + sz / 2)): errs.append(f"{rid}/{f['id']}: sensor overlaps aperture {a['id']}")
                continue
            if f['type'] == 'Block':
                if f.get('look') and rot: errs.append(f"{rid}/{f['id']}: furniture in rotatable room")
                sz = np.array([f['size'][k] for k in 'xyz']); lo, hi = c - sz / 2, c + sz / 2
                if lo[0] < -s[0] / 2 or hi[0] > s[0] / 2 or lo[1] < 0 or hi[1] > s[1] or lo[2] < -s[2] / 2 or hi[2] > s[2] / 2: errs.append(f"{rid}/{f['id']}: outside room")
                for dd in room.doors:
                    zl, zh = trigger_zone(room, dd)
                    if np.all(lo < zh) and np.all(hi > zl): errs.append(f"{rid}/{f['id']}: overlaps trigger zone of {dd.sid}")
    return errs

if __name__ == '__main__':
    rc = 0
    for p in sys.argv[1:]:
        d = json.load(open(p))
        import tempfile, os, subprocess
        tf = tempfile.NamedTemporaryFile('w', suffix='.json', delete=False); json.dump(projected(d), tf); tf.close()
        out = subprocess.run([sys.executable, str(HERE / 'check_level_json.py'), tf.name], capture_output=True, text=True)
        raw = subprocess.run([sys.executable, str(HERE / 'check_level_json.py'), p], capture_output=True, text=True)
        os.unlink(tf.name)
        e = check(d)
        print(p.split('/')[-1])
        print('  check_level_json (raw):', (raw.stdout + raw.stderr).strip().replace(tf.name, '<proj>'))
        print('  check_level_json (Fold/Cut->Fixed projection):', (out.stdout + out.stderr).strip().replace(tf.name, '<projected>'))
        print('  ch3 extra checks:', 'OK' if not e else e)
        if e or out.returncode: rc = 1
    sys.exit(rc)
