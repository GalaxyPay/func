"""Write a GitHub release body from a version's section of docs/changelog.md.

Usage: release-notes.py VERSION [PREVIOUS_TAG]

The bullets are copied as they are, with the docs' bold removed and the docs'
own links (/page#anchor) pointed at the docs site. A release with only
behind-the-scenes changes has no section, so its body is only the compare link.
"""

import re
import sys
from pathlib import Path

REPO = "https://github.com/GalaxyPay/func"
DOCS = "https://func.algo.xyz"
CHANGELOG = Path(__file__).resolve().parents[2] / "docs" / "changelog.md"


def section(version: str) -> list[str]:
    lines, inside = [], False
    for line in CHANGELOG.read_text(encoding="utf-8").splitlines():
        if line.startswith("## "):
            if inside:
                break
            inside = line[3:].strip() == version
        elif inside:
            lines.append(line)
    return lines


def convert(line: str) -> str:
    line = re.sub(r"^- ", "* ", line)
    line = line.replace("**", "")
    return re.sub(r"\]\(/", f"]({DOCS}/", line)


def main() -> None:
    version = sys.argv[1].removeprefix("v")
    previous = sys.argv[2] if len(sys.argv) > 2 else ""

    # Skip the date line (_2026-12-21_) and blank lines around the bullets.
    bullets = [convert(l) for l in section(version) if l.strip() and not re.fullmatch(r"_.*_", l.strip())]

    parts = []
    if bullets:
        parts.append("## What's Changed\n" + "\n".join(bullets))
    if previous:
        parts.append(f"**Full Changelog**: {REPO}/compare/{previous}...v{version}")
    print("\n\n".join(parts))


if __name__ == "__main__":
    main()
