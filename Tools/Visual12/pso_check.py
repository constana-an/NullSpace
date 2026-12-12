#!/usr/bin/env python3
"""Validate Resources/PSO collections and print their variant/state counts."""

import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
PSO_DIR = ROOT / "Assets/_Project/Resources/PSO"
LEVEL_DIR = ROOT / "Assets/_Project/Data/Levels"
HAND_AUTHORED_SCENES = {
    "Level_ParadoxSanctuary":
        ROOT / "Assets/_Project/Art/ParadoxSanctuary/Level_ParadoxSanctuary.unity",
}
DEVICE_TYPES = frozenset({
    "Null",
    "OpenGLES2",
    "OpenGLES3",
    "PlayStation4",
    "XboxOne",
    "XboxOneD3D12",
    "GameCoreXboxOne",
    "GameCoreXboxSeries",
    "PlayStation5",
    "PlayStation5NGGC",
    "Metal",
    "OpenGLCore",
    "Direct3D11",
    "Direct3D12",
    "N3DS",
    "Vulkan",
    "Switch",
    "Switch2",
    "WebGL",
    "WebGPU",
})


def check_file(path):
    errors = []
    level_id, separator, device = path.stem.rpartition("_")
    if not separator or not level_id or not device:
        errors.append("filename must be <levelId>_<GraphicsDeviceType>.graphicsstate")
    if device not in DEVICE_TYPES:
        errors.append(f"unknown GraphicsDeviceType suffix: {device!r}")
    if level_id:
        generated_level = (LEVEL_DIR / f"{level_id}.json").is_file()
        hand_authored = HAND_AUTHORED_SCENES.get(level_id)
        if not generated_level and (hand_authored is None or not hand_authored.is_file()):
            errors.append(f"missing level source for {level_id}")

    variants = []
    try:
        with path.open(encoding="utf-8") as stream:
            data = json.load(stream)
        if not isinstance(data, dict):
            errors.append("JSON root must be an object")
        else:
            variants = data.get("m_VariantInfoMap")
            if not isinstance(variants, list) or not variants:
                errors.append("m_VariantInfoMap must be a non-empty array")
                variants = []
    except (OSError, UnicodeError, json.JSONDecodeError) as error:
        errors.append(f"invalid JSON: {error}")

    states = 0
    for index, entry in enumerate(variants):
        if not isinstance(entry, dict) or not isinstance(entry.get("second"), dict):
            errors.append(f"variant {index}: missing second object")
            continue
        info_set = entry["second"].get("graphicsStateInfoSet")
        if not isinstance(info_set, list):
            errors.append(f"variant {index}: graphicsStateInfoSet must be an array")
        else:
            states += len(info_set)
    return errors, len(variants), states


def main():
    files = sorted(PSO_DIR.glob("*.graphicsstate"))
    failed = False
    if not files:
        print(f"ERROR: no .graphicsstate files in {PSO_DIR.relative_to(ROOT)}", file=sys.stderr)
        return 1

    for path in files:
        errors, variants, states = check_file(path)
        status = "OK" if not errors else "FAIL"
        print(f"{status} {path.relative_to(ROOT)} variants={variants} states={states}")
        for error in errors:
            print(f"  ERROR: {error}", file=sys.stderr)
        failed |= bool(errors)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
