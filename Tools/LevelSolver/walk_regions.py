"""Walkable regions in rooms split by floor-standing fixtures."""
from bisect import bisect_right

import numpy as np

from pose24 import ALL24


class WalkRegions:
    def __init__(self, room, pose, surfaces, climb):
        # Work in world axes, with height positive against gravity. Edges of
        # fixture footprints partition the room into constant-height rectangles.
        self.up = -room.gravity
        self.floor = room.floor_point(pose)
        self.axes = np.flatnonzero(np.abs(self.up) < .5)
        self.labels, self.surfaces = {}, {}
        if len(self.axes) != 2 or not np.isclose(np.max(np.abs(self.up)), 1):
            return
        down_axis = int(np.argmax(np.abs(self.up)))
        half = np.abs(ALL24[pose]) @ (room.size / 2)
        center = room.pos + room.pivot
        fixtures = []
        for lo, hi in surfaces:
            heights = sorted((float(np.dot(lo - self.floor, self.up)), float(np.dot(hi - self.floor, self.up))))
            if heights[0] <= 1e-6 and heights[1] > 0:
                fixtures.append((lo[self.axes], hi[self.axes], heights[1]))
        if not any(top >= 1.6 - 1e-6 for _, _, top in fixtures):
            return

        limits = (center - half)[self.axes], (center + half)[self.axes]
        self.edges = [sorted({lo, hi} | {float(p[k]) for a, b, _ in fixtures for p in (a, b) if lo < p[k] < hi})
                      for k, (lo, hi) in enumerate(zip(*limits))]
        x, z = self.edges
        heights = {}
        for i, (x0, x1) in enumerate(zip(x, x[1:])):
            for j, (z0, z1) in enumerate(zip(z, z[1:])):
                mid = np.array([(x0 + x1) / 2, (z0 + z1) / 2])
                top = max((h for a, b, h in fixtures if np.all(a <= mid) and np.all(mid <= b)), default=0.)
                if not room.ceiling or top + 1.6 <= 2 * half[down_axis] + 1e-6:
                    heights[i, j] = top

        for cell in heights:
            if cell in self.labels:
                continue
            label = len(self.surfaces)
            self.surfaces[label] = []
            todo = [cell]
            self.labels[cell] = label
            for i, j in todo:
                lo, hi = self.floor.copy(), self.floor + self.up * heights[i, j]
                lo[self.axes], hi[self.axes] = (x[i], z[j]), (x[i + 1], z[j + 1])
                self.surfaces[label].append((np.minimum(lo, hi), np.maximum(lo, hi)))
                for neighbor in ((i - 1, j), (i + 1, j), (i, j - 1), (i, j + 1)):
                    if (neighbor in heights and neighbor not in self.labels
                            and abs(heights[neighbor] - heights[i, j]) <= climb + 1e-6):
                        self.labels[neighbor] = label
                        todo.append(neighbor)

        # Keep the room abstraction where all of the ground can be reached by walking around a fixture.
        if len({self.labels[cell] for cell, top in heights.items() if top <= climb + 1e-6}) < 2:
            self.labels.clear()

    def at(self, point):
        if not self.labels:
            return None
        cell = tuple(max(0, min(len(edges) - 2, bisect_right(edges, p) - 1))
                     for edges, p in zip(self.edges, point[self.axes]))
        return self.labels.get(cell)

    def anchor(self, region):
        lo, hi = self.surfaces[region][0]
        return (lo + hi) / 2
