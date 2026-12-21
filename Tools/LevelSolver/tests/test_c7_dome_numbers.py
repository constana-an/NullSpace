"""顶画画牌的 12 间包厢编号（Tools/Blender/ch7/opera/side13/render_dome_boxes.py）与关卡里的包厢一致。

2026-12-20：先是两侧都画成 1–6，改后东侧又画反（7 在后排）。编号现在由 horseshoe_labels() 从关卡读出；
这里不开 Blender，单独取出这个函数来检查。
"""
import ast
import json
import math
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SCRIPT = ROOT / "Tools/Blender/ch7/opera/side13/render_dome_boxes.py"


def horseshoe_labels():
    tree = ast.parse(SCRIPT.read_text())
    fn = next(n for n in tree.body if isinstance(n, ast.FunctionDef) and n.name == "horseshoe_labels")
    scope = {"json": json, "Path": Path, "__file__": str(SCRIPT)}
    exec(compile(ast.Module([fn], []), str(SCRIPT), "exec"), scope)
    return scope["horseshoe_labels"]()


class DomeNumbers(unittest.TestCase):
    def test_twelve_boxes_each_once_in_the_rooms_order(self):
        labels = horseshoe_labels()
        self.assertEqual(sorted(labels), list(range(1, 13)))
        level = json.loads((ROOT / "Assets/_Project/Data/Levels/Level_C7_Opera.json").read_text())
        pos = {int(r["roomId"][-2:]): r["position"] for r in level["rooms"] if r["roomId"] in
               {f"Room_LOGE{n:02d}" for n in range(1, 13)}}
        # the painting's slot i sits at this angle (stage at +Y = level +Z, west at -X)
        for i, n in enumerate(labels):
            a = math.radians(-90 + (i - 5.5) * 23.2)
            self.assertEqual(math.cos(a) < 0, pos[n]["x"] < 0, f"box {n} on the wrong side")
        for stage_first in (labels[:6], labels[:5:-1]):   # west from slot 0, east from slot 11
            zs = [pos[n]["z"] for n in stage_first]
            self.assertEqual(zs, sorted(zs, reverse=True), f"{stage_first}: not from the stage to the back")
        self.assertEqual((labels[0], labels[5], labels[6], labels[11]), (6, 1, 12, 7))


if __name__ == "__main__":
    unittest.main()
