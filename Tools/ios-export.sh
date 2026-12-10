#!/usr/bin/env bash
# Exports the iOS Xcode project from the running Editor (local Unity license) and publishes it on the `ios-latest`
# GitHub release, with a stamp that ties it to the commit it came from. The signing jobs (EAS .eas/build/ios-unity.yml,
# Codemagic reelempire-testflight in the train app) run .eas/check-export.py first and refuse an export whose zip,
# stamp, commit or version don't match.
#   Tools/ios-export.sh            # needs the iOS Build Support module: unity install-modules -m ios
#   Tools/ios-export.sh --local    # export only, no upload (allowed with uncommitted edits)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
LOCAL=0; [ "${1:-}" = "--local" ] && LOCAL=1

# Only a committed state is published. The Unity Pipeline package (local dev tool) and the Editor's own settings may
# differ from the commit: they don't change the game.
LOCAL_ONLY='^(Packages/manifest\.json|Packages/packages-lock\.json|ProjectSettings/EditorSettings\.asset|ProjectSettings/Packages/com\.unity\.pipeline/.*)$'
DIRTY=$(git status --porcelain --untracked-files=no | cut -c4- | grep -Ev "$LOCAL_ONLY" || true)
CLEAN=true; [ -n "$DIRTY" ] && CLEAN=false
if [ "$LOCAL" = 0 ] && [ "$CLEAN" = false ]; then
  echo "uncommitted edits; commit (and merge) them first, or use --local:"; echo "$DIRTY" | sed 's/^/  /'; exit 1
fi
COMMIT=$(git rev-parse HEAD)
VERSION=$(awk '/^  bundleVersion:/ { print $2 }' ProjectSettings/ProjectSettings.asset)
RUN="$(date -u +%Y%m%dT%H%M%SZ)-$$"
echo "exporting $COMMIT (version $VERSION), run $RUN"

# The build rewrites these files. Keep whatever is in them now (a developer's edits too) and put it back afterwards.
KEEP=(ProjectSettings/ProjectSettings.asset ProjectSettings/TimeManager.asset)
while IFS= read -r f; do KEEP+=("$f"); done < <(find Assets/Settings -type f 2>/dev/null)
SNAP=$(mktemp -d)
for f in "${KEEP[@]}"; do mkdir -p "$SNAP/$(dirname "$f")"; cp -p "$f" "$SNAP/$f"; done
restore() {
  for f in "${KEEP[@]}"; do cp -p "$SNAP/$f" "$f"; done
  # Files the build added to Assets/Settings (none of them were there before).
  find Assets/Settings -type f 2>/dev/null | while IFS= read -r f; do [ -e "$SNAP/$f" ] || rm -f "$f"; done
  rm -rf "$SNAP" Assets/Resources/PerformanceTestRun*
}
trap restore EXIT

unity command --project-path "$ROOT" editor.playmode stop >/dev/null 2>&1 || true
unity status --until-ready >/dev/null
RESULT="$ROOT/Temp/ios-export-$RUN.txt"
rm -f "$RESULT"
# An open Editor keeps the player settings it loaded: after a pull that changed the version it would still build the
# old one (the check below caught exactly that), so the committed version is set for the build.
# The eval's own timeout is short; the build carries on in the Editor, which writes this run's result to its own file.
unity command --project-path "$ROOT" script eval --timeout 3000 --code \
  "UnityEditor.PlayerSettings.iOS.appleDeveloperTeamID = \"PH4AKDQ4Q7\"; UnityEditor.PlayerSettings.bundleVersion = \"$VERSION\"; ReelEmpire.EditorTools.BuildScript.BuildIos(\"$RUN\"); return 0;" >/dev/null 2>&1 || true
for i in $(seq 1 360); do [ -s "$RESULT" ] && break; sleep 5; done
[ -s "$RESULT" ] || { echo "no result from the Editor for run $RUN after 30 minutes"; exit 1; }
cat "$RESULT"
grep -q "iOS build Succeeded" "$RESULT"
rm -f "$RESULT"

# The stamp inside the export; the release's copy adds the zip's hash.
STAMP_FIELDS=$(printf '"commit": "%s", "version": "%s", "run": "%s", "clean": %s, "exported_at": "%s"' \
  "$COMMIT" "$VERSION" "$RUN" "$CLEAN" "$(date -u +%Y-%m-%dT%H:%M:%SZ)")
echo "{ $STAMP_FIELDS }" > ios/reelempire-export.json
[ "$LOCAL" = 1 ] && { echo "exported to ios/ (not published)"; exit 0; }

OUT="/mnt/storage/reelempire-export"; [ -d /mnt/storage ] || OUT="${TMPDIR:-/tmp}/reelempire-export"
mkdir -p "$OUT"
ZIP="$OUT/ios-xcode.zip"   # the asset keeps this file name
rm -f "$ZIP"
zip -qry "$ZIP" ios -x "ios/*_DoNotShip/*"
echo "{ $STAMP_FIELDS, \"zip_sha256\": \"$(sha256sum "$ZIP" | cut -d' ' -f1)\" }" > "$OUT/ios-export.json"
ls -lh "$ZIP"
# Check it exactly as the signing jobs will before publishing (the commit must already be on main).
rm -rf "$OUT/check" && mkdir -p "$OUT/check" && unzip -q "$ZIP" -d "$OUT/check"
python3 .eas/check-export.py "$ZIP" "$OUT/ios-export.json" "$OUT/check"
rm -rf "$OUT/check"
gh release view ios-latest >/dev/null 2>&1 || gh release create ios-latest --prerelease --title "iOS Xcode export" --notes "Exported Xcode project for the signing jobs (Tools/ios-export.sh)."
gh release upload ios-latest "$ZIP" "$OUT/ios-export.json" --clobber
gh release edit ios-latest --notes "Exported from $COMMIT (version $VERSION), run $RUN. Checked by .eas/check-export.py before signing."
echo "uploaded $COMMIT; start the reelempire-testflight workflow in Codemagic (train app, branch codemagic/reelempire) with EXPECT_COMMIT=$COMMIT"
