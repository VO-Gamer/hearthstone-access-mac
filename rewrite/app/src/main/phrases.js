// "Change what the mod says": lets players reword any Hearthstone Access message, using standard dialogs that
// VoiceOver reads and edits normally. Run by launch.sh:
//   osascript -l JavaScript phrases.js HEARTHSTONE_FOLDER TITLE CATALOG_JSON
// Changed messages go in <Hearthstone>/Accessibility/macos-phrases.txt ("KEY<tab>TEXT" in the mod's own format),
// which the mod re-reads within a second, even while the game is running, and which updates never touch.
// In the dialogs, the parts the game fills in are shown as [minion name] and so on, and words that change between
// one and more than one as [card or cards].
// The file can also hold word swaps ("SWAP<tab>FROM<tab>TO"), and starts with "# Set: NAME" when it came from a
// phrase set. Phrase sets are saved in <Hearthstone>/Accessibility/phrase-sets; "Original wording" and "Short" are
// built in (Short comes with the app as short-phrases.txt). Sets can be exported to and imported from text files.

ObjC.import('Foundation');

var app = Application.currentApplication();
app.includeStandardAdditions = true;

var HS, TITLE, STRINGS, PHRASES, SETS_DIR, RES;
var catalog = [];      // every message: {n, k, s, t, o, p}
var byKey = {};
var custom = {};       // key -> changed text (mod format)
var swaps = [];        // [from, to] word swaps
var setName = null;    // the phrase set the current wording came from, if any
var ORIGINAL = 'Original wording';

function readFile(path) {
    var s = $.NSString.stringWithContentsOfFileEncodingError(path, $.NSUTF8StringEncoding, null);
    if (s.isNil()) return null;
    return ObjC.unwrap(s).replace(/^﻿/, '');
}

function writeFile(path, text) {
    return $(text).writeToFileAtomicallyEncodingError(path, true, $.NSUTF8StringEncoding, null);
}

function fileExists(path) {
    return $.NSFileManager.defaultManager.fileExistsAtPath(path);
}

// ---- loading

function load(catalogPath) {
    var json = readFile(catalogPath);
    catalog = json ? JSON.parse(json) : [];
    catalog.forEach(function (e) { byKey[e.k] = e; });

    // The installed wording is the original: it can be newer than the catalog after a Hearthstone Access update
    var strings = readFile(STRINGS);
    if (strings) {
        var next = catalog.length;
        strings.split('\n').forEach(function (line) {
            line = line.replace(/\r$/, '');
            if (!line || line.indexOf('TAG\t') === 0) return;
            var f = line.split('\t');
            if (f.length < 2) return;
            var e = byKey[f[0]];
            if (e) {
                e.o = f[1];
                e.installed = true;
            } else {
                e = { n: ++next, k: f[0], s: 'Other', t: f[0].replace(/^ACCESSIBILITY_/, '').replace(/_/g, ' ').toLowerCase(), o: f[1], p: {}, installed: true };
                catalog.push(e);
                byKey[e.k] = e;
            }
        });
        // The rewrite's own messages ("r") aren't in that file: their wording is in the mod itself
        catalog = catalog.filter(function (e) { return e.installed || e.r; });
    }
    // Parts the catalog doesn't name get plain numbers
    catalog.forEach(function (e) {
        var m, re = /\{(\d+)\}/g;
        while ((m = re.exec(e.o)) !== null) {
            if (!e.p[m[1]]) e.p[m[1]] = 'part ' + (Number(m[1]) + 1);
        }
    });

}

// Phrase set text <-> {name, custom, swaps}
function parseSet(text) {
    var result = { name: null, custom: {}, swaps: [] };
    (text || '').split('\n').forEach(function (line) {
        line = line.replace(/\r$/, '');
        var m = /^#\s*Set:\s*(.+)$/.exec(line);
        if (m) { result.name = m[1].trim(); return; }
        if (!line || line[0] === '#') return;
        var f = line.split('\t');
        if (f[0] === 'SWAP') {
            if (f.length >= 2 && f[1].trim()) result.swaps.push([f[1].trim(), (f[2] || '').trim()]);
        } else if (f.length >= 2 && f[0].trim()) {
            result.custom[f[0].trim()] = f.slice(1).join(' ');
        }
    });
    return result;
}

