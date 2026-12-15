#!/usr/bin/env python3
"""Makes the player-facing changelog for the app from changelog.md: from "## Unreleased" (titled with the app's
version) to the end, leaving out personal-build entries, which are never public,
and the rewrite's internal preview heading.

usage: public-changelog.py CHANGELOG.md VERSION OUT [public|personal]"""
import re, sys

src, version, out = sys.argv[1], sys.argv[2], sys.argv[3]
variant = sys.argv[4] if len(sys.argv) > 4 else "public"
lines = open(src, encoding="utf-8").read().splitlines()
start = next(i for i, l in enumerate(lines) if l.startswith("## Unreleased"))
lines = lines[start:]
lines[0] = "## " + version

PUBLIC_WORDING = [
    (" (with the add-ons you have)", ""),
    ("also removes its add-ons; they're moved to the _to_delete folder in Accessibility. Before, an add-on left behind came back the next time you installed.",
     "also removes everything it added to the mod's folder; it's moved to the _to_delete folder in Accessibility."),
    (" and add-on updates", ""),
]

# Group into entries: a bullet and its indented continuation lines
result, entry = [], []
def flush():
    global entry
    if entry:
        text = " ".join(entry)
        personal = re.match(r"- (Personal build|Personal installs|Personal)\b", entry[0])
        if variant == "personal":
            result.extend(entry)
        elif not personal:
            # The add-ons aren't public (player, 30 November 2026: unfinished, not to be
            # finished publicly): entries about them are left out, and mentions in other entries are taken out
            for old, new in PUBLIC_WORDING:
                text = text.replace(old, new)
            if not re.search(r"add-on|addon", text, re.I):
                result.append(text)
    entry = []
for l in lines:
    if l.startswith("- "):
        flush(); entry = [l]
    elif l.startswith("  ") and entry:
        entry.append(l)
    else:
        flush()
        if l.startswith("Rewrite preview"):
            continue
        result.append(l)
flush()
open(out, "w", encoding="utf-8").write("\n".join(result) + "\n")
