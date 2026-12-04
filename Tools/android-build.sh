#!/usr/bin/env bash
# Builds the signed Google Play App Bundle (android/reelempire.aab) in a running Editor that has this project open
# (needs the Android Build Support module: unity install-modules -m android). Only one Editor at a time on this
# machine: switching it to Android reimports for a while, and Tools/ios-export.sh switches it back.
# The upload key stays outside the repo: ~/.android-keys/reelempire-upload.{jks,properties} (keystore=, alias=,
# password=; back them up: Play only accepts bundles signed with this key, though Play support can reset a lost one).
# The script never prints them; BuildScript.BuildAndroid clears the passwords from ProjectSettings after the build.
# The version code is the commit count, so it grows with every merge; override with ANDROID_VERSION_CODE.
#   Tools/android-build.sh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
KEYS="${ANDROID_KEY_PROPERTIES:-$HOME/.android-keys/reelempire-upload.properties}"
[ -r "$KEYS" ] || { echo "missing upload key properties: $KEYS"; exit 1; }
CODE="${ANDROID_VERSION_CODE:-$(git -C "$ROOT" rev-list --count HEAD)}"
LOG=~/.config/unity3d/Editor.log
PID=$(unity status 2>/dev/null | awk -v r="$ROOT" '$3 == r { print $5 }' | head -1)
[ -n "$PID" ] || { echo "no Editor has $ROOT open (unity open $ROOT --until-ready)"; exit 1; }
[ -r "/proc/$PID/fd/1" ] && LOG="/proc/$PID/fd/1"
unity command --project-path "$ROOT" editor.playmode stop >/dev/null 2>&1 || true
unity status --until-ready >/dev/null
BEFORE=$(grep -c "\[ReelEmpire\] Android build \(Succeeded\|Failed\|Cancelled\|Unknown\) in" "$LOG" 2>/dev/null || true)
# The eval's own timeout is shorter than a first IL2CPP build; the build carries on in the Editor, so wait for its
# result line in the log.
unity command --project-path "$ROOT" script eval --timeout 3000 --code \
  "ReelEmpire.EditorTools.BuildScript.BuildAndroid(\"$KEYS\", $CODE); return 0;" >/dev/null 2>&1 || true
for i in $(seq 1 720); do
  [ "$(grep -c "\[ReelEmpire\] Android build \(Succeeded\|Failed\|Cancelled\|Unknown\) in" "$LOG" 2>/dev/null || true)" -gt "${BEFORE:-0}" ] && break
  sleep 5
done
sleep 2
RESULT=$( (grep "\[ReelEmpire\] Android build \(Succeeded\|Failed\|Cancelled\|Unknown\) in" "$LOG" || true) | tail -1)
echo "$RESULT"
# The build rewrites these; the project's own copies are the ones to keep.
(cd "$ROOT" && git checkout -q Assets/Settings ProjectSettings/ProjectSettings.asset ProjectSettings/TimeManager.asset 2>/dev/null || true; rm -rf Assets/Resources/PerformanceTestRun*)
echo "$RESULT" | grep -q "Succeeded" || { echo "Android build failed: see the Editor log"; exit 1; }
ls -lh "$ROOT/android/reelempire.aab"
echo "upload android/reelempire.aab in Play Console (internal testing first); see docs/ANDROID.md"