function serialize(name, c, w) {
    var keys = Object.keys(c).sort(function (a, b) {
        return ((byKey[a] || {}).n || 1e9) - ((byKey[b] || {}).n || 1e9);
    });
    var lines = [];
    if (name) lines.push('# Set: ' + name);
    lines.push('# Wording for Hearthstone Access messages, made with the Hearthstone Access app ("Change what the mod says").',
               '# Each line: a message name, a tab, then the wording. SWAP lines replace words in everything the mod says.');
    keys.forEach(function (k) { lines.push(k + '\t' + c[k]); });
    w.forEach(function (s) { lines.push('SWAP\t' + s[0] + '\t' + s[1]); });
    return lines.join('\n') + '\n';
}

// The same wording, whatever the name or order
function fingerprint(c, w) {
    return JSON.stringify([Object.keys(c).sort().map(function (k) { return [k, c[k]]; }), w.slice().sort()]);
}

function isEmpty() {
    return Object.keys(custom).length === 0 && swaps.length === 0;
}

function save() {
    if (isEmpty() && (!setName || setName === ORIGINAL)) {
        if (fileExists(PHRASES)) $.NSFileManager.defaultManager.removeItemAtPathError(PHRASES, null);
        return true;
    }
    return writeFile(PHRASES, serialize(setName, custom, swaps));
}

// ---- phrase sets

function builtInSets() {
    return [
        { name: ORIGINAL, builtIn: true, text: '' },
        { name: 'Short', builtIn: true, text: readFile(RES + '/short-phrases.txt') || '' }
    ];
}

function safeName(name) {
    return name.replace(/[\/:]/g, '-').replace(/^\.+/, '').trim().substring(0, 80);
}

function savedSets() {
    var list = [];
    var files = $.NSFileManager.defaultManager.contentsOfDirectoryAtPathError(SETS_DIR, null);
    if (files.isNil()) return list;
    ObjC.deepUnwrap(files).sort().forEach(function (f) {
        if (!/\.txt$/i.test(f)) return;
        list.push({ name: f.replace(/\.txt$/i, ''), builtIn: false, path: SETS_DIR + '/' + f, text: readFile(SETS_DIR + '/' + f) || '' });
    });
    return list;
}

function allSets() {
    var builtIn = builtInSets();
    var names = builtIn.map(function (s) { return s.name.toLowerCase(); });
    return builtIn.concat(savedSets().filter(function (s) { return names.indexOf(s.name.toLowerCase()) < 0; }));
}

function matchingSet() {
    var mine = fingerprint(custom, swaps);
    return allSets().filter(function (s) { var p = parseSet(s.text); return fingerprint(p.custom, p.swaps) === mine; })[0] || null;
}

// What the current wording is called, for the menus
function currentSetLabel() {
    var match = matchingSet();
    if (match) {
        // Prefer the set it came from when several match (Original and an empty saved set, say)
        if (setName && allSets().some(function (s) {
            var p = parseSet(s.text);
            return s.name === setName && fingerprint(p.custom, p.swaps) === fingerprint(custom, swaps);
        })) return setName;
        return match.name;
    }
    if (setName) return setName + ', with your changes';
    return isEmpty() ? ORIGINAL : 'your own wording';
}

function useSet(set) {
    if (!matchingSet()) {
        var answer = tell('Your current wording (' + currentSetLabel() + ') isn\'t saved as a phrase set. Save it before switching to ' + set.name + '?',
            ['Cancel', 'Don\'t Save', 'Save First']);
        if (answer === null || answer === 'Cancel') return '';
        if (answer === 'Save First' && !saveAsSet()) return '';
    }
    var p = parseSet(set.text);
    custom = p.custom;
    swaps = p.swaps;
    setName = set.name;
    return save() ? 'Now using ' + set.name + '.' : 'Couldn\'t switch.';
}

