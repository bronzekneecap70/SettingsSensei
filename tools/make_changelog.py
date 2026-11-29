"""Writes CHANGELOG.md from changelog.json (the program and the relay read the .json file).

Run after every change in changelog.json:  python tools/make_changelog.py
"""
import json
import pathlib

root = pathlib.Path(__file__).resolve().parent.parent
data = json.loads((root / "changelog.json").read_text(encoding="utf-8"))
lines = ["# Change log", "",
         "All changes to Settings Sensei. The newest version is first.",
         "Download the newest version from the [Releases](../../releases/latest) page.", ""]
for entry in data["versions"]:
    date = entry.get("date", "")
    lines.append(f"## {entry['version']}" + (f" ({date})" if date else ""))
    lines.append("")
    lines += [f"- {change}" for change in entry["changes"]]
    lines.append("")
(root / "CHANGELOG.md").write_text("\n".join(lines), encoding="utf-8", newline="\n")
print("CHANGELOG.md written")
