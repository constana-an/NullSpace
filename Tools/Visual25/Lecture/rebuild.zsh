#!/bin/zsh
# From a clean V25 clone. Run outside the macOS sandbox. All evidence directories must be new.
set -eu
set -C
cd "${0:a:h}/../../.."
T=Tools/Visual25/Lecture
W="$PWD/Builds/Visual25/StudyProject"
O="${1:A}"
version="${2:?fresh v25.0-rN}"
B=/Applications/Blender.app/Contents/MacOS/Blender
P="$PWD/Tools/Blender/school/lt_rework"
S="${SOLVER_PYTHON:-/opt/miniconda3/bin/python3}"
[[ "$version" == v25.0-r<-> && ! -e "Builds/Visual25/$version" && ! -e "$W" && ! -e "$O" ]]
mkdir -p "$O"
zsh Tools/Visual25/clone.zsh "$O" > "$O/clone.log" 2>&1
for dir in School Newton Inn .;do
    python3 -B "Tools/Visual25/$dir/prepare.py" "$W" >> "$O/clone.log"
done
"$B" -b --factory-startup --python-exit-code 1 -P "$P/study_rake.py" -- "$O/model" --model-only > "$O/model.log" 2>&1
"$B" -b --factory-startup "$O/model/Lecture.blend" --python-exit-code 1 -P "$P/check_rake.py" > "$O/model-check.log" 2>&1
"$B" -b --factory-startup "$O/model/Lecture.blend" --python-exit-code 1 -P "$PWD/$T/export.py" -- "$O/rake.bytes" > "$O/export.log" 2>&1
python3 -B "$T/layout.py"
"$S" -B "$T/parity.py" > "$O/parity.txt"
(
    cd "$W/Tools/LevelSolver"
    "$S" -B trace_c4_school.py "$W/Assets/_Project/Data/Lecture/Level_C4_School.json" > "$O/trace.txt" 2>&1
    "$S" -B -m unittest discover -s tests -p test_c4_zone_c.py -v > "$O/zone.log" 2>&1
)
python3 -B "$T/prepare.py" "$O/rake.bytes"
zsh "$T/build.zsh" "$version" > "$O/build.log" 2>&1
