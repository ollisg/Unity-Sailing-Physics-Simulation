#!/bin/bash
# Runs one boat test in the built player, with no window (docs/test-suite.md). Build the player first in Unity:
# Tools > Boat > Tests > Build Headless Player (again after any change under Assets/).
#   tools/run_headless.sh YachtSpeed "Delft Sysser 1 Sailing"
#   tools/run_headless.sh RunAll            (no boat given: the scene's ILCA 7)
# Anything after the boat goes to the player: -frames 3 (drawn frames per physics step), -interpolation off.
root="$(cd "$(dirname "$0")/.." && pwd)"
app="$root/Builds/Headless/Sailing.app"
[ $# -ge 1 ] || { echo "usage: tools/run_headless.sh <test> [boat]"; exit 2; }
[ -d "$app" ] || { echo "No player at Builds/Headless: build it in Unity first."; exit 2; }
if [ -n "$(find "$root/Assets" -type f ! -name '*.meta' -newer "$app/Contents/Resources/Data/globalgamemanagers" -print -quit)" ]; then
    echo "WARNING: files under Assets/ changed since the player was built."
fi
exe="$app/Contents/MacOS/$(ls "$app/Contents/MacOS" | head -n 1)"
log="$root/Logs/headless_$1.log"
args=(-batchmode -nographics -sailtest "$1" -project "$root" -logFile "$log")
if [ -n "$2" ]; then args+=(-boat "$2"); fi
if [ $# -gt 2 ]; then args+=("${@:3}"); fi
start=$(date +%s)
"$exe" "${args[@]}"
code=$?
echo "$1: exit $code after $(( $(date +%s) - start )) s, log Logs/headless_$1.log"
exit $code
