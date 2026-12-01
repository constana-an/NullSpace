#!/usr/bin/env python3
"""Compares chapter 5's mark lights (GlyphFillTable) in two generated scenes, e.g. made with and without -nographics.

    python3 Tools/compare_glyph_fills.py graphics/Level_C5_Monument.unity nographics/Level_C5_Monument.unity

Both scenes must come from the same commit and the same Data/Styles/GlyphFills.json (--json), copied before the next
generation overwrites them. Checked, mark by mark:
  - the same marks in both scenes and in the JSON (the scene file's name is its level), each once;
  - room, hash, key, source and the day / night colours (r g b a) are equal in both scenes;
  - the source is Stored, hash and key are not empty, and room, hash, key and colours are the JSON's.
Colours are compared as 32-bit floats, exactly. Only the table's own entries are read, so fileIDs (new in every
generation) and the order of the marks do not matter. Standard library only; does not start Unity.

Exit code: 0 = identical and all stored; 1 = differences (listed); 2 = a file could not be read.
"""
import argparse
import json
import math
import os
import re
import struct
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
META = os.path.join(ROOT, "Assets/_Project/Scripts/Puzzles/GlyphFillTable.cs.meta")
JSON = os.path.join(ROOT, "Assets/_Project/Data/Styles/GlyphFills.json")
SOURCES = {"0": "Fallback", "1": "Measured", "2": "Stored"}
FIELDS = ("roomId", "hash", "key", "source", "day", "night")


class Unreadable(Exception):
    pass


def read(path):
    try:
        with open(path, encoding="utf-8") as f:
            return f.read()
    except (OSError, UnicodeDecodeError) as e:
        raise Unreadable(f"{path}: {e}")


def float32(text, where):
    try:
        bits = struct.pack("<f", float(text))
    except (ValueError, OverflowError):
        raise Unreadable(f"{where}: bad number '{text}'")
    value = struct.unpack("<f", bits)[0]
    if not math.isfinite(value):
        raise Unreadable(f"{where}: bad number '{text}'")
    return bits


def script_guid(meta=META):
    m = re.search(r"^guid: (\w+)", read(meta), re.M)
    if not m:
        raise Unreadable(f"{meta}: no guid")
    return m.group(1)


def scene_table(text, guid, name):
    """{glyph: {field: value}} of the scene's one GlyphFillTable; colours as float32 bytes."""
    script = re.compile(r"^  m_Script: \{[^}]*guid: " + re.escape(guid) + r"\b", re.M)
    tables = [d for d in re.split(r"^--- !u!", text, flags=re.M) if script.search(d)]
    if len(tables) != 1:
        raise Unreadable(f"{name}: {len(tables)} GlyphFillTable components, expected 1")
    parts = re.split(r"^  - glyph: ", tables[0], flags=re.M)[1:]
    if not parts:
        raise Unreadable(f"{name}: the GlyphFillTable is empty")
    out = {}
    for part in parts:
        glyph = part.split("\n", 1)[0].strip()
        where = f"{name}: {glyph}"
        if glyph in out:
            raise Unreadable(f"{where} is listed twice")
        entry = {}
        for field in FIELDS:
            m = re.search(rf"^    {field}:(.*)$", part, re.M)
            if not m:
                raise Unreadable(f"{where} has no '{field}' (generated before that field existed?)")
            value = m.group(1).strip().strip("'\"")
            if field in ("day", "night"):
                c = re.fullmatch(r"\{r: (\S+), g: (\S+), b: (\S+), a: (\S+)\}", value)
                if not c:
                    raise Unreadable(f"{where}: bad {field} colour '{value}'")
                entry[field] = b"".join(float32(v, where) for v in c.groups())
            elif field == "source":
                if value not in SOURCES:
                    raise Unreadable(f"{where}: unknown source '{value}'")
                entry[field] = SOURCES[value]
            else:
                entry[field] = value
        out[glyph] = entry
    return out


def stored_table(text, level, name):
    """The JSON's records of one level, in the same form (source = Stored)."""
    out = {}
    try:
        for r in json.loads(text)["fills"]:
            if r["level"] != level:
                continue
            where = f"{name}: {r['glyph']}"
            if r["glyph"] in out:
                raise Unreadable(f"{where} is listed twice")
            entry = {"roomId": r["room"], "hash": r["hash"], "key": r["key"], "source": "Stored"}
            for field in ("day", "night"):
                rgb = r[field].split(" ")
                if len(rgb) != 3:
                    raise Unreadable(f"{where}: bad {field} value '{r[field]}'")
                entry[field] = b"".join(float32(v, where) for v in rgb + ["1"])
            out[r["glyph"]] = entry
    except (ValueError, KeyError, TypeError, AttributeError) as e:
        raise Unreadable(f"{name}: {type(e).__name__}: {e}")
    return out


def show(value):
    if not isinstance(value, bytes):
        return f"'{value}'"
    return "(" + ", ".join(f"{v:.9g}" for v in struct.unpack("<4f", value)) + ")"


def differences(a, b, a_name, b_name):
    out = []
    for glyph in sorted(a.keys() | b.keys()):
        if glyph not in a or glyph not in b:
            here, there = (a_name, b_name) if glyph in a else (b_name, a_name)
            out.append(f"{glyph}: only in {here}, not in {there}")
            continue
        out += [f"{glyph}: {f}: {show(a[glyph][f])} in {a_name}, {show(b[glyph][f])} in {b_name}"
                for f in FIELDS if a[glyph][f] != b[glyph][f]]
    return out


def check(a, b, stored):
    """Every difference between scene tables a and b and the stored records."""
    out = differences(a, b, "A", "B")
    for name, table in (("A", a), ("B", b)):
        for glyph, e in sorted(table.items()):
            if e["source"] != "Stored":
                out.append(f"{glyph}: source is {e['source']} in {name}, expected Stored")
            out += [f"{glyph}: empty {f} in {name}" for f in ("hash", "key") if not e[f]]
        out += differences(table, stored, name, "the JSON")
    return out


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("a")
    p.add_argument("b")
    p.add_argument("--json", default=JSON, help="the GlyphFills.json both scenes were generated with")
    args = p.parse_args(argv)
    try:
        levels = {os.path.splitext(os.path.basename(s))[0] for s in (args.a, args.b)}
        if len(levels) != 1:
            raise Unreadable(f"two different levels: {', '.join(sorted(levels))}")
        if os.path.realpath(args.a) == os.path.realpath(args.b):
            raise Unreadable("A and B are the same file")
        guid = script_guid()
        a, b = (scene_table(read(s), guid, s) for s in (args.a, args.b))
        stored = stored_table(read(args.json), levels.pop(), args.json)
    except Unreadable as e:
        print(f"cannot compare: {e}")
        return 2
    print(f"A = {args.a} ({len(a)} marks)\nB = {args.b} ({len(b)} marks)\nJSON = {args.json} ({len(stored)} marks)")
    found = check(a, b, stored)
    for line in found:
        print("DIFF " + line)
    print(f"{len(found)} difference(s)" if found else "identical, all stored")
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main())
