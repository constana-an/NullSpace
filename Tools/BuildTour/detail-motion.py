"""Print a NULL SPACE BuildTour shots route. Use -recordClean at 30 fps, 1080p, SMAA High.
sky: Level_C1M_02_ShedHall, glass and taps: Level_C4_School, glaze: Level_C6_SnowInn.
The 91 look steps at 0.06 degrees per step are measured by measure-detail.py.
"""

import argparse
import json
import math

routes = {}


def save(name, commands):
    routes[name] = commands


def sweep(y1, p1, y2, p2, n=50):
    return [
        "look %.5f %.5f" % (y1 + (y2 - y1) * u, p1 + (p2 - p1) * u)
        for u in [0.5 - 0.5 * math.cos(math.pi * i / n) for i in range(1, n + 1)]
    ]


def track(y, p, rate=0.06):
    return (
        ["look %s %s" % (y, p), "wait .5", "shot start"]
        + ["look %.5f %s" % (y + rate * i, p) for i in range(1, 92)]
        + ["wait .5", "shot end"]
    )


save(
    "glass",
    ["feet 32.2 16.05 6.6 180 -6", "settle", "wait .5", "shot face"]
    + sweep(180, -6, 172, 0)
    + track(172, 0)
    + sweep(177.46, 0, 192, -19)
    + ["shot side"]
    + sweep(192, -19, 270, 0)
    + ["wait .3", "shot away"]
    + sweep(270, 0, 180, -6)
    + ["wait .3", "shot return", "probe mirror"],
)
save(
    "sky",
    ["settle", "shot front"]
    + sweep(0, 0, 29, 12)
    + ["shot roof"]
    + sweep(29, 12, -3, 5)
    + track(-3, 5)
    + sweep(2.46, 5, -80, 6, 65)
    + ["shot west"]
    + sweep(-80, 6, 0, 0, 64)
    + ["shot home", "wait .3"],
)
save(
    "glaze",
    [
        "face Socket_GATE_01 2",
        "walkdoor 0 0 -32 4",
        "wait .9",
        "expect room Room_YARD",
        "face Socket_YARD_TFF 2",
        "walkdoor -1.7 0 2 4",
        "wait .8",
        "expect room Room_HALL",
        "feet 41.75 .04 0.45 180 -31",
        "settle",
        "shot front",
    ]
    + sweep(180, -31, 171, -34)
    + track(171, -34)
    + sweep(176.46, -34, 215, -22, 75)
    + ["shot angle", "wait .4", "expect room Room_HALL"],
)
save(
    "taps",
    [
        "feet 32.25 16.04 6.25 180 -20",
        "settle",
        "lookat 32.25 17.02 4.545",
        "wait .5",
        "shot before",
        "tap E",
        "wait 1.4",
        "shot flowing",
        "look 180 -35",
        "wait .4",
        "shot detail",
        "lookat 32.25 17.02 4.545",
        "tap E",
        "wait 1.1",
        "shot closed",
        "probe taps",
    ],
)
if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("route", choices=routes)
    print(json.dumps({"steps": routes[parser.parse_args().route]}, indent=2))
