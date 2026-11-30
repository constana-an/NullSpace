#!/bin/bash
# c5-look3 r3 probes. Usage (repo root, Editor closed, ONLY when the lead names the run):
#   Tools/c5look3/run_shots.sh day   Screenshots/c5_look3/int_day
#   Tools/c5look3/run_shots.sh night Screenshots/c5_look3/int_night_after
#   Tools/c5look3/run_before.sh       (night "before": swaps in the base H1 rooms, runs, restores, checks sha256)
# Runs C5Look3ShotsPlayTests through Tools/verify.sh (its lock; regenerates scenes first) with the list
# Tools/c5look3/shots_<list>.txt. Every shot asserts the player's room (room:Room_X); night shots also assert
# BoulleeNightLight.mainLight != null; grab sweeps assert a real grab through the interaction ray and (unless noguide)
# that the guided look ran. JPG out. Prints the classes PlayMode.xml really ran.
set -u
cd "$(git rev-parse --show-toplevel)"
list="$1"; out="$2"
mkdir -p Logs "$out"
export NULLSPACE_C5LOOK3_HDR=1 NULLSPACE_C5LOOK3_SHOTS="$PWD/$out" NULLSPACE_C5LOOK3_LIST="$list" \
       FILTER='^NullSpace\.Tests\.PlayMode\.C5Look3ShotsPlayTests\.'
Tools/verify.sh play-only > "Logs/c5look3_$list.out" 2>&1
rc=$?
echo "rc $rc" | tee -a "Logs/c5look3_$list.out"
grep -c STALE Logs/generate.log | sed 's/^/STALE lines: /'
/opt/miniconda3/bin/python3 - <<'P'
import xml.etree.ElementTree as E, collections, re
c = collections.Counter(); bad = []
for t in E.parse("TestResults/PlayMode.xml").iter("test-case"):
    c[t.get("classname")] += 1
    if t.get("result") != "Passed":
        bad.append(t.get("name"))
        for m in t.iter("message"): print((m.text or "")[:600])
print("classes run:", dict(c), "failed:", bad)
for o in E.parse("TestResults/PlayMode.xml").iter("output"):
    for l in (o.text or "").splitlines():
        if "] pose" in l: print(re.sub(r"\s+", " ", l)[:260])
P
exit $rc
