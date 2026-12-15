#!/usr/bin/env python3
# Roadmap Phase 2: how much of the mod still reads the screen, per area, printed by every build. Each phase of the
# windowless conversion moves its area's screen reads to zero.
#   Screen reads: places that read what the game draws (drawn text, text fields found by name, objects found in the
#   scene, scene paths, whether a button is on, pointer and screen positions).
#   Data reads: places that read the game's facts (entities and their tags, the game's managers, data models).
# Counted by matching code, comments and strings left out, so they're estimates: what matters is the change between
# builds. Lines that only log a comparison (Beside.Value and the others, roadmap Phases 3 to 7) aren't counted: they
# go away when their screen switches to data, and nothing players hear depends on them. The last build's counts are kept in dist/measure.json for the "since the last build" line.
# Usage: measure.py [rewrite folder] (prints the table; the build never fails on it)
import json, os, re, sys

ROOT = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
MOD = os.path.join(ROOT, 'Mod')
SAVED = os.path.join(ROOT, 'dist', 'measure.json')

SCREEN = {
    # UberText.Text, TextMeshPro and Unity UI .text: what's drawn on the screen
    # (System.Text and the mod's own Core.Text are names, not reads)
    'drawn text': r'(?<!System)(?<!Core)\.(?:Text|text)\b(?!\s*\.(?:Get|Format)\b)',
    # A private text field read by name (.Field<UberText>("m_...")): the drawn text again, found by its field name
    'text field by name': r'\.Field<(?:UberText|TextMeshPro|TMP_Text|UnityEngine\.UI\.Text)>',
    'scene search': r'\bGetComponents?(?:InChildren|InParent)?\s*<|\bFind(?:Any|First)?Objects?(?:Of|By)Type\b|\bGameObject\.Find\(|\.Find(?:Child)?\("|\.GetChild\(|\bScenePath\(',
    'button state': r'\bactiveInHierarchy\b|\bactiveSelf\b|\.IsEnabled\(\)|\.enabled\b|\.interactable\b',
    'pointer or screen position': r'\bMoveMouseTo\w*\(|\bSetMousePosition\(|\bWorldToScreenPoint\(|\bScreenToWorldPoint\(|\bScreenPointToRay\(',
}
DATA = {
    'tags': r'\b(?:GetTag|HasTag|GetRealTimeTag|GetTagValue)\(',
    'entities': r'\b(?:GetEntity|GetEntityDef|GetEntityByID|GetCardDef)\(|\.GetEntity\(\)',
    'managers': r'\b[A-Z][A-Za-z0-9]*(?:Mgr|Manager|Cache|State|Service|Director|Display|Tray)\.Get\(\)',
    'data models': r'\b[A-Z][A-Za-z0-9]*DataModel\b',
}
BESIDE = r'^.*\bBeside\.(?:Value|Compare|CompareSets|Run)\(.*$'
PRIVATE_FIELD = r'\.Field<'
SCENE_PATH = r'\.Find\(\$?@?"[^"]*/|\bScenePath\([^;]*?,\s*\$?@?"[^"]*/|\bAccessible(?:Widget|Unity)Utils\.\w+\([^;]*?,\s*\$?@?"[^"]*/'
DATA_MODEL_NAME = r'\b([A-Z][A-Za-z0-9]*DataModel)\b'

MAIN_MENUS = ['AccessibleHub.cs', 'AccessibleGameModeScene.cs', 'AccessibleDeckPickerTray.cs', 'AccessibleHeroPickerButton.cs',
              'AccessiblePracticeAIButton.cs', 'AccessibleFormatTypePickerPopup.cs', 'AccessibleLoanerDeck.cs']
GENERAL_READERS = ['Game/PopupContent.cs', 'Game/PopupWords.cs', 'Game/HitTest.cs', 'Screens/ScreenReview.cs', 'Screens/DialogScreen.cs']

# (area, phase, test on the path relative to Mod/), in the roadmap's order; the first match wins
AREAS = [
    ('Popups (Classic/Popups)', '3', lambda p: p.startswith('Classic/Popups/')),
    ('Dialogs (Classic/Dialogs)', '3', lambda p: p.startswith('Classic/Dialogs/')),
    ('General screen readers (PopupContent, F5...)', '3', lambda p: p in GENERAL_READERS),
    ('Main menu and play menus', '4', lambda p: p.startswith('Classic/Menus/') and os.path.basename(p) in MAIN_MENUS),
    ('Shop (Classic/Shop)', '5', lambda p: p.startswith('Classic/Shop/')),
    ('Rest of the menus (Classic/Menus)', '6', lambda p: p.startswith('Classic/Menus/')),
    ('Tavern Brawl', '6', lambda p: p.startswith('Classic/Brawl/')),
    ('Adventure', '6', lambda p: p.startswith('Classic/Adventure/')),
    ('Arena', '6', lambda p: p.startswith('Classic/Arena/')),
    ('End of game screens', '6', lambda p: p.startswith('Classic/EndOfGame/')),
    ('Tutorial', '', lambda p: p.startswith('Classic/Tutorial/')),
    ('Matches (Classic/*.cs)', '7', lambda p: p.startswith('Classic/') and p.count('/') == 1),
    ('Battlegrounds', '7', lambda p: p.startswith('Classic/Battlegrounds/')),
    ('Mercenaries', '7', lambda p: p.startswith('Classic/Mercenaries/')),
    ("The rewrite's own screens and game reading", '', lambda p: p.startswith('Screens/') or p.startswith('Game/')),
    ('The rest (hooks, glue, platform)', '', lambda p: True),
]


