#!/usr/bin/env python3
"""Roadmap Phase 8 groundwork: which screens are ready to leave build 54's code, and what still ties the mod to it.

Usage: python3 -I tools/retire-report.py [log files...]

From the logs (players' HearthstoneAccess.log files; with none given, the installed game's on this Mac):
  - every screen compared beside build 54 ("beside: <screen> <step>: ..."): how often the new reading was the same,
    different, or couldn't be read. "Ready to switch" means it was compared and never differed. Where it differed,
    the kinds of step that did (a step without its trailing number: "PLAY MINION", "turn"), with an example;
  - every fallback used ("fallback: <reader>: <what>"), and the days the logs cover. Phase 8 waits for a week of
    play with no fallback; days come from each session's "session date" line (the file's date for older logs).
From the source (the rewrite folder this script is in):
  - build 54's code: Mod/Classic, the Classic*.cs drivers, the classic-* and addon-* hooks, the files outside
    Mod/Classic that use its classes, the comparisons to remove as screens switch, the fallbacks, and the screen
    reads per area from the last build's measure (dist/measure.json).
Nothing is changed or deleted: the deletions are the maintainer's decision (roadmap Phase 8).
"""
import datetime
import json
import os
import re
import sys
from collections import Counter, OrderedDict, defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))  # rewrite/
MOD = os.path.join(ROOT, 'Mod')
CLASSIC = os.path.join(MOD, 'Classic')
MAC_LOGS = ['/Applications/Hearthstone/Accessibility/HearthstoneAccess/HearthstoneAccess.log.1',
            '/Applications/Hearthstone/Accessibility/HearthstoneAccess/HearthstoneAccess.log']

LINE = re.compile(r'^(\d\d:\d\d:\d\d\.\d{3}) (\S+)\s+(.*)$')
START = re.compile(r'^Hearthstone Access (.+?) starting\b')
DATE = re.compile(r'^session date: (\d{4}-\d{2}-\d{2})$')
SAME = re.compile(r': same(?: texts)? \(\d+(?: \w+)?\)$')
BESIDE_CALL = re.compile(r'\bBeside\.(?:Run|Compare|CompareSets|Value|CompareNarration)\(\s*"([^"]+)"')
FALLBACK_CALL = re.compile(r'\bFallbacks\.Used\(\s*"([^"]+)"')
# A type declaration and its modifiers (private nested types can't be used from other files, so they don't count)
TYPE_DECL = re.compile(r'^[ \t]*((?:\w+[ \t]+)*)(?:class|struct|enum|interface)[ \t]+([A-Z]\w*)', re.M)


def declared_types(code):
    return {name for modifiers, name in TYPE_DECL.findall(code) if 'private' not in modifiers.split()}


def cs_files(folder):
    for base, dirs, files in os.walk(folder):
        dirs[:] = [d for d in dirs if d not in ('bin', 'obj')]
        for f in sorted(files):
            if f.endswith('.cs'):
                yield os.path.join(base, f)


def read(path):
    with open(path, encoding='utf-8', errors='replace') as f:
        return f.read()


def code_only(text):
    # Comments and string literals out, so a class named in a comment or a message doesn't count as a use
    text = re.sub(r'/\*.*?\*/', ' ', text, flags=re.S)
    text = re.sub(r'//[^\n]*', ' ', text)
    text = re.sub(r"'(?:[^'\\\n]|\\.)'", "' '", text)
    text = re.sub(r'@"(?:[^"]|"")*"', '""', text)
    return re.sub(r'"(?:[^"\\\n]|\\.)*"', '""', text)


def rel(path):
    return os.path.relpath(path, ROOT)


# ---------- the logs ----------

class Screen:
    def __init__(self):
        self.verdicts = Counter()  # same, different, unreadable, no old reading, no data
        self.differing = OrderedDict()  # kind of step -> [count, example]
        self.same_kinds = Counter()  # kind of step -> times the same


def kind_of(step):
    return re.sub(r'(?: \d+)+$', '', step).strip() or step