// Asks for a name and saves the current wording as a phrase set. Returns the name, or null.
function saveAsSet(suggested) {
    var defaultName = suggested || (setName && setName !== ORIGINAL && setName !== 'Short' ? setName : 'My wording');
    while (true) {
        var result = ask('Name for this phrase set:', defaultName, ['Cancel', 'Save']);
        if (!result) return null;
        var name = safeName(result.textReturned);
        if (!name) continue;
        defaultName = name;
        if (name.toLowerCase() === ORIGINAL.toLowerCase() || name.toLowerCase() === 'short') {
            tell('"' + name + '" is the name of a built-in set. Choose another name.');
            continue;
        }
        var path = SETS_DIR + '/' + name + '.txt';
        if (fileExists(path) && tell('There\'s already a phrase set called ' + name + '. Replace it?', ['Cancel', 'Replace']) !== 'Replace') {
            continue;
        }
        $.NSFileManager.defaultManager.createDirectoryAtPathWithIntermediateDirectoriesAttributesError(SETS_DIR, true, $(), null);
        setName = name;
        if (!writeFile(path, serialize(name, custom, swaps)) || !save()) {
            tell('The phrase set couldn\'t be saved.');
            return null;
        }
        return name;
    }
}

function exportSet() {
    var name = currentSetLabel();
    try {
        app.activate();
        var file = app.chooseFileName({ withPrompt: 'Export the current wording (' + name + ') to a file:',
            defaultName: safeName(name) + '.txt', defaultLocation: app.pathTo('desktop') });
        var path = file.toString();
        if (!/\.txt$/i.test(path)) path += '.txt';
        return writeFile(path, serialize(setName || safeName(name), custom, swaps)) ? 'Exported to ' + path + '.' : 'Couldn\'t export.';
    } catch (err) {
        return '';
    }
}

