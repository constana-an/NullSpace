"""Package the two c7_paradox_overlook captures for an offline recognition test.

Run with the previous capture directory, the current capture directory and the
output HTML path as arguments. Requires Pillow.
"""
import argparse
import base64
import io
import json
from pathlib import Path

from PIL import Image


def encode_frame(path):
    with Image.open(path) as image:
        if image.size != (1280, 720):
            raise ValueError(f"Expected the 1280 × 720 reference view: {path}")
        with io.BytesIO() as buffer:
            image.convert("RGB").save(buffer, format="WEBP", lossless=True, method=2)
            return "data:image/webp;base64," + base64.b64encode(buffer.getvalue()).decode("ascii")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    versions = {
        name: {pose: encode_frame(directory / f"{pose}.png") for pose in ("lower", "overlook")}
        for name, directory in (("before", args.before), ("after", args.after))
    }
    template = Path(__file__).with_name("observation.template.html").read_text(encoding="utf-8")
    args.output.write_text(template.replace("__VIEWS__", json.dumps(versions)), encoding="utf-8")
