"""Writes data/manifest.json: the data version and the SHA-256 of every data file.

Run it after every change in data/. When a file changed, the version goes up by one.
The program and the relay use the manifest to find newer data files and to check them.
"""
import hashlib, json, pathlib, sys

root = pathlib.Path(__file__).resolve().parent.parent / "data"
manifest_path = root / "manifest.json"

files = {}
for f in sorted(root.rglob("*.json")):
    rel = f.relative_to(root).as_posix()
    if rel == "manifest.json":
        continue
    # Line ends are made "\n" first, so a Windows checkout (\r\n) gives the same hash.
    files[rel] = hashlib.sha256(f.read_bytes().replace(b"\r\n", b"\n")).hexdigest()

old = json.loads(manifest_path.read_text(encoding="utf-8")) if manifest_path.exists() else {"version": 0, "files": {}}
version = old["version"] + (1 if old.get("files") != files else 0)
text = json.dumps({"version": version, "files": files}, indent=2) + "\n"
manifest_path.write_text(text, encoding="utf-8", newline="\n")
print(f"data version {version}, {len(files)} files")
