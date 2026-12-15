#!/usr/bin/env python3
# Lists every game class build 54 changed and whether the rewrite covers it. Prints class names and counts only
# (never game code). Usage: port-inventory.py <clone of private/hsa-decompiled.bundle>
#   The clone needs both branches: git clone -b 37.0.2.256589-HSA <bundle> D && git -C D fetch origin 37.0.2.256589:plain
import os, re, subprocess, sys

clone = sys.argv[1]
mod = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Mod')

def git(*args):
    return subprocess.run(['git', '-C', clone] + list(args), capture_output=True, text=True).stdout

files = [f for f in git('diff', '--name-only', 'plain', 'HEAD', '--', 'Assembly-CSharp').split('\n') if f.endswith('.cs')]
hooked = set()
for line in open(os.path.join(mod, 'hooks.txt')):
    parts = line.rstrip('\n').split('\t')
    if len(parts) >= 4 and not line.startswith('#'):
        hooked.add(parts[2].split('.')[-1])
code, names = '', set()
for root, _, fs in os.walk(mod):
    if '/obj' in root or '/bin' in root:
        continue
    for f in fs:
        if f.endswith('.cs'):
            names.add(f)
            code += open(os.path.join(root, f), errors='ignore').read()

rows = []
for f in files:
    if '/Accessibility/' in f:
        continue
    diff = git('diff', '-w', '--ignore-blank-lines', 'plain', 'HEAD', '--', f)
    changed = [l for l in diff.split('\n') if l[:1] in '+-' and not l.startswith(('+++', '---')) and re.search('[A-Za-z]', l)]
    acc = [l for l in changed if re.search(r'Accessib|AccessibleKey|LocalizationKey|MacAddOn|MacSpeech|MacPhrases', l)]
    cls = os.path.basename(f)[:-3]
    status = 'hooked' if cls in hooked else ('read directly' if re.search(r'\b' + re.escape(cls) + r'\b', code) else 'NOT PORTED')
    rows.append((len(acc), cls, status))
rows.sort(key=lambda r: -r[0])
print(f'{len(rows)} game classes changed, {sum(1 for r in rows if r[0])} with accessibility code')
for status in ('hooked', 'read directly', 'NOT PORTED'):
    print(f'  {status}: {sum(1 for r in rows if r[0] and r[2] == status)}')
print('\nNot ported (accessibility lines, class):')
for n, cls, status in rows:
    if n and status == 'NOT PORTED':
        print(f'  {n}\t{cls}')
mods = [f for f in files if '/Accessibility/' in f]
missing = [f for f in mods if os.path.basename(f) not in names]
print(f'\n{len(mods)} mod files, {len(mods) - len(missing)} in the rewrite. Missing:')
for f in missing:
    print('  ' + f.replace('Assembly-CSharp/Accessibility/', ''))
