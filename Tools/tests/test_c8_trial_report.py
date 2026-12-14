import csv
import io
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import c8_trial_report as report  # noqa: E402


def event(time, action, zone="Outside", wall=None):
    return [time, action, zone, "None", "None", zone == "Tower", *(["None"] * 6),
            False, False, time if wall is None else wall, 0, 0, 0, "Chinese"]


class GardenReportTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)

    def write(self, key, sec, rows):
        path = self.root / f"trial-20261214-0800{sec:02d}-100-{key * 32}.tsv"
        with path.open("w", newline="", encoding="utf-8") as stream:
            csv.writer(stream, delimiter="\t").writerows(rows)

    def read(self):
        result = io.StringIO()
        with patch.object(report, "P51", self.root), patch.object(sys, "argv", ["report", "--p51"]):
            with redirect_stdout(result):
                report.main()
        return {row["菜单编号"]: row for row in csv.DictReader(io.StringIO(result.getvalue()))}

    def test_group_by_id_split_by_landing_and_stop_at_first_summit(self):
        self.write("a", 3, [
            event(0, "resume", "Upper"), event(1, "action return G None", "Upper"),
            event(1, "return G GatePavilion", "Upper"), event(2, "commit", "Study"),
            event(3, "action turn H Garden", "Study"), event(4, "action borrow H Garden", "Study"),
            event(9, "summit", "Tower"), event(12, "fall", "Tower")])
        self.write("b", 2, [event(0, "start"), event(9, "switch")])
        self.write("a", 1, [
            event(0, "start"), event(2, "preview A Stairs"), event(3, "action borrow A Stairs"),
            event(4, "action replace A Bridge"), event(6, "commit", "Upper"),
            event(7, "hint-open", "Upper"), event(7, "hint-close", "Upper", 17),
            event(8, "switch", "Upper", 18)])
        rows = self.read()
        self.assertEqual(set(rows), {"A"*8, "B"*8})
        self.assertEqual(rows["B"*8]["状态"], "保存换人")
        a = rows["A"*8]
        for name, expected in {
            "日志段数": "2", "已记录游戏秒数": "17.00", "首次还亭游戏秒": "9.00",
            "状态": "抵达塔坪", "H窗首借": "Garden", "跌落次数": "0",
            "门外秒": "6.00", "还亭石台秒": "4.00", "书斋秒": "7.00",
            "已关闭提示展示秒数": "10.00", "首次还亭前查看提示的位置": "还亭石台",
            "预览及切换次数": "1", "借景次数": "2", "换景次数": "1", "还景次数": "1", "转向次数": "1"
        }.items():
            self.assertEqual(a[name], expected, name)

    def test_partial_resume_does_not_guess_unrecorded_time(self):
        self.write("b", 1, [event(0, "resume", "Study"), event(2, "hint-open", "Study")])
        row = self.read()["B"*8]
        self.assertEqual(row["有开局记录"], "否")
        self.assertEqual(row["状态"], "记录中断")
        self.assertEqual(row["已关闭提示展示秒数"], "0.00")
        self.assertEqual(row["书斋秒"], "2.00")

    def test_notes_match_by_menu_code_only(self):
        notes = self.root / "notes.csv"
        groups = {"a"*32: [], "b"*32: []}
        header = "参与者代号,菜单编号,还亭理由原话\n"
        row = 'P51-02,bbbbbbbb,"先试试看, 再回头"\n'
        notes.write_text(header + row + "P51-01,,\n", encoding="utf-8-sig")
        keys, data = report.observations(notes, groups)
        self.assertEqual(keys, ["现场·参与者代号", "现场·还亭理由原话"])
        self.assertEqual(data, {"b"*32: ["P51-02", "先试试看, 再回头"]})
        for extra in [row, "P51-01,CCCCCCCC,无", "P51-01,,有记录"]:
            notes.write_text(header + row + extra, encoding="utf-8")
            with self.assertRaises(ValueError):
                report.observations(notes, groups)
        notes.write_text(header + row, encoding="utf-8")
        with self.assertRaises(ValueError):
            report.observations(notes, {**groups, "b"*8+"c"*24: []})

    def test_reject_malformed_time_or_truncated_row(self):
        for bad in [event(-1, "end"), event("nan", "end"), ["partial"]]:
            self.write("c", 0, [event(0, "start"), bad])
            errors = io.StringIO()
            with redirect_stderr(errors), self.assertRaises(SystemExit) as exit_code:
                self.read()
            self.assertEqual(exit_code.exception.code, 1)
            self.assertTrue(errors.getvalue().strip())


if __name__ == "__main__":
    unittest.main()
