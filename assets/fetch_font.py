"""Downloads the UI font at build time (it is not stored in the repository).

Shojumaru by Astigmatic, SIL Open Font License 1.1, from the Google Fonts repository.
The files are pinned to one commit and checked with SHA-256, so the build always gets
exactly these bytes. The license text is built into the program next to the font.
"""
import hashlib
import os
import urllib.request

COMMIT = "5026800714d07231937d92eb4cceabf06e05d74e"
BASE = f"https://raw.githubusercontent.com/google/fonts/{COMMIT}/ofl/shojumaru/"
FILES = {
    "Shojumaru-Regular.ttf": "8607110ef45da664861c72d95fb804c3609169ebfd2a380cb47b353a7b241c75",
    "OFL.txt": "ee81f11dd1970e9749afd2a572256f8eefce65532872762a4d7a3d5daa0812c8",
}
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fonts")


def _sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def fetch() -> None:
    os.makedirs(OUT, exist_ok=True)
    for name, expected in FILES.items():
        path = os.path.join(OUT, name)
        if os.path.exists(path):
            with open(path, "rb") as f:
                if _sha256(f.read()) == expected:
                    continue
        with urllib.request.urlopen(BASE + name, timeout=60) as response:
            data = response.read()
        if _sha256(data) != expected:
            raise SystemExit(f"{name}: checksum does not match. Build stopped.")
        with open(path, "wb") as f:
            f.write(data)


if __name__ == "__main__":
    fetch()
