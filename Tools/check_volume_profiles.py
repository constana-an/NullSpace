"""Check serialized Unity VolumeProfile component references."""

import argparse
from pathlib import Path
import re


PROJECT_ROOT = Path(__file__).resolve().parents[1]
OBJECT_HEADER = re.compile(r"^--- !u!(\d+) &(-?\d+)\b[^\n]*", re.MULTILINE)
META_GUID = re.compile(r"^guid: ([0-9a-f]{32})\b", re.MULTILINE)
SCRIPT = re.compile(r"^  m_Script: \{([^}\n]*)\}", re.MULTILINE)
REFERENCE = re.compile(r"fileID: (-?\d+)(?:, guid: ([0-9a-f]{32}))?")
COMPONENTS = re.compile(r"^  components:[ \t]*\n((?:^ {2,}- [^\n]*\n?)*)", re.MULTILINE)


def script_guid(body):
    script = SCRIPT.search(body)
    reference = REFERENCE.match(script[1]) if script else None
    return reference[2] if reference and reference[1] != "0" else None


def bad_references(asset, profile_guids, script_guids):
    with asset.open("rb") as stream:
        if stream.read(5) != b"%YAML":
            return
        parts = OBJECT_HEADER.split(stream.read().decode("utf-8"))

    monos = {
        file_id: body
        for kind, file_id, body in zip(parts[1::3], parts[2::3], parts[3::3])
        if kind == "114"
    }
    scripts = {file_id: script_guid(body) for file_id, body in monos.items()}
    for file_id, body in monos.items():
        if scripts[file_id] not in profile_guids:
            continue
        components = COMPONENTS.search(body)
        if components is None:
            continue
        for index, ref in enumerate(REFERENCE.finditer(components[1])):
            component_id, external_guid = ref.groups()
            if component_id == "0":
                reason = "null component reference"
            elif external_guid or component_id not in scripts or component_id == file_id:
                reason = "no matching local !u!114 component sub-object"
            elif scripts[component_id] is None:
                reason = "missing m_Script reference"
            elif scripts[component_id] not in script_guids:
                reason = f"m_Script GUID {scripts[component_id]} has no .cs.meta"
            else:
                continue
            yield index, component_id, reason


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=PROJECT_ROOT,
                        help="Unity project to scan (default: the checkout this script lives in; pass . for a worktree)")
    parser.add_argument("--package-cache", type=Path, default=None,
                        help="default: <root>/Library/PackageCache")
    args = parser.parse_args()
    root_dir = args.root.resolve()
    if args.package_cache is None:
        args.package_cache = root_dir / "Library/PackageCache"
    assets = root_dir / "Assets"
    print(f"Scanning {assets}")
    profile_guids, script_guids = set(), set()
    for root in (assets, args.package_cache):
        for meta in root.rglob("*.cs.meta"):
            guid = META_GUID.search(meta.read_text(encoding="utf-8"))
            if guid:
                script_guids.add(guid[1])
                if meta.name == "VolumeProfile.cs.meta":
                    profile_guids.add(guid[1])
    if not profile_guids:
        parser.error("VolumeProfile.cs.meta not found. Use --package-cache to locate it.")

    bad = False
    for asset in sorted(assets.rglob("*.asset")):
        for index, file_id, reason in bad_references(asset, profile_guids, script_guids):
            print(f"{asset.relative_to(root_dir)}: components[{index}] fileID {file_id}: {reason}")
            bad = True
    if not bad:
        print("No broken VolumeProfile component references.")
    return int(bad)


if __name__ == "__main__":
    raise SystemExit(main())
