#!/usr/bin/env bash
# Builds the signed Google Play App Bundle (android/reelempire.aab) with Unity in batch mode, so no dialog can stall it
# (the dependency resolver the AdMob plugin runs before each Android build would ask in an open Editor; batch mode
# takes the default). The project must not be open in an Editor: build from a second worktree so the main checkout
# stays on iOS:
#   git worktree add ../reelempire-android feat/android && ../reelempire-android/Tools/android-build.sh
# (copying Library/ over first saves the long first import: rsync -a --exclude '*.lock' --exclude EditorInstance.json).
# The upload key stays outside the repo: ~/.android-keys/reelempire-upload.{jks,properties} (keystore=, alias=,
# password=; back them up: Play only accepts bundles signed with this key, though Play support can reset a lost one).
# The script never prints them; BuildScript.BuildAndroid clears them from ProjectSettings after the build.
# The version code is the commit count, so it grows with every merge; override with ANDROID_VERSION_CODE.
# Only one batch Unity at a time on this machine: set UNITY_LOCK to a lock file to wait for it (flock).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
KEYS="${ANDROID_KEY_PROPERTIES:-$HOME/.android-keys/reelempire-upload.properties}"
[ -r "$KEYS" ] || { echo "missing upload key properties: $KEYS"; exit 1; }
if unity status 2>/dev/null | awk -v r="$ROOT" '$3 == r' | grep -q .; then
  echo "close the Editor that has $ROOT open first (batch mode needs the project to itself)"; exit 1
fi
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")/Editor/Unity}"
prop() { sed -n "s/^$1=//p" "$KEYS" | head -1; }
export ANDROID_KEYSTORE="$(prop keystore)" ANDROID_KEY_ALIAS="$(prop alias)" ANDROID_KEYSTORE_PASSWORD="$(prop password)"
export ANDROID_VERSION_CODE="${ANDROID_VERSION_CODE:-$(git -C "$ROOT" rev-list --count HEAD)}"
LOG="$ROOT/android/build.log"
mkdir -p "$ROOT/android"
rm -f "$ROOT/Temp/UnityLockfile"     # left behind by a killed Editor, it makes the batch run refuse the project
LOCK=()
[ -n "${UNITY_LOCK:-}" ] && LOCK=(flock "$UNITY_LOCK")
START=$(date +%s)
set +e
"${LOCK[@]}" "$UNITY" -batchmode -quit -nographics -projectPath "$ROOT" -buildTarget Android \
  -executeMethod ReelEmpire.EditorTools.BuildScript.BuildAndroid -logFile "$LOG"
code=$?
set -e
unset ANDROID_KEYSTORE_PASSWORD
echo "Unity ran $(( $(date +%s) - START ))s, versionCode $ANDROID_VERSION_CODE"
grep "\[ReelEmpire\] Android build" "$LOG" | tail -2 || true
grep -E "error CS|BUILD FAILED|What went wrong" -A3 "$LOG" | head -20 || true
[ $code -eq 0 ] || { echo "Unity exited $code (full log: $LOG)"; exit $code; }
ls -lh "$ROOT/android/reelempire.aab"