def parse_logs(paths, known_screens):
    screens = defaultdict(Screen)
    fallbacks = Counter()
    fallback_days = set()
    scene_paths = OrderedDict()
    days = set()
    sessions = 0
    versions = Counter()
    by_length = sorted(known_screens, key=len, reverse=True)
    session_day = None  # carried into the next file: a log can be cut in two mid-session (oldest file first)
    for path in paths:
        file_day = datetime.date.fromtimestamp(os.path.getmtime(path)).isoformat()
        undated = False  # a session in this file had no date line (logs from before Phase 8)
        with open(path, encoding='utf-8', errors='replace') as f:
            for raw in f:
                m = LINE.match(raw.rstrip('\n'))
                if not m or m.group(2) != 'INFO':
                    continue
                text = m.group(3)
                start = START.match(text)
                if start:
                    sessions += 1
                    versions[start.group(1)] += 1
                    session_day = None
                    undated = True
                    continue
                date = DATE.match(text)
                if date:
                    session_day = date.group(1)
                    days.add(session_day)
                    undated = False
                    continue
                day = session_day or file_day
                if text.startswith('beside: ') and not text.startswith('beside this session'):
                    record_beside(text[len('beside: '):], screens, by_length)
                elif text.startswith('fallback: '):
                    what = re.sub(r' \([^()]*\)$', '', text[len('fallback: '):])
                    fallbacks[what] += 1
                    fallback_days.add(day)
                elif text.startswith('scene path: '):
                    scene_paths.setdefault(text[len('scene path: '):], None)
        if undated:
            days.add(file_day + ' (file date)')
    return screens, fallbacks, fallback_days, scene_paths, days, sessions, versions


def record_beside(rest, screens, by_length):
    if rest.startswith('narration: the new narrator failed'):
        screens['narration'].verdicts['unreadable'] += 1
        return
    screen = next((s for s in by_length if rest.startswith(s + ' ') or rest.startswith(s + ':')), None)
    if screen is None:
        screen = rest.split(' ', 1)[0]  # a dialog's class name (DialogData), one word
    after = rest[len(screen):].lstrip()
    step, _, verdict = after.partition(': ')
    s = screens[screen]
    if SAME.search(rest):
        s.verdicts['same'] += 1
        s.same_kinds[kind_of(step)] += 1
    elif verdict.startswith('the old reader failed'):
        s.verdicts['no old reading'] += 1
    elif verdict.startswith("the data couldn't be read"):
        s.verdicts['unreadable'] += 1
    elif verdict.startswith('no data to compare'):
        s.verdicts['no data'] += 1
    else:
        s.verdicts['different'] += 1
        kind = kind_of(step)
        entry = s.differing.setdefault(kind, [0, verdict])
        entry[0] += 1


def report_logs(paths, known_screens):
    print('From the logs')
    print('=============')
    if not paths:
        print('No logs given, and none installed on this Mac.')
        return
    screens, fallbacks, fallback_days, scene_paths, days, sessions, versions = parse_logs(paths, known_screens)
    print(f'{len(paths)} log file(s), {sessions} session(s): ' + (', '.join(f'{v} ({n})' for v, n in versions.most_common()) or 'none'))
    print('Days played: ' + (', '.join(sorted(days)) if days else 'none'))
    print()
    ready = sorted(s for s, v in screens.items() if v.verdicts['same'] and not v.verdicts['different'] and not v.verdicts['unreadable'])
    differing = sorted(s for s, v in screens.items() if v.verdicts['different'])
    unreadable = sorted(s for s, v in screens.items() if v.verdicts['unreadable'] and not v.verdicts['different'])
    waiting = sorted(s for s, v in screens.items() if s not in ready + differing + unreadable)
    unseen = sorted(set(known_screens) - set(screens))
    print(f'Ready to switch (compared, never different): {len(ready)}')
    for s in ready:
        print(f'  {s}: {counts(screens[s].verdicts)}')
    print(f'With differences: {len(differing)}')
    for s in differing:
        v = screens[s]
        print(f'  {s}: {counts(v.verdicts)}')
        for kind, (n, example) in list(v.differing.items())[:8]:
            print(f'    {kind}: {n} different; for example: {shorten(example)}')
        if len(v.differing) > 8:
            print(f'    and {len(v.differing) - 8} more kinds of step')
        always = [k for k in v.same_kinds if k not in v.differing]
        if always:
            print(f'    the same every time: {shorten(", ".join(always), 400)}')
    print(f"Data couldn't be read: {len(unreadable)}")
    for s in unreadable:
        print(f'  {s}: {counts(screens[s].verdicts)}')
    print(f'Seen, but nothing to compare yet (no old reading, or no data): {len(waiting)}')
    for s in waiting:
        print(f'  {s}: {counts(screens[s].verdicts)}')
    print(f'Not seen in these logs: {len(unseen)}' + (': ' + ', '.join(unseen) if unseen else ''))
    print()
    if fallbacks:
        print(f'Fallbacks used: {sum(fallbacks.values())}, on ' + ', '.join(sorted(fallback_days)))
        for what, n in fallbacks.most_common():
            print(f'  {what}: {n}')
    else:
        print('Fallbacks used: none' + (f' in {len(days)} day(s) of play' if days else ''))
    if scene_paths:
        print(f'Scene paths used (to replace with typed fields): {len(scene_paths)}')
        for p in scene_paths:
            print(f'  {shorten(p, 200)}')


def counts(c):
    order = ['same', 'different', 'unreadable', 'no old reading', 'no data']
    return ', '.join(f'{c[k]} {k}' for k in order if c[k])