def strip(code):
    # Comments and string contents out (a string's text isn't a read); "..." kept as "" so .Find("a/b") still counts
    # a scene path: those are measured on the original text
    out, i, n = [], 0, len(code)
    while i < n:
        c = code[i]
        if code.startswith('//', i):
            j = code.find('\n', i)
            i = n if j < 0 else j
        elif code.startswith('/*', i):
            j = code.find('*/', i + 2)
            i = n if j < 0 else j + 2
        elif c == '"' or code.startswith('@"', i) or code.startswith('$"', i) or code.startswith('$@"', i) or code.startswith('@$"', i):
            verbatim = '@' in code[i:i + 3].split('"')[0]
            j = code.index('"', i) + 1
            while j < n:
                if code[j] == '\\' and not verbatim:
                    j += 2
                    continue
                if code[j] == '"':
                    if verbatim and j + 1 < n and code[j + 1] == '"':
                        j += 2
                        continue
                    break
                j += 1
            out.append('""')
            i = j + 1
        elif c == "'" and i + 2 < n and (code[i + 2] == "'" or code[i + 1] == '\\'):
            j = code.find("'", i + 2 if code[i + 1] == '\\' else i + 1)
            out.append("' '")
            i = (n if j < 0 else j) + 1
        else:
            out.append(c)
            i += 1
    return ''.join(out)


def files():
    for root, dirs, fs in os.walk(MOD):
        dirs[:] = [d for d in dirs if d not in ('bin', 'obj')]
        for f in sorted(fs):
            if f.endswith('.cs'):
                path = os.path.join(root, f)
                yield os.path.relpath(path, MOD).replace(os.sep, '/'), open(path, encoding='utf-8', errors='ignore').read()


def main():
    rows = {name: {'phase': phase, 'lines': 0, 'screen': 0, 'data': 0} for name, phase, _ in AREAS}
    kinds = {k: 0 for k in SCREEN}
    drawn_files, path_files, models = set(), set(), set()
    private_fields = scene_paths = 0
    for rel, code in files():
        area = next(name for name, _, test in AREAS if test(rel))
        bare = re.sub(BESIDE, '', strip(code), flags=re.M)
        row = rows[area]
        row['lines'] += code.count('\n')
        for kind, pattern in SCREEN.items():
            n = len(re.findall(pattern, bare))
            row['screen'] += n
            kinds[kind] += n
            if kind == 'drawn text' and n:
                drawn_files.add(rel)
        for pattern in DATA.values():
            row['data'] += len(re.findall(pattern, bare))
        private_fields += len(re.findall(PRIVATE_FIELD, bare))
        paths = len(re.findall(SCENE_PATH, code))
        scene_paths += paths
        row['screen'] += paths
        if paths:
            path_files.add(rel)
        models.update(re.findall(DATA_MODEL_NAME, bare))

    previous = {}
    try:
        previous = json.load(open(SAVED)).get('areas', {})
    except (OSError, ValueError):
        pass

    print('Screen reads by area (roadmap Phase 2; tools/measure.py says what counts):')
    print(f"  {'Area':46} {'Phase':>5} {'Lines':>7} {'Screen':>7} {'Data':>6}")
    total = {'lines': 0, 'screen': 0, 'data': 0}
    changes = []
    for name, phase, _ in AREAS:
        r = rows[name]
        if r['lines'] == 0:
            continue
        for k in total:
            total[k] += r[k]
        print(f"  {name:46} {phase:>5} {r['lines']:>7,} {r['screen']:>7,} {r['data']:>6,}")
        before = previous.get(name, {}).get('screen')
        if before is not None and before != r['screen']:
            changes.append(f"{name} {r['screen'] - before:+d}")
    print(f"  {'Whole mod':46} {'':>5} {total['lines']:>7,} {total['screen']:>7,} {total['data']:>6,}")
    print('  Screen reads: ' + ', '.join(f'{n:,} {k}' for k, n in kinds.items()) + f', {scene_paths} scene paths')
    print(f'  Whole mod: {kinds["drawn text"]} drawn-text reads in {len(drawn_files)} files; {kinds["text field by name"]} text fields'
          f' found by name; {private_fields} private fields read by name; {scene_paths} hard-coded scene paths in'
          f' {len(path_files)} files; {len(models)} of the game\'s data models read')
    if previous:
        print('  Screen reads since the last build: ' + ('; '.join(changes) if changes else 'no change'))
    try:
        os.makedirs(os.path.dirname(SAVED), exist_ok=True)
        json.dump({'areas': rows}, open(SAVED, 'w'), indent=1)
    except OSError:
        pass


main()