function importSet() {
    var path;
    try {
        app.activate();
        path = app.chooseFile({ withPrompt: 'Choose a phrase set file to import:', ofType: ['public.plain-text'] }).toString();
    } catch (err) {
        return '';
    }
    var text = readFile(path);
    var p = parseSet(text);
    var count = Object.keys(p.custom).length;
    if (!text || (count === 0 && p.swaps.length === 0)) {
        tell('That file doesn\'t contain any phrase set wording.');
        return '';
    }
    var unknown = Object.keys(p.custom).filter(function (k) { return !byKey[k]; }).length;
    var suggested = p.name || path.replace(/^.*\//, '').replace(/\.txt$/i, '');
    var oldCustom = custom, oldSwaps = swaps, oldName = setName;
    custom = p.custom; swaps = p.swaps; setName = null;
    var name = saveAsSet(safeName(suggested));
    if (!name) {
        custom = oldCustom; swaps = oldSwaps; setName = oldName;
        save();
        return '';
    }
    var note = unknown > 0 ? ' ' + unknown + ' of its messages don\'t exist in this version of Hearthstone Access and are ignored.' : '';
    return 'Imported ' + name + ' and switched to it.' + note;
}

function deleteSet() {
    var sets = savedSets();
    if (sets.length === 0) return 'There are no saved phrase sets to delete.';
    var picked = choose(sets.map(function (s) { return s.name; }), 'Delete which phrase set? Built-in sets can\'t be deleted.', 'Delete', 'Back');
    if (picked === null) return '';
    if (tell('Delete the phrase set ' + picked + '? Your current wording stays as it is.', ['Cancel', 'Delete']) !== 'Delete') return '';
    var set = sets.filter(function (s) { return s.name === picked; })[0];
    $.NSFileManager.defaultManager.removeItemAtPathError(set.path, null);
    return 'Deleted ' + picked + '.';
}

function setsMenu() {
    var status = '';
    while (true) {
        var sets = allSets();
        var items = sets.map(function (s) { return 'Use ' + s.name + (s.builtIn ? ' (built in)' : ''); });
        items.push('Save the current wording as a phrase set', 'Export the current wording to a file', 'Import a phrase set from a file');
        if (savedSets().length > 0) items.push('Delete a saved phrase set');
        var picked = choose(items, (status ? status + ' ' : '') + 'Phrase sets. Now using: ' + currentSetLabel() + '.', 'Choose', 'Back');
        status = '';
        if (picked === null) return '';
        var index = items.indexOf(picked);
        if (index < sets.length) {
            return useSet(sets[index]);
        } else if (picked.indexOf('Save the current') === 0) {
            var name = saveAsSet();
            if (name) status = 'Saved as ' + name + '.';
        } else if (picked.indexOf('Export') === 0) {
            status = exportSet();
        } else if (picked.indexOf('Import') === 0) {
            var result = importSet();
            if (result) return result;
        } else if (picked.indexOf('Delete') === 0) {
            status = deleteSet();
        }
    }
}

// ---- word swaps

function swapsMenu() {
    var status = '';
    while (true) {
        var items = swaps.map(function (s) { return s[0] + ' becomes ' + (s[1] || '(nothing)'); });
        items.unshift('Add a word swap');
        var picked = choose(items, (status ? status + ' ' : '') +
            'Word swaps replace words in everything the mod says, including names built from several messages, like "enemy Hero". Choose one to change or remove it.',
            'Choose', 'Back');
        status = '';
        if (picked === null) return;
        var index = items.indexOf(picked) - 1;
        var current = index >= 0 ? swaps[index] : ['', ''];
        var from = ask('Replace these words (matching capital letters, whole words only):', current[0],
            index >= 0 ? ['Cancel', 'Remove', 'Next'] : ['Cancel', 'Next']);
        if (!from) continue;
        if (from.buttonReturned === 'Remove') {
            swaps.splice(index, 1);
            status = save() ? 'Removed.' : 'Couldn\'t save.';
            continue;
        }
        var fromText = from.textReturned.replace(/\t/g, ' ').trim();
        if (!fromText) continue;
        var to = ask('Replace "' + fromText + '" with (leave empty to remove the words):', current[1], ['Cancel', 'Save']);
        if (!to) continue;
        var entry = [fromText, to.textReturned.replace(/\t/g, ' ').trim()];
        var existing = swaps.map(function (s) { return s[0]; }).indexOf(fromText);
        if (index >= 0) swaps[index] = entry;
        else if (existing >= 0) swaps[existing] = entry;
        else swaps.push(entry);
        status = save() ? 'Saved.' : 'Couldn\'t save.';
    }
}

// ---- converting between the mod's format and the friendly one

function toFriendly(text, e) {
    return text
        .replace(/\{(\d+)\}/g, function (_, n) { return '[' + (e.p[n] || ('part ' + (Number(n) + 1))) + ']'; })
        .replace(/\|4\(([^,()]*),([^()]*)\)/g, function (_, one, many) { return '[' + one + ' or ' + many + ']'; });
}

// Returns {text} or {error}
function fromFriendly(friendly, e) {
    if (/[{}]/.test(friendly)) {
        return { error: 'Curly braces can\'t be used in a message. Use the parts in square brackets instead.' };
    }
    var names = {};
    Object.keys(e.p).forEach(function (n) { names[e.p[n].toLowerCase()] = n; });
    var problem = null;
    var text = friendly.replace(/\[([^\]]*)\]/g, function (whole, inner) {
        var name = inner.trim().toLowerCase();
        if (names.hasOwnProperty(name)) return '{' + names[name] + '}';
        // [card or cards]; the singular can be empty, as in [ or copies of 1]
        var m = /^\s*or\s+(.*)$/.test(inner) ? [null, '', inner.replace(/^\s*or\s+/, '').trim()]
            : /^(.*?) or (.*)$/.exec(inner.trim());
        if (m) return '|4(' + m[1] + ',' + m[2] + ')';
        problem = problem || inner;
        return whole;
    });
    if (problem !== null) {
        return { error: 'I don\'t recognise the part [' + problem + '].' + partsSentence(e) };
    }
    if (/[\[\]]/.test(text)) {
        return { error: 'There\'s a square bracket that isn\'t part of a pair.' + partsSentence(e) };
    }
    if (/\t|\n|\r/.test(text)) {
        text = text.replace(/[\t\n\r]+/g, ' ');
    }
    return { text: text };
}

function partsSentence(e) {
    var parts = Object.keys(e.p).sort(function (a, b) { return a - b; }).map(function (n) { return '[' + e.p[n] + ']'; });
    if (parts.length === 0) return ' This message has no parts filled in by the game.';
    return ' The parts this message can use are: ' + parts.join(', ') + '.';
}

