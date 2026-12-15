#!/usr/bin/env python3
# Lists the rewrite's own messages for the app's "Change what the mod says": every Text.Get("KEY", "English", ...)
# in the mod's code whose KEY Hearthstone Access's catalog (ACCESSIBILITY.txt) doesn't have, plus the few classic
# messages the catalog lacks (Compat.cs). Each line: KEY, the English wording, plain names for the parts the code
# fills in ("0=card name 1=number", as in the catalog), the editor's section, and "mac" or "windows" for messages
# only one system says. It also checks every message, and stops the build when one can't work: two wordings for
# one message, a {n} part the code doesn't fill in, a tab or line break, or braces String.Format can't read.
# Usage: make-rewrite-messages.py ACCESSIBILITY.txt OUT.txt SOURCE_FOLDER...   (Mod and Core, never the add-ons)
import os, re, sys, collections

catalog_path, out_path, roots = sys.argv[1], sys.argv[2], sys.argv[3:]
official = {}
for line in open(catalog_path, encoding='utf-8-sig'):
    f = line.rstrip('\n').split('\t')
    if f[0].startswith('ACCESSIBILITY_') and len(f) > 1:
        official[f[0]] = f[1]

# ---- a small C# reader: the argument list of a call, as source text

def skip_string(s, i):
    """s[i] starts a string or char literal (with any $ or @ prefix); returns the index after it."""
    verbatim = interp = False
    while s[i] in '$@':
        verbatim |= s[i] == '@'
        interp |= s[i] == '$'
        i += 1
    if s[i] == "'":
        i += 1
        while s[i] != "'":
            i += 2 if s[i] == '\\' else 1
        return i + 1
    i += 1  # opening quote
    while True:
        c = s[i]
        if c == '"':
            if verbatim and s[i + 1:i + 2] == '"':
                i += 2
                continue
            return i + 1
        if c == '\\' and not verbatim:
            i += 2
            continue
        if interp and c == '{':
            if s[i + 1] == '{':
                i += 2
                continue
            i = skip_expression(s, i + 1, '}') + 1
            continue
        i += 1

def skip_expression(s, i, closer):
    """Skips code up to the closer at depth 0 (strings, chars, comments and brackets included); returns its index."""
    depth = 0
    while True:
        c = s[i]
        if c in '"\'' or (c in '$@' and s[i + 1:i + 2] in ('"', '$', '@')):
            i = skip_string(s, i)
            continue
        if s.startswith('//', i):
            i = s.index('\n', i)
            continue
        if s.startswith('/*', i):
            i = s.index('*/', i) + 2
            continue
        if c in '([{':
            depth += 1
        elif c in ')]}':
            if depth == 0 and c == closer:
                return i
            depth -= 1
        i += 1

def arguments(s, i):
    """s[i] is just after a call's "("; returns the arguments' source text and the index of the ")"."""
    args, start, depth = [], i, 0
    while True:
        c = s[i]
        if c in '"\'' or (c in '$@' and s[i + 1:i + 2] in ('"', '$', '@')):
            i = skip_string(s, i)
            continue
        if s.startswith('//', i):
            i = s.index('\n', i)
            continue
        if s.startswith('/*', i):
            i = s.index('*/', i) + 2
            continue
        if c in '([{':
            depth += 1
        elif c in ')]}':
            if depth == 0:
                if s[start:i].strip():
                    args.append(s[start:i].strip())
                return args, i
            depth -= 1
        elif c == ',' and depth == 0:
            args.append(s[start:i].strip())
            start = i + 1
        i += 1

ESCAPES = {'n': '\n', 't': '\t', 'r': '\r', '0': '\0', '"': '"', "'": "'", '\\': '\\'}

def literal(text):
    """The value of a plain C# string literal, or None when the text is anything else."""
    m = re.fullmatch(r'"((?:[^"\\\n]|\\.)*)"', text.strip())
    if not m:
        return None
    return re.sub(r'\\u([0-9a-fA-F]{4})|\\(.)', lambda e: chr(int(e.group(1), 16)) if e.group(1) else ESCAPES.get(e.group(2), e.group(2)), m.group(1))

# ---- plain names for the parts the code fills in

NUMBER_WORDS = {'count', 'quantity', 'amount', 'length', 'n', 'i', 'num', 'number', 'total', 'remaining', 'invalid',
                'removed', 'unusable', 'ran', 'next', 'value', 'current', 'max', 'min', 'index', 'failed', 'ready', 'packs'}
