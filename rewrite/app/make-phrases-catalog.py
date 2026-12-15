#!/usr/bin/env python3
# Builds phrases-catalog.json for the app's "Change what the mod says": every Hearthstone Access message with its
# section, a readable title and plain names for the parts the game fills in. Same order and numbers as the
# message list. With the rewrite's own messages (rewrite-messages.txt, made by make-rewrite-messages.py when the mod
# is built), those come after, marked "r": the editors list them although the installed ACCESSIBILITY.txt doesn't
# have them. mac or windows leaves out the other system's messages.
# Usage: make-phrases-catalog.py ACCESSIBILITY.txt OUT.json [rewrite-messages.txt mac|windows]
import re, json, sys, collections
src, dst = sys.argv[1], sys.argv[2]
rewrite_src = sys.argv[3] if len(sys.argv) > 3 else None
system = sys.argv[4] if len(sys.argv) > 4 else None
rows = []
for line in open(src, encoding='utf-8-sig'):
    line = line.rstrip('\n')
    if not line.strip() or line.startswith('TAG\t'):
        continue
    f = line.split('\t')
    rows.append((f[0], f[1] if len(f) > 1 else '', f[2] if len(f) > 2 else ''))
MANUAL = {
    'ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN': {0: 'minion on the left', 1: 'minion on the right'},
    'ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN_OPPOSING_SIDE': {0: 'minion on the left', 1: 'minion on the right'},
    'ACCESSIBILITY_GAMEPLAY_ASSEMBLE_CONFIRM_HELP': {0: 'key'},
    'ACCESSIBILITY_BATTLEGROUNDS_PARTY_PLAYER_JOINED': {0: 'player name'},
    'ACCESSIBILITY_BATTLEGROUNDS_PARTY_PLAYER_DECLINED_INVITE': {0: 'player name'},
}
SECTIONS = [('GAMEPLAY', 'During a game'), ('BATTLEGROUNDS', 'Battlegrounds'), ('ARENA', 'Arena'), ('DUELS', 'Duels'),
            ('TAVERN', 'Tavern Brawl'), ('GLOBAL', 'Messages used everywhere'), ('READ', 'Reading cards and screens'),
            ('FORMATTING', 'Small joining words and formats'), ('NEW', 'New features and notices'),
            ('ACHIEVEMENT', 'Achievements'), ('JOURNAL', 'Journal'), ('TOAST', 'Pop-up notices'),
            ('MASS', 'Pack opening and mass disenchant'), ('OPTIONS', 'Options menu'), ('MENU', 'Menus'),
            ('UI', 'Menus and screens'), ('SCREEN', 'Menus and screens, continued'), ('TUTORIAL', 'Tutorial')]
order = {s: i for i, (s, _) in enumerate(SECTIONS)}
names = dict(SECTIONS)
sec = lambda k: k[len('ACCESSIBILITY_'):].split('_')[0]

def title(key):
    parts = key[len('ACCESSIBILITY_'):].split('_')
    if parts[0] in names and len(parts) > 1:
        parts = parts[1:]
    t = ' '.join(parts).lower().replace('diff ', '').replace(' big card', ' (big card, includes its text)')
    return t[:1].upper() + t[1:]

def guess(key, text, n):
    m = re.search(r'(.{0,24})\{%d\}(.{0,14})' % n, text)
    before, after = (m.group(1), m.group(2)) if m else ('', '')
    if re.search(r'between $', before): return 'minion on the left'
    if re.search(r'between \{\d+\} and $', before): return 'minion on the right'
    if before.lower().endswith('press ') or 'HELP' in key or after.startswith(' to ') or before.endswith('Use '): return 'key'
    if 'until' in before: return 'date'
    if 'challenge' in before: return "friend's name"
    if 'Speed:' in before: return 'speed'
    if 'Level' in before: return 'level number'
    if key.endswith('CATEGORY_ITEM') and n == 0: return 'category name'
    return 'number'

def clean(desc):
    d = re.sub(r'\s+', ' ', desc.replace('[', '(').replace(']', ')')).strip().rstrip(',;.')
    d = re.sub(r'^(the|a|an) ', '', d, flags=re.I)
    if ' or ' in d:
        d = d.replace(' or ', '/')
    return d or 'value'

def parts_for(key, text, comment):
    used = sorted(set(int(v) for v in re.findall(r'\{(\d+)\}', text)))
    if key in MANUAL:
        found = dict(MANUAL[key])
    else:
        found = {}
        for m in re.finditer(r'=?(\d+)\s*(?:=|is)\s*(.*?)(?=\s+=?\d+\s*(?:=|is)|\s+e\.g\.|$)', comment.split(' e.g.')[0]):
            found[int(m.group(1))] = m.group(2)
        # Comments written as "{0} Tab {1} Shift+Tab" or "{0} is enter, {1} is D key"
        for m in re.finditer(r'\{(\d+)\}\s*(?:=|is)?\s*([^{,]+)', comment.split(' e.g.')[0]):
            found.setdefault(int(m.group(1)), m.group(2))
    out, seen = {}, collections.Counter()
    for n in used:
        d = clean(found.get(n) or guess(key, text, n))
        seen[d] += 1
        out[str(n)] = d if seen[d] == 1 else f'{d} {seen[d]}'
    return out

catalog = []
for i, (key, text, comment) in enumerate(sorted(rows, key=lambda r: order.get(sec(r[0]), len(SECTIONS))), 1):
    catalog.append({'n': i, 'k': key, 's': names.get(sec(key), 'Other'), 't': title(key), 'o': text,
                    'p': parts_for(key, text, comment)})

# The rewrite's own messages: its file says each one's section (the catalog's names where they fit)
rewrite = 0
if rewrite_src:
    known = {e['k'] for e in catalog}
    for line in open(rewrite_src, encoding='utf-8-sig'):
        f = line.rstrip('\n').split('\t')
        if not f[0].startswith('ACCESSIBILITY_') or f[0] in known:
            continue
        key, text, comment, section, only = (f + [''] * 5)[:5]
        if only and system and only != system:
            continue
        words = re.sub(r'^ACCESSIBILITY_(REWRITE_)?', '', key).lower().split('_')
        # The section already says it ("Mercenaries", "Options menu")
        if len(words) > 2 and words[:2] == ['text', 'box']:
            words = words[2:]
        elif len(words) > 1 and words[0] in section.lower():
            words = words[1:]
        t = ' '.join(words)
        catalog.append({'n': len(catalog) + 1, 'k': key, 's': section or 'Other', 't': t[:1].upper() + t[1:], 'o': text,
                        'p': parts_for(key, text, comment), 'r': 1})
        rewrite += 1
json.dump(catalog, open(dst, 'w', encoding='utf-8'), ensure_ascii=False, indent=0)
print(f'{len(catalog)} messages ({rewrite} of them the rewrite\'s own)')