function current(e) {
    return custom.hasOwnProperty(e.k) ? custom[e.k] : e.o;
}

// Letters and digits only, for telling whether a description just repeats the wording
function bare(text) {
    return text.toLowerCase().replace(/\[[^\]]*\]/g, '').replace(/[^a-z0-9]/g, '');
}

// True when most of the description's words are already in the wording, so it would only repeat it
function repeatsWording(description, wording) {
    var words = description.toLowerCase().split(/[^a-z0-9]+/).filter(function (w) { return w.length > 0; });
    if (words.length === 0) return true;
    var have = ' ' + wording.toLowerCase().replace(/[^a-z0-9]+/g, ' ') + ' ';
    var found = words.filter(function (w) {
        var stem = w.length > 4 ? w.substring(0, w.length - 1) : w;
        return have.indexOf(' ' + stem) >= 0;
    }).length;
    return found / words.length >= 0.6;
}

// How a message is listed: what it says now first, then what it's for when that isn't obvious from the wording
function label(e) {
    var now = current(e);
    var preview = now === '' ? 'Silent' : toFriendly(now, e);
    if (preview.length > 100) preview = preview.substring(0, 97) + '...';
    var text = preview;
    var description = e.t;
    // Long messages explain themselves; short ones get a hint of where they're used
    description = description.toLowerCase().replace(/^(gameplay|query|ui|screen) /, '');
    if (preview.length < 40 && !repeatsWording(description, toFriendly(e.o, e) + ' ' + preview)) {
        text += ' (' + description + ')';
    }
    if (custom.hasOwnProperty(e.k)) text += ', changed';
    return text;
}

// Labels for a list, made unique (the list returns the label that was picked)
function labels(entries) {
    var seen = {};
    return entries.map(function (e) {
        var l = label(e);
        if (seen[l]) {
            seen[l]++;
            l += ' (' + seen[l] + ')';
        } else {
            seen[l] = 1;
        }
        return l;
    });
}

// ---- dialogs

function choose(items, prompt, ok, cancel) {
    app.activate();
    var picked = app.chooseFromList(items, {
        withTitle: TITLE, withPrompt: prompt, defaultItems: [items[0]],
        okButtonName: ok || 'Open', cancelButtonName: cancel || 'Back'
    });
    return picked === false ? null : picked[0];
}

function ask(message, answer, buttons) {
    app.activate();
    try {
        return app.displayDialog(message, {
            withTitle: TITLE, defaultAnswer: answer, buttons: buttons,
            defaultButton: buttons[buttons.length - 1], cancelButton: buttons[0]
        });
    } catch (err) {
        return null; // cancelled
    }
}

function tell(message, buttons) {
    app.activate();
    buttons = buttons || ['OK'];
    try {
        return app.displayDialog(message, { withTitle: TITLE, buttons: buttons, defaultButton: buttons[buttons.length - 1] }).buttonReturned;
    } catch (err) {
        return null;
    }
}