KEEP_WORDS = {'price', 'cost', 'gold', 'level', 'tier', 'cooldown', 'percent', 'minutes', 'seconds', 'hours', 'days',
              'rank', 'wins', 'losses', 'coins', 'renown', 'experience', 'speed', 'progress', 'slot', 'turn', 'turns',
              'balance', 'version', 'action', 'rewards', 'attack', 'health', 'description'}
NOT_NAMES = {'Get', 'Format', 'ToString', 'Text', 'GameStrings', 'LocalizationUtils', 'string', 'ToArray', 'ToList'}
LIST_CALL = re.compile(r'^(?:[\w.]*\.)?(?:HumanizeList|JoinAnd|Join|And)\(')

def words(identifier):
    identifier = re.sub(r'^(m_|s_|k_)', '', identifier)
    identifier = re.sub(r'^Get(?=[A-Z])', '', identifier)
    w = re.sub(r'(?<=[a-z0-9])(?=[A-Z])|_', ' ', identifier).lower().split()
    return ['mercenary' if x == 'merc' else x for x in w]

def part_name(expr):
    e = expr.strip()
    # A list joined into words: named after what's in it
    m = LIST_CALL.match(e)
    if m:
        inner, _ = arguments(e + ' ', m.end())
        if inner:
            return part_name(re.sub(r'\.(ToArray|ToList)\(\)$', '', inner[-1]))
    e = e.split('??')[0].strip()
    low = e.lower()
    if 'accessiblekey.' in low or re.fullmatch(r'\w*key(name)?', low):
        return 'key'
    while re.search(r'\([^()]*\)', e):
        e = re.sub(r'\([^()]*\)', '', e)
    arithmetic = re.search(r'[-+*/]\s*\d', e) is not None
    e = re.sub(r'^\s*-', '', e)
    idents = [x for x in re.findall(r'[A-Za-z_][A-Za-z0-9_]*', e) if x not in NOT_NAMES]
    if not idents:
        return 'number'
    last = words(idents[-1] if '.' in e or len(idents) == 1 else idents[0])
    if not last or (len(last) == 1 and len(last[0]) == 1):
        return 'number'
    name = ' '.join(last)
    if 'name' in last:
        if any(x in low for x in ('player', 'friend', 'bestname', 'opponent', 'teammate')):
            return 'player name'
        if 'merc' in low:
            return 'mercenary name'
        if 'card' in low:
            return 'card name'
        return name
    if 'level' in last:
        return 'level'
    if last[-1] in KEEP_WORDS:
        return last[-1]
    if last[-1] in NUMBER_WORDS or arithmetic:
        return 'number'
    return name

