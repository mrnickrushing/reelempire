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
import hashlib, json, os, plistlib, shutil, subprocess, sys, tempfile

REPO = "mrnickrushing/reelempire"


def fail(why):
    print("export check FAILED: " + why, flush=True)      # stdout: the build logs show it beside the step
    sys.exit(1)


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def on_main(commit):
    """True if the commit is main or an ancestor of it. Asked of git itself (a commits-only clone of main: no API rate
    limit, git's own TLS), then of GitHub's API through curl if git can't reach the repo. Python's own HTTPS isn't used:
    some Mac Pythons ship without certificates."""
    tmp = tempfile.mkdtemp()
    try:
        clone = subprocess.run(["git", "clone", "-q", "--bare", "--filter=tree:0", "--single-branch", "--branch", "main",
                                "https://github.com/%s.git" % REPO, tmp], capture_output=True, text=True, timeout=300)
        if clone.returncode == 0:
            r = subprocess.run(["git", "-C", tmp, "merge-base", "--is-ancestor", commit, "main"], capture_output=True)
            return r.returncode == 0       # 1: not an ancestor; 128: a commit main doesn't hold
        print("git couldn't fetch main (%s); asking the API" % clone.stderr.strip()[-200:])
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    api = subprocess.run(["curl", "-fsSL", "--retry", "3", "-H", "Accept: application/vnd.github+json",
                          "https://api.github.com/repos/%s/compare/main...%s" % (REPO, commit)], capture_output=True, text=True)
    if api.returncode != 0:
        fail("couldn't find out whether %s is on main (%s)" % (commit, api.stderr.strip()[-200:]))
    return json.loads(api.stdout).get("status") in ("identical", "behind")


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