// Edits one message. Returns a short status for the list it came from.
function edit(e) {
    var original = toFriendly(e.o, e);
    var hints = [];
    if (Object.keys(e.p).length > 0) hints.push('Parts in square brackets are filled in by the game.');
    if (/\|4\(/.test(e.o)) hints.push('[card or cards] picks the right word for the number before it.');
    hints.push('An empty box makes the message silent.');
    var text = toFriendly(current(e), e);
    while (true) {
        var message = 'Original: ' + (original || '(nothing)') + '\n\n' + hints.join(' ');
        var buttons = custom.hasOwnProperty(e.k) ? ['Cancel', 'Use Original', 'Save'] : ['Cancel', 'Save'];
        var result = ask(message, text, buttons);
        if (!result) return '';
        if (result.buttonReturned === 'Use Original') {
            delete custom[e.k];
            return save() ? 'Back to the original wording.' : 'Couldn\'t save.';
        }
        text = result.textReturned;
        var converted = fromFriendly(text.trim(), e);
        if (converted.error) {
            tell(converted.error);
            continue;
        }
        if (converted.text === e.o) {
            delete custom[e.k];
        } else {
            custom[e.k] = converted.text;
        }
        if (!save()) {
            tell('Your change couldn\'t be saved in ' + PHRASES + '.');
            return '';
        }
        return converted.text === '' ? 'Saved: that message is now silent.' : 'Saved.';
    }
}

// A list of messages to pick from and edit, until Back
function browse(getEntries, heading) {
    var status = '';
    var lastPicked = null;
    while (true) {
        var entries = getEntries();
        if (entries.length === 0) {
            tell(heading + ': none.');
            return;
        }
        var list = labels(entries);
        var prompt = (status ? status + ' ' : '') + heading + ', ' + entries.length +
            (entries.length === 1 ? ' message' : ' messages') + '. Choose one to change it.';
        app.activate();
        var defaultIndex = lastPicked !== null ? Math.max(0, entries.indexOf(lastPicked)) : 0;
        var picked = app.chooseFromList(list, {
            withTitle: TITLE, withPrompt: prompt, defaultItems: [list[defaultIndex]],
            okButtonName: 'Change', cancelButtonName: 'Back'
        });
        if (picked === false) return;
        var e = entries[list.indexOf(picked[0])];
        lastPicked = e;
        status = edit(e);
    }
}

function search() {
    var result = ask('Search for words in a message (what it says now, or its description):', '', ['Cancel', 'Search']);
    if (!result) return;
    var words = result.textReturned.trim().toLowerCase();
    if (!words) return;
    browse(function () {
        return catalog.filter(function (e) {
            return (e.t + ' ' + toFriendly(current(e), e) + ' ' + toFriendly(e.o, e)).toLowerCase().indexOf(words) >= 0;
        });
    }, 'Messages with "' + words + '"');
}

function run(argv) {
    HS = argv[0];
    TITLE = argv[1];
    STRINGS = HS + '/Strings/enUS/ACCESSIBILITY.txt';
    PHRASES = HS + '/Accessibility/macos-phrases.txt';
    SETS_DIR = HS + '/Accessibility/phrase-sets';
    RES = argv[2].replace(/\/[^\/]*$/, '');
    if (!fileExists(STRINGS)) {
        tell('Hearthstone Access\'s messages weren\'t found. Install Hearthstone Access first, then try again.');
        return;
    }
    load(argv[2]);
    var active = parseSet(readFile(PHRASES));
    custom = active.custom;
    swaps = active.swaps;
    setName = active.name;

    var sections = [];
    catalog.forEach(function (e) { if (sections.indexOf(e.s) < 0) sections.push(e.s); });
    var intro = 'Change what the mod says. Changes apply within a couple of seconds, even while you\'re playing.';
    var status = '';
    while (true) {
        var changed = catalog.filter(function (e) { return custom.hasOwnProperty(e.k); });
        var items = ['Search for a message'];
        if (changed.length > 0) items.push('Messages you\'ve changed, ' + changed.length);
        sections.forEach(function (s) {
            items.push(s + ', ' + catalog.filter(function (e) { return e.s === s; }).length + ' messages');
        });
        items.push('Word swaps, ' + swaps.length, 'Phrase sets, using ' + currentSetLabel());
        if (!isEmpty()) items.push('Go back to the original wording');
        var picked = choose(items, (status ? status + ' ' : '') + intro, 'Open', 'Done');
        status = '';
        if (picked === null) return;
        if (picked.indexOf('Phrase sets') === 0) {
            status = setsMenu();
        } else if (picked.indexOf('Word swaps') === 0) {
            swapsMenu();
        } else if (picked.indexOf('Messages you\'ve changed') === 0) {
            browse(function () { return catalog.filter(function (e) { return custom.hasOwnProperty(e.k); }); }, 'Messages you\'ve changed');
        } else if (picked === 'Search for a message') {
            search();
        } else if (picked === 'Go back to the original wording') {
            if (tell('Go back to the original wording? Your changes and word swaps are cleared (saved phrase sets are kept).', ['Cancel', 'Go Back']) === 'Go Back') {
                status = useSet(builtInSets()[0]);
            }
        } else {
            var section = sections.filter(function (s) { return picked.indexOf(s + ', ') === 0 && /messages$/.test(picked); })[0];
            browse(function () { return catalog.filter(function (e) { return e.s === section; }); }, section);
        }
    }
}