# Where the code's names don't say enough (message key, without ACCESSIBILITY_REWRITE_ -> {part: name})
MANUAL = {
    'GAMEPLAY_MULLIGAN_OPPONENT_KEPT_ONE': {0: 'card position'},
    'GAMEPLAY_MULLIGAN_OPPONENT_KEPT_SOME': {0: 'card positions'},
    'HISTORY_SAVE_FAILED': {0: 'error details', 1: 'error message'},
    'MATCH_UNAVAILABLE': {0: 'missing parts'},
    'BATTLEGROUNDS_FILTER_AMALGAMS': {0: 'checked or not'},
    'BATTLEGROUNDS_FILTER_NEUTRAL': {0: 'checked or not'},
    'BATTLEGROUNDS_FILTER_SPELLS': {0: 'checked or not'},
    'BATTLEGROUNDS_FILTER_ON': {0: 'hidden minion types'},
    'BATTLEGROUNDS_FILTER_PART_ON': {1: 'hidden minion types'},
    'BATTLEGROUNDS_POOL_BANNED': {0: 'minion name'},
    'BATTLEGROUNDS_TEAMMATE_BOUGHT': {0: 'card names'},
    'BATTLEGROUNDS_TEAMMATE_GOT': {0: 'card names'},
    'BATTLEGROUNDS_TEAMMATE_PLAYED': {0: 'card names'},
    'BATTLEGROUNDS_TEAMMATE_SOLD': {0: 'card names'},
    'BATTLEGROUNDS_TEAMMATE_GOLD_OF': {0: 'gold', 1: 'most gold'},
    'BATTLEGROUNDS_TEAMMATE_REFRESHED': {0: 'what the tavern shows'},
    'ARENA_UNDERGROUND_LOCKED': {0: 'mode name', 2: 'wins needed'},
    'OPTIONS_APP_WINDOWS_ERROR': {0: 'error number'},
    'SPEECH_FASTEST': {0: 'words per minute'},
    'SPEECH_SLOWEST': {0: 'words per minute'},
    'SPEECH_SPEED': {0: 'words per minute'},
    'SPEECH_VOICEOVER_SPEED': {0: 'words per minute'},
    'SPEECH_WAIT': {0: 'VoiceOver speed'},
    'SPEECH_WAIT_MINUS': {0: 'percent', 1: 'VoiceOver speed'},
    'SPEECH_WAIT_PLUS': {0: 'percent', 1: 'VoiceOver speed'},
    'MERCENARIES_ABILITY_CANT_USE_NOW': {0: 'ability'},
    'MERCENARIES_ABILITY_CHOSEN': {0: 'ability'},
    'MERCENARIES_ABILITY_COOLDOWN': {0: 'turns'},
    'MERCENARIES_ABILITY_ON_COOLDOWN': {0: 'ability', 1: 'turns'},
    'MERCENARIES_ABILITY_SPEED': {0: 'speed'},
    'MERCENARIES_ABILITY_TIER': {0: 'tier', 1: 'highest tier'},
    'MERCENARIES_CHOOSE_ABILITY': {0: 'mercenary name'},
    'MERCENARIES_CHOOSE_ABILITY_WITH_KEY': {0: 'mercenary name', 1: 'key'},
    'MERCENARIES_CHOOSE_FROM_BENCH': {0: 'number of mercenaries', 1: 'key'},
    'MERCENARIES_COINS_OF': {0: 'coins', 1: 'coins needed'},
    'MERCENARIES_COOLDOWN': {0: 'turns'},
    'MERCENARIES_CURRENT_TREASURE': {0: 'treasure'},
    'MERCENARIES_EDITING_TEAM': {0: 'team name', 1: 'number', 2: 'team size'},
    'MERCENARIES_ENEMIES': {0: 'enemy names'},
    'MERCENARIES_EQUIPMENT': {0: 'equipment name'},
    'MERCENARIES_LEVEL_CURRENT': {0: 'level'},
    'MERCENARIES_LEVEL_NUMBER': {0: 'level'},
    'MERCENARIES_LOCKED_REASON': {0: 'reason'},
    'MERCENARIES_MAP_STEP': {0: 'step number', 1: 'places'},
    'MERCENARIES_NEEDS_COINS': {0: 'coins needed', 1: 'coins'},
    'MERCENARIES_NEXT_IN_TUTORIAL': {0: 'name'},
    'MERCENARIES_NEXT_TASK': {0: 'task number', 1: 'tasks in the chain'},
    'MERCENARIES_OPPONENT_BENCH': {0: 'number of mercenaries'},
    'MERCENARIES_PREVIOUS_TASK': {0: 'task number', 1: 'tasks in the chain'},
    'MERCENARIES_PLUS_EXPERIENCE': {0: 'mercenary name', 1: 'experience'},
    'MERCENARIES_PLUS_EXPERIENCE_LEVEL_UP': {0: 'mercenary name', 1: 'experience'},
    'MERCENARIES_PVP_RATING': {0: 'rating', 1: 'best rating'},
    'MERCENARIES_PVP_REWARD_EARNED': {0: 'rating'},
    'MERCENARIES_PVP_REWARD_NOT_YET': {0: 'rating'},
    'MERCENARIES_REMOVE_FROM_TEAM': {0: 'mercenary'},
    'MERCENARIES_RENOWN_BALANCE': {0: 'renown'},
    'MERCENARIES_SLOT': {0: 'slot number'},
    'MERCENARIES_SLOT_EMPTY': {0: 'slot name'},
    'MERCENARIES_SLOT_LOCKED': {0: 'slot name'},
    'MERCENARIES_SLOT_EXPERIENCE': {0: 'experience', 1: 'most experience'},
    'MERCENARIES_SLOT_EXPERIENCE_FULL': {0: 'experience'},
    'MERCENARIES_SLOT_PREPARING': {0: 'time left'},
    'MERCENARIES_SLOT_TRAINING': {0: 'slot name'},
    'MERCENARIES_SPEED': {0: 'speed'},
    'MERCENARIES_TEAM': {0: 'team name', 1: 'mercenary names'},
    'MERCENARIES_TEAM_EMPTY': {0: 'team name'},
    'MERCENARIES_TEAM_SELECTED': {0: 'team'},
    'MERCENARIES_TRAIN_IN_SLOT': {0: 'slot number'},
    'MERCENARIES_TUTORIAL_GO_TO': {0: 'building'},
    'MERCENARIES_VISITOR_TASK': {0: 'task name'},
    'MERCENARIES_WILL_USE': {0: 'ability', 1: 'speed'},
    'MERCENARIES_WILL_USE_ON': {0: 'ability', 1: 'target'},
    'REWARD_MERCENARY': {0: 'mercenary name'},
    'REWARD_MERCENARY_COINS': {1: 'mercenary name'},
    'REWARD_MERCENARY_EQUIPMENT_NAMED': {1: 'equipment name'},
    'REWARD_MERCENARY_NEW_ABILITY_NAMED': {1: 'ability name'},
    'BLACKMARKET_BOUGHT': {0: 'item'},
    'BLACKMARKET_CONFIRM_BUY': {0: 'item'},
    'BLACKMARKET_COSTS': {0: 'price'},
    'BRAWL_ENTER_WITH_RUNESTONES': {0: 'price'},
    'BRAWL_NOT_ENOUGH_RUNESTONES': {0: 'price'},
    'BRAWL_CONFIRM_RUNESTONES': {0: 'price'},
    'SHOP_CONFIRM_PURCHASE': {0: 'purchase'},
    'DARKMOON_CHANCE': {0: 'percent'},
    'DARKMOON_ENDED': {0: 'treasure'},
    'DARKMOON_LOADING_TREASURE': {0: 'treasure'},
    'DARKMOON_PRIZES_OWNED': {0: 'prizes owned', 1: 'prizes'},
    'DARKMOON_TREASURE_OWNED': {0: 'treasure', 1: 'prizes owned', 2: 'prizes'},
    'DARKMOON_TREASURE_SHOWING': {0: 'treasure'},
    'COLLECTION_RUNES': {0: 'runes'},
    'COLLECTION_RUNE_SLOT': {0: 'slot number'},
    'ADVENTURE_LOCKED_BECAUSE': {0: 'reason'},
    'TEXT_BOX_CAPITAL': {0: 'letter'},
    'POPUP_PRESS_ENTER_TO_CLICK_AWAY': {0: 'message'},
    'POPUP_UNREADABLE_NAMED': {0: 'popup name'},
    'SELFTEST_FAILED': {0: 'number missing', 2: 'features'},
    'SELFTEST_HOOKS_COULDNT_CONNECT': {0: 'error message'},
    'SELFTEST_HOOKS_UNAVAILABLE': {0: 'reason'},
    'REVIEW_BUTTON': {0: 'button name'},
    'DECK': {0: 'deck name', 1: 'class', 2: 'format'},
    'DECK_INCOMPLETE': {0: 'number'},
    'FIND_REQUESTED': {0: 'deck name'},
}

