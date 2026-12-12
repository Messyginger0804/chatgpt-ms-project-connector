"""Run contract tests when present; reject incomplete contract checkouts."""
import argparse
import os
from pathlib import Path
import subprocess
import sys

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--install", action="store_true", help="Install pinned test dependencies before running.")
args = parser.parse_args()
root = Path(__file__).resolve().parents[1]
required = ["contracts/schedule-v1.schema.json", "fixtures", "tests/test_schema.py", "tests/requirements.txt"]
present = [(root / path).exists() for path in required]
if not any(present):
    message = "Contract tests NOT RUN: documentation/CI-only revision; schedule contract is not present."
    print(message)
    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a", encoding="utf-8") as output:
            output.write(f"- {message}\n")
    raise SystemExit(0)
if not all(present):
    raise SystemExit("Incomplete contract checkout; missing: " + ", ".join(p for p, exists in zip(required, present) if not exists))
if args.install:
    subprocess.run([sys.executable, "-m", "pip", "install", "-r", "tests/requirements.txt"], cwd=root, check=True)
subprocess.run([sys.executable, "-m", "unittest", "discover", "-s", "tests", "-p", "test_*.py", "-v"], cwd=root, check=True)
