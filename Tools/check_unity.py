"""Check the tracked Unity project before import. Defaults to the staged Git tree."""
import hashlib
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def package_hash(content):
    canonical = json.dumps(json.loads(content), sort_keys=True, separators=(",", ":"))
    return hashlib.sha256(canonical.encode()).hexdigest()


def check(tree):
    files = {}
    errors = []
    for row in git("ls-tree", "-r", "-z", tree).decode().split("\0"):
        if not row:
            continue
        info, path = row.split("\t", 1)
        mode, _, oid = info.split()
        files[path] = oid
        if path.startswith("Assets/") and mode not in {"100644", "100755"}:
            errors.append(f"Unsupported asset type: {path}")

    paths = {p for p in files if p.startswith("Assets/")}
    dirs = {p[:i] for p in paths for i, ch in enumerate(p) if ch == "/" and i > 6}
    assets = dirs | {p for p in paths if not p.endswith(".meta")}
    metas = {p[:-5] for p in paths if p.endswith(".meta")}
    for p in sorted(assets - metas):
        errors.append(f"Missing .meta: {p}")
    for p in sorted(metas - assets):
        errors.append(f"Missing asset: {p}.meta")
    case = {}
    for p in sorted(paths | dirs):
        if p.casefold() in case:
            errors.append(f"Case collision: {p} / {case[p.casefold()]}")
        case[p.casefold()] = p

    # Read Git blobs directly. Unity can rewrite a duplicate GUID during import.
    seen = {}
    with subprocess.Popen(["git", "cat-file", "--batch"], cwd=ROOT,
                          stdin=subprocess.PIPE, stdout=subprocess.PIPE) as proc:
        for p in sorted(metas):
            proc.stdin.write((files[p + ".meta"] + "\n").encode())
            proc.stdin.flush()
            size = int(proc.stdout.readline().split()[2])
            data = proc.stdout.read(size)
            proc.stdout.read(1)
            ids = re.findall(rb"(?m)^guid: ([0-9a-fA-F]{32})[ \t\r]*$", data)
            if len(ids) != 1 or int(ids[0], 16) == 0:
                errors.append(f"Invalid GUID: {p}")
                continue
            guid = ids[0].lower()
            if guid in seen:
                errors.append(f"Duplicate GUID: {p} / {seen[guid]}")
            seen[guid] = p
        proc.stdin.close()
        if proc.wait():
            raise RuntimeError("git cat-file failed")

    expected = json.loads((ROOT / "Tools/unity-versions.json").read_text(encoding="utf-8"))
    version = git("show", tree + ":ProjectSettings/ProjectVersion.txt").decode().splitlines()
    if version != expected["editor"]:
        errors.append("Unity Editor version differs from Tools/unity-versions.json")
    for name in ("manifest.json", "packages-lock.json"):
        digest = package_hash(git("show", f"{tree}:Packages/{name}"))
        if digest != expected[name]:
            errors.append(f"Packages/{name} changed (sha256 {digest})")
    print(f"Checked {len(metas)} Unity GUIDs, asset pairs, editor and packages.")
    for error in errors:
        print(error)
    return bool(errors)


if __name__ == "__main__":
    rev = sys.argv[1] if len(sys.argv) > 1 else git("write-tree").decode().strip()
    sys.exit(check(rev))