# ---- sections, as the editor shows them (the catalog's own names where they fit)

SECTION = collections.OrderedDict([
    ('GAMEPLAY', 'During a game'), ('MATCH', 'During a game'), ('HISTORY', 'During a game'), ('GAME', 'During a game'),
    ('BATTLEGROUNDS', 'Battlegrounds'), ('ARENA', 'Arena'), ('BRAWL', 'Tavern Brawl'), ('TAVERN', 'Tavern Brawl'),
    ('GLOBAL', 'Messages used everywhere'), ('LIST', 'Small joining words and formats'),
    ('ACHIEVEMENT', 'Achievements'), ('JOURNAL', 'Journal'), ('QUESTS', 'Journal'),
    ('PACKS', 'Pack opening and mass disenchant'), ('OPTIONS', 'Options menu'), ('SPEECH', 'Options menu'),
    ('SCREEN', 'Menus and screens, continued'), ('MODES', 'Menus and screens, continued'),
    ('MERCENARIES', 'Mercenaries'), ('REWARD', 'Rewards'), ('SHOP', 'Shop'), ('BLACKMARKET', 'Shop'),
    ('DARKMOON', 'Darkmoon Faire Treasures'), ('COLLECTION', 'Collection and decks'), ('DECK', 'Collection and decks'),
    ('FRIENDS', 'Friends and the social menu'), ('ADVENTURE', 'Adventures and solo modes'),
    ('PLAY', 'Finding a game'), ('FIND', 'Finding a game'), ('SEARCH', 'Finding a game'), ('SEARCHING', 'Finding a game'),
    ('MODE', 'Finding a game'), ('STANDARD', 'Finding a game'), ('WILD', 'Finding a game'),
    ('TEXT', 'Typing in text boxes'), ('POPUP', 'Popups'), ('DIALOG', 'Popups'), ('SILENT', 'Popups'),
    ('REVIEW', 'Reading the screen (F5)'), ('SELFTEST', 'Self-test and problems'), ('LOADED', 'Self-test and problems'),
    ('UNSUPPORTED', 'Self-test and problems'), ('STATUS', 'Self-test and problems'),
])
BACKUP = 'Backup readers (only when the main reader can\'t start)'
# The rewrite's backup game and Play readers (used when the self-test finds build 54's code can't work)
BACKUP_FILES = {'Screens/MatchScreen.cs', 'Screens/PlayScreen.cs', 'Game/Describe.cs', 'Game/Narrator.cs'}
OTHER = 'Other rewrite messages'
# Messages whose first word doesn't say where they belong (key without ACCESSIBILITY_REWRITE_)
SECTION_BY_KEY = {'NO_BUYING': 'Shop', 'GAME_MISMATCH': 'Self-test and problems', 'MATCH_UNAVAILABLE': 'Self-test and problems'}
# Messages only one system says, outside the speech files (the mod options' app launching)
MAC_ONLY = {'OPTIONS_APP_MISSING_CHECK', 'OPTIONS_APP_MISSING_EDITOR', 'OPTIONS_CHECKING', 'OPTIONS_OPENING_EDITOR',
            'OPTIONS_SEND_LOG_ABOUT'}
