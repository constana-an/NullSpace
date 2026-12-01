"""Tests for Tools/compare_glyph_fills.py: python3 -m unittest discover -s Tools/tests -p 'test_compare_glyph_fills.py'"""
import contextlib
import io
import json
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import compare_glyph_fills as cgf  # noqa: E402

LEVEL = "Level_Test"


def mark(glyph, **changes):
    e = {"glyph": glyph, "roomId": "Room_H1", "hash": "aa|bb", "key": "k1", "source": "2",
         "day": "{r: 0.35844356, g: 0.342535, b: 0.31842688, a: 1}", "night": "{r: 0.1, g: 0.2, b: 0.3, a: 1}"}
    e.update(changes)
    return e


def scene(marks, file_id=100):
    body = "".join(
        f"  - glyph: {e['glyph']}\n" + "".join(f"    {f}: {e[f]}\n" for f in ("roomId", "hash", "day", "night", "source", "key") if f in e)
        for e in marks)
    return (f"%YAML 1.1\n--- !u!1 &{file_id}\nGameObject:\n  m_Name: GlyphFills\n"
            f"--- !u!114 &{file_id + 1}\nMonoBehaviour:\n  m_GameObject: {{fileID: {file_id}}}\n"
            f"  m_Script: {{fileID: 11500000, guid: {cgf.script_guid()}, type: 3}}\n  entries:\n{body}"
            f"--- !u!4 &{file_id + 2}\nTransform:\n  m_GameObject: {{fileID: {file_id}}}\n")


def stored(glyphs=("A", "B"), **changes):
    r = {"room": "Room_H1", "hash": "aa|bb", "key": "k1", "day": "0.35844356 0.342535 0.31842688", "night": "0.1 0.2 0.3"}
    r.update(changes)
    return {"fills": [dict(r, level=LEVEL, glyph=g) for g in glyphs] + [dict(r, level="Level_Other", glyph="Z")]}


class CompareGlyphFills(unittest.TestCase):
    def run_main(self, a, b, data=None, names=(LEVEL, LEVEL)):
        with tempfile.TemporaryDirectory() as d:
            paths = []
            for side, text, name in (("a", a, names[0]), ("b", b, names[1])):
                os.mkdir(os.path.join(d, side))
                paths.append(os.path.join(d, side, name + ".unity"))
                with open(paths[-1], "w") as f:
                    f.write(text)
            data_path = os.path.join(d, "GlyphFills.json")
            with open(data_path, "w") as f:
                json.dump(stored() if data is None else data, f)
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                code = cgf.main(paths + ["--json", data_path])
            return code, out.getvalue()

    def two(self, **changes):
        return scene([mark("A"), mark("B", **changes)], 900)

    def test_identical_whatever_the_file_ids_and_the_order(self):
        code, out = self.run_main(scene([mark("A"), mark("B")]), scene([mark("B"), mark("A")], 777))
        self.assertEqual(code, 0, out)

    def test_the_same_float_written_differently_is_equal(self):
        # 0.1 and 0.100000001 are the same 32-bit float
        code, out = self.run_main(self.two(), self.two(night="{r: 0.100000001, g: 0.2, b: 0.3, a: 1}"))
        self.assertEqual(code, 0, out)

    def test_each_field_difference_names_the_mark_and_the_field(self):
        for field, value in (("roomId", "Room_X"), ("hash", "cc"), ("key", "k2"), ("source", "1"),
                             ("day", "{r: 0.3584436, g: 0.342535, b: 0.31842688, a: 1}"),
                             ("night", "{r: 0.1, g: 0.2, b: 0.3, a: 0.5}")):
            with self.subTest(field):
                code, out = self.run_main(self.two(), self.two(**{field: value}))
                self.assertEqual(code, 1, out)
                self.assertIn(f"DIFF B: {field}:", out)

    def test_a_missing_mark(self):
        code, out = self.run_main(scene([mark("A"), mark("B")]), scene([mark("A")]))
        self.assertEqual(code, 1)
        self.assertIn("B: only in A, not in B", out)

    def test_equal_tables_still_need_stored_sources_with_hash_and_key(self):
        for changes, text in (({"source": "1"}, "source is Measured"), ({"source": "0"}, "source is Fallback"),
                              ({"hash": ""}, "empty hash"), ({"key": ""}, "empty key")):
            with self.subTest(text):
                code, out = self.run_main(self.two(**changes), self.two(**changes))
                self.assertEqual(code, 1)
                self.assertIn(text, out)

    def test_equal_scenes_must_match_the_json(self):
        for data in (stored(key="k9"), stored(day="1 2 3"), stored(("A",)), stored(("A", "B", "C"))):
            code, out = self.run_main(self.two(), self.two(), data)
            self.assertEqual(code, 1, out)
            self.assertIn("the JSON", out)

    def test_unreadable_inputs_are_not_equal(self):
        good = self.two()
        old = {k: v for k, v in mark("A").items() if k != "source"}
        for bad, text in (("%YAML 1.1\n", "0 GlyphFillTable"), (good + good, "2 GlyphFillTable"), (scene([]), "is empty"),
                          (scene([mark("A"), mark("A")]), "listed twice"), (scene([old]), "no 'source'"),
                          (self.two(day="{r: nan, g: 0, b: 0, a: 1}"), "bad number"), (self.two(source="7"), "unknown source")):
            with self.subTest(text):
                code, out = self.run_main(bad, bad)
                self.assertEqual(code, 2, out)
                self.assertIn(text, out)
        self.assertEqual(self.run_main(good, good, {"fills": [{"level": LEVEL}]})[0], 2)
        self.assertEqual(self.run_main(good, good, names=(LEVEL, "Level_Other"))[0], 2)

    def test_the_same_file_twice_is_no_comparison(self):
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, LEVEL + ".unity")
            with open(path, "w") as f:
                f.write(self.two())
            with contextlib.redirect_stdout(io.StringIO()) as out:
                self.assertEqual(cgf.main([path, path]), 2)
            self.assertIn("same file", out.getvalue())


if __name__ == "__main__":
    unittest.main()
