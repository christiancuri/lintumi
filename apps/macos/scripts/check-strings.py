#!/usr/bin/env python3
"""Checks that every L("...") in the app is in the String Catalog, in both languages, and that nothing there is unused."""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent / "Lintumi"
CALL = re.compile(r'\bL\("((?:[^"\\]|\\\((?:[^()"]|"[^"]*"|\((?:[^()"]|"[^"]*"|\([^()]*\))*\))*\)|\\.)*)"\)')
VALUE = re.compile(r'\\\(((?:[^()"]|"[^"]*"|\((?:[^()"]|"[^"]*"|\([^()]*\))*\))*)\)')


def key(text):
    return VALUE.sub(lambda m: "%lld" if m.group(1).endswith(".count") else "%@", text)


used = {key(m.group(1)) for f in ROOT.rglob("*.swift") for m in CALL.finditer(f.read_text())}
strings = json.loads((ROOT / "Localizable.xcstrings").read_text())["strings"]
problems = [f"missing: {k}" for k in sorted(used - strings.keys())] + [f"unused: {k}" for k in sorted(strings.keys() - used)]
problems += [f"no {lang}: {k}" for k, v in strings.items() for lang in ("en", "pt-BR") if lang not in v.get("localizations", {})]
print("\n".join(problems) or f"{len(used)} strings, both languages")
sys.exit(1 if problems else 0)