WINDOWS_ONLY = {'OPTIONS_APP_NO_ADMIN', 'OPTIONS_APP_WINDOWS_ERROR', 'OPTIONS_APP_MISSING_CHECK_WINDOWS',
                'OPTIONS_APP_MISSING_EDITOR_WINDOWS', 'OPTIONS_CHECKING_WINDOWS', 'OPTIONS_OPENING_EDITOR_WINDOWS',
                'OPTIONS_SEND_LOG_ABOUT_WINDOWS'}

def short(key):
    return re.sub(r'^ACCESSIBILITY_(REWRITE_)?', '', key)

def section(key, files):
    if short(key) in SECTION_BY_KEY:
        return SECTION_BY_KEY[short(key)]
    if all(f in BACKUP_FILES for f in files):
        return BACKUP
    return SECTION.get(short(key).split('_')[0], OTHER)

def platform(key, files):
    if short(key) in MAC_ONLY or all(f == 'Platform/MacSpeech.cs' for f in files):
        return 'mac'
    if short(key) in WINDOWS_ONLY or all(f == 'Platform/WindowsSpeech.cs' for f in files):
        return 'windows'
    return ''

# ---- reading the code

CALL = re.compile(r'(?<![\w.])(?:HearthstoneAccess\.Core\.|Core\.)?Text\.Get\(|(?<![\w.])Get\((?=\s*"ACCESSIBILITY_)')
problems, warnings = [], []
found = collections.OrderedDict()   # key -> {'text', 'where', 'files', 'args'}

def add(key, text, where, rel, args):
    entry = found.get(key)
    if entry is None:
        found[key] = {'text': text, 'where': where, 'files': [rel], 'args': args}
        return
    if entry['text'] != text:
        problems.append(f'{key} has two wordings: "{entry["text"]}" ({entry["where"]}) and "{text}" ({where})')
    if rel not in entry['files']:
        entry['files'].append(rel)
    if args and not entry['args']:
        entry['args'] = args

