#!/usr/bin/env python3
"""Refuses to sign an iOS export that can't be traced to a committed, released state of the game.

Tools/ios-export.sh publishes two assets on the ios-latest release: ios-xcode.zip and ios-export.json (the stamp: the
commit exported from, the app version, the export's own run id and the zip's SHA-256). The same stamp, without the
hash, is inside the zip as ios/reelempire-export.json. This checks, before anything is signed:

  * the zip is the one the stamp describes (an upload cut short, or a zip and stamp from two runs, fail here);
  * the stamp inside the zip is the same export (same commit and run);
  * the export came from a clean tree (no edits that aren't in a commit);
  * the commit is on main of mrnickrushing/reelempire (asked of GitHub's public API);
  * the version in the Xcode project's Info.plist is the stamped one;
  * if EXPECT_COMMIT is set (a full or short hash), the export is of exactly that commit.

Usage: check-export.py <ios-xcode.zip> <ios-export.json> <unzipped-root>   (the root holds ios/)
Standard library only: it runs on the EAS and Codemagic Macs as it is.
"""
import hashlib, json, os, plistlib, sys, urllib.request

REPO = "mrnickrushing/reelempire"


def fail(why):
    print("export check FAILED: " + why, file=sys.stderr)
    sys.exit(1)


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def on_main(commit):
    """True if the commit is main or an ancestor of it: comparing main...commit, GitHub answers 'behind' (the commit
    is older than main and inside it) or 'identical'."""
    url = "https://api.github.com/repos/%s/compare/main...%s" % (REPO, commit)
    req = urllib.request.Request(url, headers={"Accept": "application/vnd.github+json", "User-Agent": "export-check"})
    token = os.environ.get("GITHUB_TOKEN")
    if token:
        req.add_header("Authorization", "Bearer " + token)
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            status = json.load(r).get("status")
    except Exception as e:  # noqa: BLE001 - any failure to prove it is a failure
        fail("couldn't ask GitHub whether %s is on main (%s)" % (commit, e))
    return status in ("identical", "behind")


def main():
    if len(sys.argv) != 4:
        fail("usage: check-export.py <zip> <stamp.json> <root>")
    zip_path, stamp_path, root = sys.argv[1:]
    try:
        stamp = json.load(open(stamp_path))
    except Exception as e:  # noqa: BLE001
        fail("no readable stamp (%s): export with a Tools/ios-export.sh that writes one" % e)
    for key in ("commit", "version", "run", "zip_sha256", "clean"):
        if key not in stamp:
            fail("the stamp has no " + key)
    got = sha256(zip_path)
    if got != stamp["zip_sha256"]:
        fail("the zip (%s) isn't the one the stamp describes (%s): re-run Tools/ios-export.sh" % (got[:12], stamp["zip_sha256"][:12]))
    inner_path = os.path.join(root, "ios", "reelempire-export.json")
    try:
        inner = json.load(open(inner_path))
    except Exception as e:  # noqa: BLE001
        fail("no stamp inside the export (%s)" % e)
    for key in ("commit", "version", "run", "clean"):
        if inner.get(key) != stamp[key]:
            fail("the stamp inside the zip says %s=%r, the release's says %r" % (key, inner.get(key), stamp[key]))
    if stamp["clean"] is not True:
        fail("exported from a tree with uncommitted edits: commit them, merge, export again")
    expect = os.environ.get("EXPECT_COMMIT", "").strip()
    if expect and not stamp["commit"].startswith(expect):
        fail("expected an export of %s, this one is of %s" % (expect, stamp["commit"]))
    if not on_main(stamp["commit"]):
        fail("commit %s isn't on main of %s" % (stamp["commit"], REPO))
    with open(os.path.join(root, "ios", "Info.plist"), "rb") as f:
        version = plistlib.load(f).get("CFBundleShortVersionString")
    if version != stamp["version"]:
        fail("Info.plist has version %r, the stamp %r" % (version, stamp["version"]))
    print("export check passed: %s (version %s, run %s, exported %s)" % (stamp["commit"][:12], stamp["version"], stamp["run"], stamp.get("exported_at", "?")))


if __name__ == "__main__":
    main()
