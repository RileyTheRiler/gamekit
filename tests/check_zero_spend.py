#!/usr/bin/env python3
"""
Zero-spend / zero-paid-API-key audit for GameKit.
Scans tracked code, shader, script, and config files to ensure no paid API keys,
paid media/LLM endpoints, or secret tokens creep into the repository.
"""

from __future__ import annotations

import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SELF_REL = "tests/check_zero_spend.py"

SCAN_EXTENSIONS = {
    ".cs",
    ".py",
    ".gd",
    ".ps1",
    ".sh",
    ".json",
    ".shader",
    ".hlsl",
    ".yml",
    ".yaml",
    ".toml",
    ".cfg",
    ".ini",
    ".env",
}

SKIP_DIRS = {".git", "Library", "Temp", "Logs", "obj", "bin", "__pycache__"}

FORBIDDEN_PATTERNS: list[tuple[str, re.Pattern[str]]] = [
    ("paid API key env var", re.compile(
        r"\b("
        r"OPENAI_API_KEY|ANTHROPIC_API_KEY|ELEVENLABS_API_KEY|HIGGSFIELD_API_KEY|"
        r"MESHY_API_KEY|TRIPO_API_KEY|REPLICATE_API_TOKEN|STABILITY_API_KEY|"
        r"MIDJOURNEY_API_KEY|RUNWAY_API_KEY|LUMA_API_KEY|GEMINI_API_KEY"
        r")\b"
    )),
    ("hardcoded API key prefix", re.compile(r"\b(sk-ant-[A-Za-z0-9_-]{10,}|sk-proj-[A-Za-z0-9_-]{10,}|AIzaSy[A-Za-z0-9_-]{20,})\b")),
    ("paid API endpoint", re.compile(
        r"(api\.openai\.com|api\.anthropic\.com|api\.elevenlabs\.io|"
        r"api\.meshy\.ai|api\.tripo3d\.ai|api\.replicate\.com|"
        r"api\.stability\.ai|higgsfield\.ai)",
        re.IGNORECASE,
    )),
]


def list_tracked_files() -> list[str]:
    try:
        out = subprocess.check_output(
            ["git", "-c", "core.quotepath=false", "ls-files", "--cached", "--others", "--exclude-standard"],
            cwd=str(ROOT),
            text=True,
            stderr=subprocess.DEVNULL,
        )
        return [line.strip() for line in out.splitlines() if line.strip()]
    except Exception:
        files: list[str] = []
        for dirpath, dirnames, filenames in os.walk(ROOT):
            dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
            for fn in filenames:
                rel = (Path(dirpath) / fn).relative_to(ROOT).as_posix()
                files.append(rel)
        return files


def main() -> int:
    files = list_tracked_files()
    checked = 0
    violations: list[str] = []

    for rel in files:
        if rel == SELF_REL:
            continue
        p = ROOT / rel
        if not p.is_file():
            continue
        if p.suffix.lower() not in SCAN_EXTENSIONS and p.name != ".env":
            continue
        checked += 1
        try:
            text = p.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        for lineno, line in enumerate(text.splitlines(), start=1):
            for label, regex in FORBIDDEN_PATTERNS:
                if regex.search(line):
                    violations.append(f"{rel}:{lineno}: {label}: {line.strip()[:120]}")

    if violations:
        print(f"ZERO-SPEND AUDIT FAILED ({len(violations)} violation(s) in {checked} files):", file=sys.stderr)
        for v in violations:
            print(f"  {v}", file=sys.stderr)
        return 1

    print(f"ZERO-SPEND AUDIT PASS ({checked} tracked files checked, 0 paid API keys or endpoints)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
