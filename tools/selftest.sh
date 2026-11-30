#!/bin/sh
# Runs the game test: starts Lethal Company through Steam with a test profile, waits for the mod to write its results and
# quit, then prints them. Make the profile with make_test_profile.py first.
# Usage: sh tools/selftest.sh control|rules [bob123]
# It never runs while the game is open, or with less than 5.5 GB of memory free. The whole save folder is copied first
# (save_guard.py). Once the game has closed, the player's own files are put back if they changed.
case "$1" in control|rules) ;; *) echo "Use control or rules."; exit 2;; esac
PROFILE="Severance-SelfTest"; [ "$2" = "bob123" ] && PROFILE="Severance-SelfTest-Bob123"
REPO="$(cd "$(dirname "$0")/.." && pwd)"
BASE="$(cygpath -u "$APPDATA")/Thunderstore Mod Manager/DataFolder/LethalCompany/profiles/$PROFILE"
RESULTS="$BASE/BepInEx/Severance-selftest.txt"
STEAM="/c/Program Files (x86)/Steam/steam.exe"
DLL="$REPO/src/SeverancePackage/bin/Release/netstandard2.1/SeverancePackage.dll"
OUT="$REPO/results/$(date +%Y-%m-%d--%H-%M-%S)-$1${2:+-$2}"
# tasklist's first line is blank when the game IS open, so search all of it
running() { tasklist //FI "IMAGENAME eq Lethal Company.exe" //NH | grep -qi "lethal company"; }

if running; then echo "Lethal Company is already open: not starting."; exit 2; fi
[ -d "$BASE/BepInEx/core" ] || { echo "No profile called $PROFILE."; exit 2; }
[ -f "$DLL" ] || { echo "Build the mod first."; exit 2; }
FREE=$(powershell -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)" | tr -d '\r')
echo "Memory free: $FREE MB"
[ "$FREE" -ge 5500 ] || { echo "Not enough memory free: not starting."; exit 3; }

mkdir -p "$OUT" "$BASE/BepInEx/plugins/SeverancePackage" || exit 2
python -I "$REPO/tools/save_guard.py" selftest > "$OUT/save-guard-selftest.txt" || { echo "The save guard's own tests failed: not starting."; exit 4; }
python -I "$REPO/tools/save_guard.py" before "$(cygpath -w "$OUT/saves-before")" || { echo "Couldn't copy the saves: not starting."; exit 4; }
cp "$DLL" "$BASE/BepInEx/plugins/SeverancePackage/" && cmp -s "$DLL" "$BASE/BepInEx/plugins/SeverancePackage/SeverancePackage.dll" || exit 2
rm -f "$RESULTS" "$BASE/BepInEx/LogOutput.log"

FLAGS="--severance-selftest"; [ "$1" = "control" ] && FLAGS="$FLAGS --severance-control"
echo "Starting Lethal Company ($PROFILE, $1)..."
# from outside this folder: Steam can stay open, and Windows can't rename the folder it was started from
cd / || exit 2
"$STEAM" -applaunch 1966720 --doorstop-enabled true --doorstop-target-assembly "$(cygpath -w "$BASE/BepInEx/core/BepInEx.Preloader.dll")" $FLAGS >/dev/null 2>&1 </dev/null &

i=0; while [ $i -lt 90 ] && ! running; do sleep 2; i=$((i+1)); done
if ! running; then
  echo "The game didn't start. It could still open late, so the saves haven't been put back. Check that it's closed, then run:"
  echo "  python -I tools/save_guard.py after \"$OUT/saves-before\""
  exit 1
fi
# the mod stops itself after 25 minutes, so give it up to 30 before saying it's stuck
i=0; while [ $i -lt 900 ] && running; do sleep 2; i=$((i+1)); done
cp "$BASE/BepInEx/LogOutput.log" "$OUT/" 2>/dev/null
cp "$RESULTS" "$OUT/" 2>/dev/null
if running; then
  # never close it by name: it might not be the test's game
  echo "FAILED: the game is still open, so the saves haven't been put back. Once it's closed, run:"
  echo "  python -I tools/save_guard.py after \"$OUT/saves-before\""
  exit 1
fi
sleep 3
python -I "$REPO/tools/save_guard.py" after "$(cygpath -w "$OUT/saves-before")" | tee "$OUT/saves-after.txt"
grep -q "^all .* match the snapshot" "$OUT/saves-after.txt" || { echo "FAILED: the saves don't match. Don't run anything else until that's fixed."; exit 5; }
[ -f "$RESULTS" ] || { echo "No results. See $OUT/LogOutput.log"; exit 1; }
cat "$RESULTS"
head -1 "$RESULTS" | grep -q "^ALL PASSED"
