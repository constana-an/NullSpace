#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
p="$PWD/Build/The Model City P2 One Room R09.app";bin="$p/Contents/MacOS/The Model City P2 One Room R09"
test -x "$bin";codesign --verify --deep --strict "$p"
beyond=$(mktemp -d "$PWD/qa/beyond.XXXXXX")
main=$(mktemp -d "$PWD/qa/main.XXXXXX");mid=$(mktemp -d "$PWD/qa/mid.XXXXXX")
cargo=$(mktemp -d "$PWD/qa/cargo.XXXXXX");rail=$(mktemp -d "$PWD/qa/rail.XXXXXX")
desk=$(mktemp -d "$PWD/qa/desk.XXXXXX");north=$(mktemp -d "$PWD/qa/north.XXXXXX")
old=$(mktemp -d "$PWD/qa/old.XXXXXX");bad=$(mktemp -d "$PWD/qa/invalid.XXXXXX")
printf '%s\n%s\n%s\n%s\n%s\n%s\n%s\n%s\n%s\n' "$main" "$mid" "$cargo" "$rail" "$desk" "$north" "$old" "$bad" "$beyond" > qa/current_run
run(){ "$bin" -batchmode -nographics -logFile "$2/$1.log" -city-seam-check "$1" "$2" > "$2/$1.stdout"; cat "$2/$1.txt"; grep -qE '^PASS:' "$2/$1.txt"; }
run beyond "$beyond"
cp "$beyond/chapter.json" "$beyond/beyond-outside-checkpoint.json"
/usr/bin/python3 - "$beyond/beyond-outside-checkpoint.json" <<'PY3'
import json,sys
p=json.loads(json.load(open(sys.argv[1]))['pair'])
assert p['anchor']==21 and p['beyond']=={'visited':True,'open':True,'crossed':True,'finished':True} and p['exhibit']['exited']
PY3
run beyond-reload "$beyond"
run exhibit "$main"
cp "$main/chapter.json" "$main/exhibit-exit-checkpoint.json"
cp "$main/two-templates-checkpoint.json" "$mid/chapter.json"
/usr/bin/python3 - "$main/exhibit-exit-checkpoint.json" "$mid/chapter.json" <<'PY'
import json,sys
def pair(x):return json.loads(json.load(open(x))['pair'])
fin,mid=map(pair,sys.argv[1:])
assert fin['anchor']==17 and fin['exhibit']=={'visited':True,'paired':True,'exited':True,'owned':7,'installed':7,'hand':0}
assert mid['anchor']==14 and mid['exhibit']['installed']==3 and not mid['exhibit']['paired']
PY
run exhibit-prereload "$mid"; run exhibit-exit-reload "$main"
run cargo "$cargo"
cp "$cargo/during-transfer-checkpoint.json" "$rail/chapter.json"
run cargo-transit-reload "$rail"; run cargo-reload "$cargo"
run desk "$desk"; run desk-reload "$desk"
run north "$north"; run north-reload "$north"
run fresh "$old"; run resume "$old"; run roundtrip "$old"
printf '%s' '{"schema":1,"activeRoom":"Q05_Q06_LinkedStudy","city":"{\"stage\":1,\"at\":\"entry\"}","pair":""}' > "$bad/chapter.json"
run invalid "$bad"
cp qa/current_run qa/native_passed
