"""BuildTour control for glaze. Hold the pose at pan offset 85, then strafe along camera right."""
import json
import math
from pathlib import Path
import runpy

YAW = 176.22  # 171 + (85 + 2) * .06
STEP = .003


def route():
    source = Path(__file__).resolve().parents[1] / "BuildTour/detail-motion.py"
    glaze = runpy.run_path(str(source))["routes"]["glaze"]
    # Keep the two crossings, room checks, settle and sweep. No keyboard movement or bob.
    pose = f"look {YAW} -34"
    steps = glaze[:glaze.index("shot start")] + [pose, "wait .5", "shot still"]
    # BuildTour.Wait uses wall time, even when recording at a fixed step.
    steps += [pose] * 96 + ["shot start"]
    yaw = math.radians(YAW)
    for i in range(1, 92):
        x = 41.75 + i * STEP * math.cos(yaw)
        z = .45 - i * STEP * math.sin(yaw)
        steps.append(f"feet {x:.7f} .01 {z:.7f} {YAW} -34")
    return steps + ["wait .5", "shot end", "wait .4", "expect room Room_HALL"]


if __name__ == "__main__":
    print(json.dumps({"steps": route()}, indent=2))
