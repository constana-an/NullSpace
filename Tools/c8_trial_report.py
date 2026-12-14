"""Summarize local C8 P4 and P5.1 runs. Observers supply intent and any outside assistance."""
import argparse
import csv
import math
from pathlib import Path
import re
import sys
from collections import defaultdict

DEFAULT = Path.home() / "Library/Application Support/com.nullspace.c8p4"
P51 = Path.home() / "Library/Application Support/com.nullspace.c8p51/Playtests"

# The logged zone is the last secure landing. Time on a borrowed span belongs
# to its departure zone until the next landing. Never infer intent from pauses.
ZONES = {
    "Outside": "门外", "Near": "雨庭", "Far": "对岸", "Platform": "竹院",
    "Cliff": "峡谷", "Exit": "朱门", "LakeBank": "镜湖西岸", "Island": "镜湖东岸",
    "NightCourt": "夜园", "Terrace": "月门", "Upper": "还亭石台", "Hall": "厅堂",
    "High": "西坡高廊", "Passage": "长廊", "Rear": "后室", "Study": "书斋", "Tower": "塔坪",
}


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
    previews = borrows = replacements = returns = turns = 0
    hints_before_return = []
    time_by_zone = defaultdict(float)
    for rows in segments:
        opened = None
        previous_zone = rows[0][2]
        previous_time = 0.0
        for r in rows:
            now = float(r[0])
            if not math.isfinite(now) or now < previous_time or r[2] not in ZONES:
                raise ValueError(f"试玩记录中的时间或安全点无效 {r[:3]}")
            time_by_zone[previous_zone] += now - previous_time
            previous_zone, previous_time = r[2], now
            event = r[1]
            wall = float(r[14])
            # Panel echoes ("return G GatePavilion") are not additional actions.
            previews += event.startswith("preview ")
            borrows += event.startswith("action borrow ")
            replacements += event.startswith("action replace ")
            returns += event.startswith("action return ")
            turns += event.startswith("action turn ")
            if event == "hint-open":
                if not first_return:
                    hints_before_return.append(ZONES[r[2]])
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
        elapsed += previous_time
        if status in ("抵达塔坪", "从塔坪续玩"):
            break
        status = {"quit": "退出", "end": "退出", "abandon": "另开试玩", "switch": "保存换人"}.get(r[1], "记录中断")
    return [status, f"{elapsed:.2f}", first_return, first_h, scans, hints, f"{hint_time:.2f}", resets, falls,
            previews, borrows, replacements, returns, turns, "、".join(hints_before_return),
            *(f"{time_by_zone[z]:.2f}" for z in ZONES)]


def observations(path, groups):
    """Join only unambiguous menu codes. Never guess from order or play duration."""
    if not path:
        return [], {}
    matches = defaultdict(list)
    for run in groups:
        matches[run[:8].upper()].append(run)
    notes = {}
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        fields = reader.fieldnames or []
        if fields[:2] != ["参与者代号", "菜单编号"] or len(fields) != len(set(fields)):
            raise ValueError("请使用 P5.1 观察表导出的 CSV")
        columns = [name for name in fields if name != "菜单编号"]
        for n, row in enumerate(reader, 2):
            if None in row or None in row.values():
                raise ValueError(f"观察表第 {n} 行列数有误")
            code = row["菜单编号"].strip().upper()
            if not code and not any(row[k].strip() for k in fields[2:]):
                continue  # Unused participant slot.
            if len(matches[code]) != 1:
                raise ValueError(f"观察表第 {n} 行菜单编号无法对应唯一一份试玩记录")
            run = matches[code][0]
            if run in notes:
                raise ValueError(f"观察表第 {n} 行重复使用了菜单编号 {code}")
            notes[run] = [row[k] for k in columns]
    return ["现场·"+name for name in columns], notes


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
    paths = parser.add_mutually_exclusive_group()
    paths.add_argument("folder", type=Path, nargs="?", help="指定试玩日志目录，默认读取 P4")
    paths.add_argument("--p51", action="store_true", help="读取本机 P5.1 独立试玩日志")
    parser.add_argument("--notes", type=Path, help="按菜单编号合并现场观察 CSV")
    parser.add_argument("--profile", action="store_true", help="读取 QA 逐帧记录")
    args = parser.parse_args()
    args.folder = args.folder or (P51 if args.p51 else DEFAULT)
    if args.profile:
        profile(args.folder)
        return
    try:
        groups = runs(args.folder)
        columns, notes = observations(args.notes, groups)
        summaries = {key: summarize(segments) for key, segments in groups.items()}
    except (OSError, ValueError, csv.Error) as exc:
        parser.exit(1, f"{exc}\n")
    if not groups:
        parser.exit(1, f"{args.folder} 下还没有试玩日志。\n")
    writer = csv.writer(sys.stdout)
    writer.writerow(["试玩编号", "日志段数", "有开局记录", "状态", "已记录游戏秒数", "首次还亭游戏秒",
                     "H窗首借", "扫描次数", "查看提示次数", "已关闭提示展示秒数", "重试次数", "跌落次数",
                     "预览及切换次数", "借景次数", "换景次数", "还景次数", "转向次数", "首次还亭前查看提示的位置",
                     *(name+"秒" for name in ZONES.values()), "菜单编号", *columns])
    for run_id, segments in groups.items():
        writer.writerow([run_id, len(segments), "是" if segments[0][0][1] == "start" else "否",
                         *summaries[run_id], run_id[:8].upper(), *notes.get(run_id, [""]*len(columns))])


if __name__ == "__main__":
    main()
