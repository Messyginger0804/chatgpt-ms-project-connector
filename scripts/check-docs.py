"""Check repository-authored Markdown links, not downloaded API snapshots."""
from pathlib import Path
import argparse
import re
from urllib.parse import unquote, urlsplit

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
ROOT = parser.parse_args().root.resolve()
files = [ROOT / "README.md"]
files += [p for p in [ROOT / "CONTEXT.md"] if p.exists()]
for directory in ["docs", "probes", ".github"]:
    files += sorted((ROOT / directory).rglob("*.md"))
errors = []
checked = 0
for path in files:
    if "docs/reference/snapshots" in path.relative_to(ROOT).as_posix():
        continue  # Snapshots preserve external sites' own relative API links.
    for link in re.findall(r"\]\(([^)]+)\)", path.read_text(encoding="utf-8")):
        parsed = urlsplit(link)
        if parsed.scheme or parsed.netloc or not parsed.path:
            continue
        relative = unquote(parsed.path)
        target = ((ROOT / relative.lstrip("/")) if relative.startswith("/") else path.parent / relative).resolve()
        if not target.is_relative_to(ROOT) or not target.exists():
            errors.append(f"{path.relative_to(ROOT)}: broken local link: {link}")
        checked += 1
if errors:
    raise SystemExit("\n".join(errors))
print(f"PASS: {checked} local documentation links resolve (downloaded snapshot links excluded).")