def check(key, text, where, nargs):
    if '\t' in text or '\n' in text or '\r' in text:
        problems.append(f'{key} ({where}): a tab or line break (the message files are one line each)')
    stripped = text.replace('{{', '').replace('}}', '')
    used = [int(n) for n in re.findall(r'\{(\d+)(?:,[^}]*)?(?::[^}]*)?\}', stripped)]
    if re.sub(r'\{\d+(?:,[^}]*)?(?::[^}]*)?\}', '', stripped).count('{') or re.sub(r'\{\d+(?:,[^}]*)?(?::[^}]*)?\}', '', stripped).count('}'):
        problems.append(f'{key} ({where}): a brace that isn\'t a {{n}} part')
    if nargs is not None and used and max(used) >= nargs:
        problems.append(f'{key} ({where}): uses {{{max(used)}}} but the code fills in {nargs} part(s)')
    for rule in re.findall(r'\|4\(([^)]*)\)', text):
        if ',' not in rule:
            problems.append(f'{key} ({where}): |4({rule}) needs the one and the more-than-one words, with a comma')

for root in roots:
    for folder, dirs, files in os.walk(root):
        dirs[:] = sorted(d for d in dirs if d not in ('bin', 'obj'))
        for name in sorted(files):
            if not name.endswith('.cs'):
                continue
            path = os.path.join(folder, name)
            rel = os.path.relpath(path, root)
            src = open(path, encoding='utf-8-sig').read()
            for m in CALL.finditer(src):
                line = src.count('\n', 0, m.start()) + 1
                # Not inside a comment
                start = src.rfind('\n', 0, m.start()) + 1
                if src[start:m.start()].lstrip().startswith(('//', '*', '/*')):
                    continue
                if m.group(0).startswith('Get(') and not path.endswith(os.path.join('Core', 'Text.cs')):
                    continue
                args, _ = arguments(src, m.end())
                where = f'{os.path.basename(root)}/{rel}:{line}'
                if len(args) < 2:
                    problems.append(f'{where}: Text.Get without a key and an English wording')
                    continue
                key, text = literal(args[0]), literal(args[1])
                if key is None or text is None:
                    problems.append(f'{where}: Text.Get\'s key and English wording must be plain "text" (the editor lists them)')
                    continue
                extra = args[2:]
                # One argument that's already an array: its length isn't known here
                nargs = None if len(extra) == 1 and re.search(r'(?i)args$|ToArray\(\)$|new object\[\]', extra[0]) else len(extra)
                check(key, text, where, nargs)
                if key in official:
                    if official[key] != text:
                        warnings.append(f'{key} ({where}): the English differs from the catalog\'s ("{official[key]}")')
                    continue
                add(key, text, where, rel, extra)
            # The classic messages Hearthstone Access's catalog lacks (Compat.cs's s_missingFromCatalog)
            table = re.search(r's_missingFromCatalog\s*=\s*new[^{]*\{(.*?)\};', src, re.S)
            if table:
                for e in re.finditer(r'\{\s*"(ACCESSIBILITY_[A-Z0-9_]+)"\s*,\s*("(?:[^"\\]|\\.)*")\s*\}', table.group(1)):
                    if e.group(1) not in official:
                        add(e.group(1), literal(e.group(2)), f'{os.path.basename(root)}/{rel}', rel, [])

for p in warnings:
    print('note: ' + p, file=sys.stderr)
if problems:
    for p in problems:
        print('PROBLEM: ' + p, file=sys.stderr)
    sys.exit(f'{len(problems)} message problem(s): fix them before building')

order = {name: i for i, name in enumerate(dict.fromkeys(list(SECTION.values()) + [OTHER, BACKUP]))}
rows = []
for key, e in found.items():
    sec = section(key, e['files'])
    used = sorted(set(int(n) for n in re.findall(r'\{(\d+)', e['text'].replace('{{', ''))))
    names = {}
    manual = MANUAL.get(short(key), {})
    for n in used:
        names[n] = manual.get(n) or (part_name(e['args'][n]) if n < len(e['args']) else 'value')
    comment = ' '.join(f'{n}={names[n]}' for n in used)
    rows.append((order[sec], key, e['text'], comment, sec, platform(key, e['files'])))
rows.sort()
with open(out_path, 'w', encoding='utf-8') as out:
    out.write('TAG\tTEXT\tCOMMENT\tSECTION\tPLATFORM\n')
    for _, key, text, comment, sec, plat in rows:
        out.write(f'{key}\t{text}\t{comment}\t{sec}\t{plat}\n')
print(f'{len(rows)} rewrite messages ({len(warnings)} note(s))')