def shorten(text, limit=160):
    return text if len(text) <= limit else text[:limit - 3] + '...'


# ---------- the source ----------

def report_source():
    print('Still tied to build 54 (from the source)')
    print('========================================')
    classic_files = list(cs_files(CLASSIC))
    classic_lines = sum(read(p).count('\n') for p in classic_files)
    print(f'Mod/Classic: {len(classic_files)} files, {classic_lines:,} lines')
    drivers = sorted(os.path.join(MOD, f) for f in os.listdir(MOD) if f.startswith('Classic') and f.endswith('.cs'))
    print(f'Drivers (Mod/Classic*.cs): {len(drivers)} files, {sum(read(p).count(chr(10)) for p in drivers):,} lines: '
          + ', '.join(os.path.basename(p)[:-3] for p in drivers))

    hooks = [l.split('\t') for l in read(os.path.join(MOD, 'hooks.txt')).splitlines() if l and not l.startswith('#')]
    for prefix in ('classic-', 'addon-'):
        ids = [h[0] for h in hooks if h[0].startswith(prefix)]
        print(f'{prefix}* hooks in Mod/hooks.txt: {len(ids)}' + (': ' + ', '.join(ids) if ids else ''))

    classic_types = set()
    for p in classic_files:
        classic_types.update(declared_types(code_only(read(p))))
    others = [p for p in list(cs_files(MOD)) + list(cs_files(os.path.join(ROOT, 'Core')))
              if not p.startswith(CLASSIC + os.sep) and p not in drivers]
    declared_elsewhere = set()
    for p in others:
        declared_elsewhere.update(declared_types(code_only(read(p))))
    names = classic_types - declared_elsewhere
    pattern = re.compile(r'\b(' + '|'.join(sorted(map(re.escape, names), key=len, reverse=True)) + r')\b') if names else None
    users = []
    needed = Counter()
    for p in others:
        used = Counter()
        code = code_only(read(p))
        for m in (pattern.finditer(code) if pattern else []):
            before = code[m.start() - 1] if m.start() > 0 else ' '
            after = code[m.end():m.end() + 40].lstrip()[:1]
            if before == '.' and after == '(':
                continue  # a method of the same name (.Where(...)), not the class
            used[m.group(1)] += 1
        if used:
            users.append((p, used))
            needed.update(used.keys())
    print(f"Build 54's classes the rest of the mod uses (to move out of Mod/Classic or replace before deleting it): {len(needed)}")
    print('  ' + ', '.join(f'{n} ({k} file{"s" if k > 1 else ""})' for n, k in needed.most_common()))
    print(f"Files outside Mod/Classic that use them: {len(users)}")
    for p, used in sorted(users, key=lambda u: -sum(u[1].values())):
        names_used = [n for n, _ in used.most_common()]
        print(f'  {rel(p)}: {len(names_used)} ({", ".join(names_used[:6])}{", ..." if len(names_used) > 6 else ""})')

    beside = defaultdict(list)
    fallbacks = []
    for p in cs_files(MOD):
        text = read(p)
        for i, line in enumerate(text.splitlines(), 1):
            for s in BESIDE_CALL.findall(line):
                beside[s].append(f'{rel(p)}:{i}')
            if 'Beside.Run(dialog.GetType().Name' in line:
                beside['(each dialog by its class)'].append(f'{rel(p)}:{i}')
            for r in FALLBACK_CALL.findall(line):
                fallbacks.append(f'{r} ({rel(p)}:{i})')
    print(f'Comparisons beside build 54, to remove as each screen switches: {sum(map(len, beside.values()))} in {len(beside)} screens')
    for s in sorted(beside):
        print(f'  {s}: {", ".join(beside[s])}')
    print(f'Fallbacks (old readers the rewrite still falls back to): {len(fallbacks)}')
    for f in fallbacks:
        print(f'  {f}')

    measure = os.path.join(ROOT, 'dist', 'measure.json')
    if os.path.exists(measure):
        areas = json.load(open(measure)).get('areas', {})
        print('Screen reads per area, last build (Phase 8 is done when only F5 reads the screen):')
        for name, a in areas.items():
            print(f'  {name}: {a.get("screen", 0)} screen reads, {a.get("lines", 0):,} lines' + (f', roadmap phase {a["phase"]}' if a.get('phase') else ''))


def main():
    known = set()
    for p in cs_files(MOD):
        known.update(BESIDE_CALL.findall(read(p)))
    paths = sys.argv[1:] or [p for p in MAC_LOGS if os.path.exists(p)]
    missing = [p for p in paths if not os.path.exists(p)]
    if missing:
        sys.exit('No such log: ' + ', '.join(missing))
    report_logs(paths, known)
    print()
    report_source()


if __name__ == '__main__':
    main()
