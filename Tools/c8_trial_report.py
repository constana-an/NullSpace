"""Summarize local C8 P4 runs. Observers supply intent and any outside assistance."""
import argparse
import csv
import math
from pathlib import Path
import re
import sys
from collections import defaultdict

DEFAULT = Path.home() / "Library/Application Support/com.nullspace.c8p4"


def runs(folder):
    groups = defaultdict(list)
    for path in sorted(folder.glob("trial-*.tsv")):
        match = re.fullmatch(r"trial-\d{8}-\d{6}-\d{3}-([0-9a-f]{32})", path.stem)
        if not match:
            continue
        with path.open(encoding="utf-8") as stream:
            rows = list(csv.reader(stream, delimiter="\t"))
        if not rows or any(len(r) != 19 for r in rows) or rows[0][1] not in ("start", "resume"):
            raise ValueError(f"{path.name} 缺行、列数不符或版本不符")
        groups[match[1]].append(rows)
    return groups


def summarize(segments):
    elapsed = hint_time = 0
    scans = hints = resets = falls = 0
    status = "记录中断"
    first_return = first_h = ""
    for rows in segments:
        opened = None
        for r in rows:
            event = r[1]
            wall = float(r[14])
            if event == "hint-open":
                hints += 1
                opened = wall
            elif event == "hint-close" and opened is not None:
                hint_time += wall - opened
                opened = None
            scans += event == "scan-on"
            resets += event == "reset"
            falls += event == "fall"
            if event == "action return G None" and not first_return:
                first_return = f"{elapsed + float(r[0]):.2f}"
            if event.startswith("action borrow H ") and not first_h:
                first_h = event.split()[-1]
            if r[5] == "True" and r[2] == "Tower":
                status = "抵达塔坪" if event != "resume" else "从塔坪续玩"
                break
        elapsed += float(r[0])
        if status in ("抵达塔坪", "从塔坪续玩"):
            break
        status = {"quit": "退出", "end": "退出", "abandon": "另开试玩"}.get(r[1], "记录中断")
    return [status, f"{elapsed:.2f}", first_return, first_h, scans, hints, f"{hint_time:.2f}", resets, falls]


def profile(folder):
    with (folder / "frames.tsv").open() as stream:
        ms = {int(i): float(t) for i, t in csv.reader(stream, delimiter="\t")}
    values = sorted(ms.values())
    print("帧数", len(values), "P50 / P95 / P99 / 最大值 (ms)",
          *(round(values[math.ceil(p * len(values)) - 1], 3) for p in (.5, .95, .99, 1)))
    print("超过 16.67 ms 的帧数", sum(t > 16.67 for t in values))
    print("帧号\t操作\t当帧 ms\t连续六帧峰值 ms")
    with (folder / "events.tsv").open() as stream:
        for i, action in csv.reader(stream, delimiter="\t"):
            if action.startswith(("borrow A ", "moon-preview ", "replace ", "return ", "step H ")):
                n = int(i)
                print(n, action, ms[n], max(ms[j] for j in range(n, n + 6)), sep="\t")


def main():
    parser = argparse.ArgumentParser(description="按试玩编号合并续玩记录，统计到首次抵达塔坪为止。")
    parser.add_argument("folder", type=Path, nargs="?", default=DEFAULT)
    parser.add_argument("--profile", action="store_true", help="读取 QA 逐帧记录")
    args = parser.parse_args()
    if args.profile:
        profile(args.folder)
        return
    groups = runs(args.folder)
    if not groups:
        parser.exit(1, f"{args.folder} 下还没有 P4 试玩日志。\n")
    writer = csv.writer(sys.stdout)
    writer.writerow(["试玩编号", "日志段数", "有开局记录", "状态", "已记录游戏秒数", "首次还亭游戏秒",
                     "H窗首借", "扫描次数", "查看提示次数", "已关闭提示展示秒数", "重试次数", "跌落次数"])
    for run_id, segments in groups.items():
        writer.writerow([run_id, len(segments), "是" if segments[0][0][1] == "start" else "否",
                         *summarize(segments)])


if __name__ == "__main__":
    main()
