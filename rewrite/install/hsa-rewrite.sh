#!/bin/bash
# Hearthstone Access rewrite: install, switch back, status.
#
#   hsa-rewrite.sh status     what's installed now
#   hsa-rewrite.sh install    install (or update) the rewrite
#   hsa-rewrite.sh back       go back to the build you had before (build 54), saved when the rewrite was installed
#   hsa-rewrite.sh clean      put the original game file back (no mod at all)
#   hsa-rewrite.sh prepare    (run by the Hearthstone Access app) like install, but leaves the game file itself to the
#                             app's background helper, which has macOS's permission to change Hearthstone.app
#   hsa-rewrite.sh update-game  (run by the background helper) prepare the rewrite for a new version of Hearthstone
#
# After a Hearthstone update the game file is one the helper doesn't know. If the rewrite is what's installed, the
# helper runs update-game (from the copy of this script kept in Accessibility/HearthstoneAccess), which makes the
# rewrite's game file from the new clean file, with every check install does. A hook that no longer matches the new
# game is left out and listed (update-report.txt); the mod turns off just the feature that needed it.
#
# How it fits with build 54's background helper: Battle.net puts the original game file back when you press Play,
# and the helper then copies whatever is in Accessibility/mod into the game. So this script puts the rewrite's game
# file in Accessibility/mod (saving build 54's copy first) and tells the helper that build 54's file is an "older
# mod". Going back does the reverse. Nothing is ever deleted: old copies are kept in Accessibility/HearthstoneAccess.
#
# Safety: Hearthstone must be closed. The game file is only ever made from a CLEAN game file (never from a modded
# one), chosen by its identity, and only when exactly one clean file matches. The patched file is checked before it
# goes in, the game file is replaced in one step, and the result is checked again.

set -u
HS="${HSA_GAME_DIR:-/Applications/Hearthstone}"
ACC="$HS/Accessibility"
GAME="$HS/Hearthstone.app/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
MANAGED="$(dirname "$GAME")"
MODDIR="$ACC/HearthstoneAccess"
CLEANDIR="$MODDIR/clean"
SAVED="$MODDIR/saved-mod"
STAGE="$MODDIR/staging"
HELPER_MOD="$ACC/mod"
HERE="$(cd "$(dirname "$0")" && pwd)"
PATCHER="$HERE/hsa-patcher"
# Intel Macs use hsa-patcher-x64 (an Apple silicon Mac can run either; older kits have only hsa-patcher)
if [ "$(uname -m)" = "x86_64" ] && [ -f "$HERE/hsa-patcher-x64" ]; then
    PATCHER="$HERE/hsa-patcher-x64"
fi
LOG="$MODDIR/install.log"

export HSA_MANAGED="$MANAGED"

say_and_print() { echo "$*"; }
log() { mkdir -p "$MODDIR" && echo "$(date '+%Y-%m-%d %H:%M:%S') $*" >> "$LOG"; }
# Keep the install log small: past 1 MB it becomes install.log.1 (one previous file kept)
[ -f "$LOG" ] && [ "$(stat -f %z "$LOG" 2>/dev/null || echo 0)" -gt 1048576 ] && mv -f "$LOG" "$LOG.1" 2>/dev/null
fail() { say_and_print "Not done: $*"; log "FAILED: $*"; exit 1; }

# Which patcher this is: a checksum of its source code, written by the build (the program comes out a little different
# from every build, even with the same code); the program's own checksum when there's none
patcher_id() {
    local f="$HERE/patcher-id.txt"
    [ -f "$f" ] || f="$MODDIR/patcher-id.txt"
    if [ -f "$f" ]; then echo "source-$(tr -d '[:space:]' < "$f")"; else md5 -q "$PATCHER"; fi
}
kind_of() { "$PATCHER" inspect "$1" 2>/dev/null | head -1; }
mvid_of() { "$PATCHER" inspect "$1" 2>/dev/null | sed -n 's/^mvid: //p'; }

require_closed() {
    # Tests run against a fake game folder (HSA_GAME_DIR) while the real game may be open
    if [ -n "${HSA_GAME_DIR:-}" ] && [ -n "${HSA_TEST_IGNORE_RUNNING:-}" ]; then
        return 0
    fi
    if pgrep -x Hearthstone >/dev/null 2>&1; then
        fail "Hearthstone is running. Quit Hearthstone (Command Q) and run this again."
    fi
}

require_tools() {
    [ -x "$PATCHER" ] || fail "hsa-patcher is missing next to this script ($PATCHER)."
    [ -f "$GAME" ] || fail "Hearthstone isn't in $HS."
    [ -f "$HERE/HearthstoneAccess.dll" ] || fail "HearthstoneAccess.dll is missing next to this script."
}

# Replaces a file in one step: a copy next to it, then a rename
replace_file() {
    local tmp="$2.hsa-new.$$"
    cp -f "$1" "$tmp" && mv -f "$tmp" "$2" && return 0
    rm -f "$tmp"
    return 1
}

# Right before the game file is replaced: it must still be the file this run started from (Battle.net may have updated
# or repaired it meanwhile). The player's own commands also check again that Hearthstone is closed; the helper's
# update-game doesn't wait for that (UPDATING_GAME, see cmd_update_game).
require_original_target() {
    [ -n "${UPDATING_GAME:-}" ] || require_closed
    [ -n "$1" ] && [ "$(md5 -q "$GAME" 2>/dev/null)" = "$1" ] ||
        fail "the game file changed while preparing the mod. Wait for Battle.net to finish and try again."
}

replace_game() {
    local tmp="$GAME.hsa-new.$$"
    cp -f "$1" "$tmp" || fail "couldn't stage a file inside Hearthstone.app."
    if ! (require_original_target "$2"); then
        rm -f "$tmp"
        exit 1
    fi
    mv -f "$tmp" "$GAME" || { rm -f "$tmp"; fail "couldn't change Hearthstone.app."; }
}

# Keeps every clean game file we've seen, named by checksum, so each game build has its backup
remember_clean() {
    local file="$1" sum="$2" dest tmp
    dest="$CLEANDIR/$sum.dll"
    [ -n "$sum" ] && mkdir -p "$CLEANDIR" || return 1
    if [ "$(md5 -q "$dest" 2>/dev/null)" != "$sum" ]; then
        tmp="$dest.hsa-new.$$"
        if ! { cp -f "$file" "$tmp" && [ "$(md5 -q "$tmp")" = "$sum" ] && mv -f "$tmp" "$dest"; }; then
            rm -f "$tmp"
            return 1
        fi
        log "saved clean game file $sum"
    fi
}

# The clean game file for the build that's installed now. Prints its path, or nothing.
find_clean() {
    local current_kind current_mvid candidates=() matches=() f sum
    # Quick (14 December 2026: about 4 seconds of reading the game file over and over): the game file is the one this
    # installer prepared last, and the clean file it was made from (patched-from.txt) is still kept
    local made
    made="$(sed -n 's/^clean //p' "$HELPER_MOD/patched-from.txt" 2>/dev/null)"
    if [ -n "$made" ] && [ -f "$HELPER_MOD/Assembly-CSharp.dll.md5" ] &&
        [ "$(md5 -q "$GAME" 2>/dev/null)" = "$(tr -d '[:space:]' < "$HELPER_MOD/Assembly-CSharp.dll.md5")" ]; then
        for f in "$ACC/backup/Assembly-CSharp.original.dll" "$CLEANDIR/$made.dll"; do
            if [ -f "$f" ] && [ "$(md5 -q "$f")" = "$made" ]; then
                echo "$f"
                return
            fi
        done
    fi
    current_kind="$(kind_of "$GAME")"
    if [ "$current_kind" = "clean" ]; then
        sum="$(md5 -q "$GAME")"
        remember_clean "$GAME" "$sum" && echo "$CLEANDIR/$sum.dll"
        return
    fi
    [ -f "$ACC/backup/Assembly-CSharp.original.dll" ] && candidates+=("$ACC/backup/Assembly-CSharp.original.dll")
    for f in "$CLEANDIR"/*.dll; do [ -f "$f" ] && candidates+=("$f"); done
    if [ "$current_kind" = "rewrite" ]; then
        # A patched file keeps the identity (MVID) of the clean file it was made from
        current_mvid="$(mvid_of "$GAME")"
        [ -n "$current_mvid" ] || return 1
        # (the +"..." form: macOS's bash 3.2 stops at an empty list under set -u)
        for f in "${candidates[@]+"${candidates[@]}"}"; do
            [ "$(kind_of "$f")" = "clean" ] && [ "$(mvid_of "$f")" = "$current_mvid" ] && matches+=("$f")
        done
    elif [ "$current_kind" = "hsa" ]; then
        # Build 54 was made for the game file its helper keeps as "the original"
        f="$ACC/backup/Assembly-CSharp.original.dll"
        [ -f "$f" ] && [ "$(kind_of "$f")" = "clean" ] && matches+=("$f")
    fi
    # The same file may be listed twice (backup and saved copy): count distinct checksums
    local sums
    sums="$(for f in "${matches[@]+"${matches[@]}"}"; do md5 -q "$f"; done | sort -u)"
    if [ "$(echo "$sums" | grep -c .)" = "1" ]; then
        echo "${matches[0]}"
    elif [ "$current_kind" = "rewrite" ] && [ -f "$ACC/backup/Assembly-CSharp.original.dll" ]; then
        # Battle.net can put back the same game build packaged differently (1 December 2026, Hearthstone 37.2: two
        # clean files with one identity, which patched to the same file). The backup is the newest one seen.
        for f in "${matches[@]+"${matches[@]}"}"; do
            if [ "$f" = "$ACC/backup/Assembly-CSharp.original.dll" ]; then
                echo "$f"
                return
            fi
        done
    fi
}

add_previous_mod() {
    local sum="$1"
    [ -n "$sum" ] || return 0
    touch "$HELPER_MOD/previous-mods.txt"
    grep -qx "$sum" "$HELPER_MOD/previous-mods.txt" || echo "$sum" >> "$HELPER_MOD/previous-mods.txt"
}

# Puts a game file into Accessibility/mod (where the helper installs from) and into the game
put_in_place() {
    local file="$1" label="$2" expected="$3" sum old
    # (prepare leaves the game file to the helper, which checks it itself)
    [ -n "${HSA_PREPARE_ONLY:-}" ] || require_original_target "$expected"
    sum="$(md5 -q "$file")"
    mkdir -p "$HELPER_MOD"
    old="$( [ -f "$HELPER_MOD/Assembly-CSharp.dll" ] && md5 -q "$HELPER_MOD/Assembly-CSharp.dll" )"
    [ -n "$old" ] && [ "$old" != "$sum" ] && add_previous_mod "$old"
    rm -f "$HELPER_MOD/patched-from.txt" "$HELPER_MOD/patched-from.out"
    replace_file "$file" "$HELPER_MOD/Assembly-CSharp.dll" || fail "couldn't write $HELPER_MOD."
    echo "$label" > "$HELPER_MOD/installed-from.txt"
    echo "$sum" > "$HELPER_MOD/Assembly-CSharp.dll.md5"
    # What it was made from, for the next install (cmd_install)
    if [ -n "${PATCH_RECORD:-}" ] && [ -f "$STAGE/patch.out" ]; then
        cp -f "$STAGE/patch.out" "$HELPER_MOD/patched-from.out" && printf '%s\n' "$PATCH_RECORD" > "$HELPER_MOD/patched-from.txt"
    fi
    if [ -n "${HSA_PREPARE_ONLY:-}" ]; then
        log "prepared $label ($sum) for the helper to install"
        return 0
    fi
    replace_game "$file" "$expected"
    [ "$(md5 -q "$GAME")" = "$sum" ] || fail "the game file didn't come out right; run this again."
    log "installed $label ($sum)"
}

# What update-game needs, kept next to the mod: this script, the patcher, the hook list and the version
keep_update_kit() {
    [ "$HERE" = "$MODDIR" ] && return 0
    local f
    for f in hsa-rewrite.sh hsa-patcher hsa-patcher-x64 patcher-id.txt hooks.txt VERSION; do
        [ -f "$HERE/$f" ] && replace_file "$HERE/$f" "$MODDIR/$f"
    done
    chmod +x "$MODDIR/hsa-rewrite.sh" "$MODDIR/hsa-patcher" "$MODDIR/hsa-patcher-x64" 2>/dev/null
    log "kept the update kit in $MODDIR"
}

# Build 54's background helper (keep-mod-installed.sh) gives up on a game file it doesn't know. This adds one step
# before that: if the rewrite is installed, it runs update-game. The helper as it was is kept as
# keep-mod-installed.before-rewrite.sh. Done again by every install, in case the app put its own helper back.
HELPER_SCRIPT="$ACC/keep-mod-installed.sh"
add_helper_step() {
    [ -f "$HELPER_SCRIPT" ] || return 0
    # The Rewrite app's own helper already has the step (marked "hsa-rewrite-native")
    grep -q "hsa-rewrite-native" "$HELPER_SCRIPT" && return 0
    # Made again each time from the helper as it was (so a newer version of this step replaces an older one)
    if grep -q "hsa-rewrite update-game" "$HELPER_SCRIPT"; then
        [ -f "$MODDIR/keep-mod-installed.before-rewrite.sh" ] || { log "helper has an update step but its original is missing; left as it is"; return 0; }
    else
        grep -q '^set_status game-updated$' "$HELPER_SCRIPT" || { log "helper script not as expected; update step not added"; return 0; }
        cp -f "$HELPER_SCRIPT" "$MODDIR/keep-mod-installed.before-rewrite.sh"
    fi
    awk '
        /^set_status game-updated$/ && !done {
            print "# Hearthstone Access rewrite (hsa-rewrite update-game): it can prepare itself for a new version of Hearthstone"
            print "UPDATER=\"$ACC/HearthstoneAccess/hsa-rewrite.sh\""
            print "if [ -x \"$UPDATER\" ] && grep -qi \"rewrite\" \"$ACC/mod/installed-from.txt\" 2>/dev/null; then"
            print "    set_status updating"
            print "    [ -n \"$QUIET\" ] || say \"Hearthstone was updated. Hearthstone Access is getting ready for it.\" &"
            print "    if result=\"$(HSA_GAME_DIR=\"$HS\" \"$UPDATER\" update-game 2>&1)\"; then"
            print "        log \"$result\""
            print "        rm -f \"$LAST_WARNING\""
            print "        set_status installed"
            print "        [ -n \"$QUIET\" ] || say \"$(echo \"$result\" | tail -1)\" &"
            print "        exit 0"
            print "    fi"
            print "    log \"the rewrite couldn'"'"'t prepare itself for this version: $result\""
            print "fi"
            done = 1
        }
        { print }
    ' "$MODDIR/keep-mod-installed.before-rewrite.sh" > "$HELPER_SCRIPT.hsa-new" && chmod +x "$HELPER_SCRIPT.hsa-new" && mv -f "$HELPER_SCRIPT.hsa-new" "$HELPER_SCRIPT"
    bash -n "$HELPER_SCRIPT" || { cp -f "$MODDIR/keep-mod-installed.before-rewrite.sh" "$HELPER_SCRIPT"; log "helper step didn't check out; helper put back"; return 0; }
    log "added the update step to the background helper"
}

# Run by the background helper when the game file is new: Hearthstone was updated. The game may already be starting,
# so this doesn't wait for it to close (the rename is safe while it runs; a game that already loaded the file gets
# the mod from the next start), but it replaces nothing if the game file changed again meanwhile.
# The hook list for the game file: hooks.txt plus the hooks the installed add-ons carry inside themselves
# (hsa-patcher addon-hooks), so an add-on's hooks are in the game file only while it's installed
ADDON_DLLS=("$MODDIR/HearthstoneAccessPersonal.dll" "$MODDIR"/addons/*.dll)
write_hook_list() {
    local out="$1" dll extra
    cat "$HERE/hooks.txt" > "$out" 2>/dev/null || return 1
    for dll in "${ADDON_DLLS[@]}"; do
        [ -f "$dll" ] || continue
        extra="$("$PATCHER" addon-hooks "$dll" 2>>"$LOG")" || { log "couldn't read the hooks in $dll"; continue; }
        if [ -n "$extra" ]; then
            printf '\n%s\n' "$extra" >> "$out"
            log "hooks from the add-on $(basename "$dll"): $(printf '%s\n' "$extra" | grep -cv '^#')"
        fi
    done
}

# Every game method and field the mod uses must exist in this game file. Hearthstone 37.2 (1 December
# 2026) changed the card lookups the mod calls, so those calls failed and a login popup went unread. The hooks can still
# match when this fails, so it's checked separately. Writes game-check.txt (the mod reads it when the game starts and
# says when something is missing) and prints how many are missing ("" if the check itself couldn't run).
check_mod_against_game() {
    # Only the mod's own missing names count (the first line, which the mod and the helper read). The add-ons aren't
    # public and update apart from the mod, so an out-of-date add-on is listed for the log but doesn't make the mod
    # say it doesn't match the game (14 December 2026, the player's decision).
    local clean="$1" refs dll out="$STAGE/refcheck.out" addons_out="$STAGE/refcheck-addons.out" missing ran=""
    refs="$STAGE/refs"
    rm -rf "$refs" && mkdir -p "$refs" && cp -f "$clean" "$refs/Assembly-CSharp.dll" || return 0
    [ -f "$MODDIR/HearthstoneAccess.dll" ] && cp -f "$MODDIR/HearthstoneAccess.dll" "$refs/"
    : > "$out"
    : > "$addons_out"
    if [ -f "$MODDIR/HearthstoneAccess.dll" ]; then
        "$PATCHER" refcheck "$MODDIR/HearthstoneAccess.dll" "$refs" "$MANAGED" >> "$out" 2>&1
        case $? in 0|5) ran=yes ;; *) log "couldn't check HearthstoneAccess.dll against the game" ;; esac
    fi
    for dll in "${ADDON_DLLS[@]}"; do
        [ -f "$dll" ] || continue
        "$PATCHER" refcheck "$dll" "$refs" "$MANAGED" >> "$addons_out" 2>&1
        case $? in 0|5) ;; *) log "couldn't check $(basename "$dll") against the game" ;; esac
    done
    rm -rf "$refs"
    cat "$out" "$addons_out" >> "$LOG"
    [ -n "$ran" ] || return 0
    missing="$(grep -c '^MISSING ' "$out")"
    {
        echo "missing $missing"
        echo "game $(game_version)"
        echo "mod $(cat "$HERE/VERSION" 2>/dev/null)"
        grep '^MISSING ' "$out"
        grep '^MISSING ' "$addons_out" | sed 's/^/add-on /'
    } > "$MODDIR/game-check.txt"
    log "checked the mod against the game: $missing missing$(n=$(grep -c '^MISSING ' "$addons_out"); [ "$n" -gt 0 ] && echo " (and $n in an add-on, not counted)")"
    echo "$missing"
}

cmd_update_game() {
    require_tools
    UPDATING_GAME=1
    local new sum report skipped missing
    UPDATE_LOCK="$MODDIR/.updating"
    # A lock older than 10 minutes is left over from an update that was stopped (the Mac slept or shut down): without
    # this check it would block every automatic update after it
    [ -d "$UPDATE_LOCK" ] && [ -n "$(find "$UPDATE_LOCK" -maxdepth 0 -mmin +10 2>/dev/null)" ] && rmdir "$UPDATE_LOCK" 2>/dev/null && log "removed a stale update lock"
    mkdir "$UPDATE_LOCK" 2>/dev/null || fail "another update is running."
    trap 'rmdir "$UPDATE_LOCK" 2>/dev/null' EXIT
    [ "$(kind_of "$GAME")" = "clean" ] || fail "the game file isn't a clean Hearthstone file."
    sum="$(md5 -q "$GAME")"
    remember_clean "$GAME" "$sum" || fail "couldn't keep a verified backup of the new game file."
    new="$CLEANDIR/$sum.dll"
    log "Hearthstone was updated: new clean game file $sum ($(game_version))"
    mkdir -p "$STAGE" || fail "couldn't create $STAGE."
    report="$MODDIR/update-report.txt"
    write_hook_list "$STAGE/hooks-all.txt" || fail "couldn't read the hook list."
    HSA_SKIP_UNMATCHED=1 "$PATCHER" patch "$new" "$STAGE/Assembly-CSharp.dll" "$STAGE/hooks-all.txt" > "$STAGE/patch.out" 2>&1 || { cat "$STAGE/patch.out" >> "$LOG"; fail "the new game file couldn't be prepared (see $LOG)."; }
    cat "$STAGE/patch.out" >> "$LOG"
    "$PATCHER" verify "$STAGE/Assembly-CSharp.dll" >> "$LOG" 2>&1 || fail "the prepared game file didn't pass its check."
    "$PATCHER" ilcheck "$STAGE/Assembly-CSharp.dll" "$new" "$MANAGED" >> "$LOG" 2>&1 || fail "the prepared game file failed the code check (see $LOG)."
    require_original_target "$sum"
    # The new clean file is now "the original" for the helper (the old one stays in $CLEANDIR)
    if [ -f "$ACC/backup/Assembly-CSharp.original.dll" ]; then
        remember_clean "$ACC/backup/Assembly-CSharp.original.dll" "$(md5 -q "$ACC/backup/Assembly-CSharp.original.dll")" ||
            fail "couldn't preserve the previous game file backup."
    fi
    mkdir -p "$ACC/backup"
    replace_file "$new" "$ACC/backup/Assembly-CSharp.original.dll" && echo "$sum" > "$ACC/backup/Assembly-CSharp.original.dll.md5" || fail "couldn't update the backup of the original game file."
    put_in_place "$STAGE/Assembly-CSharp.dll" "Hearthstone Access $(cat "$HERE/VERSION" 2>/dev/null || echo rewrite)" "$sum"
    skipped="$(grep -c '^skipped: ' "$STAGE/patch.out")"
    {
        echo "$(date '+%Y-%m-%d %H:%M:%S') Hearthstone $(game_version), game file $sum"
        echo "Hooks left out because they no longer match the game: $skipped"
        grep '^skipped: ' "$STAGE/patch.out"
    } > "$report"
    missing="$(check_mod_against_game "$new")"
    if [ -n "$missing" ] && [ "$missing" != "0" ]; then
        # The helper checks for a newer Hearthstone Access straight away when it sees this
        say_and_print "Hearthstone was updated, and parts of Hearthstone Access don't match it yet, so some things may not work until Hearthstone Access is updated. If the game is already open, restart it."
    elif [ "$skipped" = "0" ]; then
        say_and_print "Hearthstone Access is ready for the new version of Hearthstone. If the game is already open, restart it."
    else
        say_and_print "Hearthstone Access is ready for the new version of Hearthstone, but $skipped of its game hooks no longer match, so some things may not be read. If the game is already open, restart it."
    fi
}

game_version() {
    /usr/libexec/PlistBuddy -c "Print :CFBundleVersion" "$HS/Hearthstone.app/Contents/Info.plist" 2>/dev/null || echo "unknown version"
}

cmd_status() {
    local kind
    kind="$(kind_of "$GAME")"
    case "$kind" in
        clean) echo "The game file is the original (no mod)." ;;
        rewrite) echo "The Hearthstone Access rewrite is installed." ;;
        hsa) echo "Hearthstone Access (build 54 or another old build) is installed." ;;
        *) echo "The game file isn't one this script knows: Hearthstone was probably updated. Run install." ;;
    esac
    [ -f "$HELPER_MOD/installed-from.txt" ] && echo "Helper installs: $(cat "$HELPER_MOD/installed-from.txt")"
    [ -f "$ACC/.helper-status" ] && echo "Helper status: $(cat "$ACC/.helper-status")"
    [ -f "$MODDIR/update-report.txt" ] && echo "Last automatic update: $(head -2 "$MODDIR/update-report.txt" | tr '\n' ' ')"
    [ -d "$SAVED" ] && echo "Saved for going back: $(cat "$SAVED/installed-from.txt" 2>/dev/null || echo 'a previous build')"
    if [ -f "$MODDIR/HearthstoneAccess.log" ]; then
        echo "Last rewrite log lines:"
        tail -5 "$MODDIR/HearthstoneAccess.log"
    fi
}

cmd_install() {
    require_tools
    require_closed
    local clean current expected
    expected="$(md5 -q "$GAME")"
    clean="$(find_clean)"
    [ -n "$clean" ] || fail "couldn't find exactly one original game file for this version of Hearthstone. If Hearthstone was just updated, press Play in Battle.net once, quit, and run this again."
    log "using clean game file $(md5 -q "$clean")"

    # 1. The mod's own files (staged, then moved)
    mkdir -p "$STAGE" || fail "couldn't create $STAGE."
    cp -f "$HERE/HearthstoneAccess.dll" "$STAGE/" || fail "couldn't copy the mod files."
    # 2. The patched game file, checked before use
    local hooks=()
    if [ -f "$HERE/hooks.txt" ]; then
        write_hook_list "$STAGE/hooks-all.txt" || fail "couldn't read the hook list. Nothing was changed."
        hooks=("$STAGE/hooks-all.txt")
    fi
    # The game file prepared before is reused when the game, the hooks and the patcher are the same (14 December 2026,
    # player: updates take long; preparing it again took 8 of the 10 seconds, for the same file)
    local inputs="" record="$HELPER_MOD/patched-from.txt"
    [ ${#hooks[@]} -gt 0 ] && inputs="$(md5 -q "$STAGE/hooks-all.txt") $(patcher_id)"
    PATCH_RECORD=""
    if [ -n "$inputs" ] && [ -f "$record" ] && [ -f "$HELPER_MOD/patched-from.out" ] &&
        [ "$(sed -n 1p "$record")" = "clean $(md5 -q "$clean")" ] && [ "$(sed -n 2p "$record")" = "inputs $inputs" ] &&
        [ -f "$HELPER_MOD/Assembly-CSharp.dll" ] && cp -f "$HELPER_MOD/Assembly-CSharp.dll" "$STAGE/Assembly-CSharp.dll" &&
        [ "$(md5 -q "$STAGE/Assembly-CSharp.dll")" = "$(tr -d '[:space:]' < "$HELPER_MOD/Assembly-CSharp.dll.md5" 2>/dev/null)" ]; then
        cp -f "$HELPER_MOD/patched-from.out" "$STAGE/patch.out"
        log "the game file prepared before is reused: same game, hooks and patcher ($(md5 -q "$STAGE/Assembly-CSharp.dll"))"
        PATCH_RECORD="$(printf 'clean %s\ninputs %s' "$(md5 -q "$clean")" "$inputs")"
    else
    rm -f "$STAGE/Assembly-CSharp.dll"
    if ! "$PATCHER" patch "$clean" "$STAGE/Assembly-CSharp.dll" "${hooks[@]+"${hooks[@]}"}" > "$STAGE/patch.out" 2>&1; then
        cat "$STAGE/patch.out" >> "$LOG"
        # The app may meet a newer Hearthstone than this package was made for: leave out the hooks that no longer
        # match (as update-game does) rather than not installing at all
        [ -n "${HSA_PREPARE_ONLY:-}" ] || fail "the game file couldn't be prepared (see $LOG). Nothing was changed."
        HSA_SKIP_UNMATCHED=1 "$PATCHER" patch "$clean" "$STAGE/Assembly-CSharp.dll" "${hooks[@]+"${hooks[@]}"}" > "$STAGE/patch.out" 2>&1 || { cat "$STAGE/patch.out" >> "$LOG"; fail "the game file couldn't be prepared (see $LOG). Nothing was changed."; }
    fi
    cat "$STAGE/patch.out" >> "$LOG"
    "$PATCHER" verify "$STAGE/Assembly-CSharp.dll" >> "$LOG" 2>&1 || fail "the prepared game file didn't pass its check. Nothing was changed."
    # The code the patcher added must pass Microsoft's IL verifier, and every reference must exist in the game
    "$PATCHER" ilcheck "$STAGE/Assembly-CSharp.dll" "$clean" "$MANAGED" >> "$LOG" 2>&1 || fail "the prepared game file failed the code check (see $LOG). Nothing was changed."
    [ -n "$inputs" ] && PATCH_RECORD="$(printf 'clean %s\ninputs %s' "$(md5 -q "$clean")" "$inputs")"
    fi

    # 3. Save what the helper installs now (build 54), once
    [ -n "${HSA_PREPARE_ONLY:-}" ] || require_original_target "$expected"
    current="$( [ -f "$HELPER_MOD/Assembly-CSharp.dll" ] && kind_of "$HELPER_MOD/Assembly-CSharp.dll" )"
    if [ "$current" = "hsa" ] && [ "$(kind_of "$GAME")" = "hsa" ]; then
        mkdir -p "$SAVED"
        local original_mvid
        original_mvid="$(mvid_of "$clean")"
        if [ -n "$original_mvid" ]; then
            cp -f "$HELPER_MOD/Assembly-CSharp.dll" "$SAVED/" &&
                printf '%s\n' "$original_mvid" > "$SAVED/original-mvid" ||
                fail "couldn't save the previous mod."
            cp -f "$HELPER_MOD/installed-from.txt" "$SAVED/" 2>/dev/null
            log "saved the previous build for going back: $(cat "$SAVED/installed-from.txt" 2>/dev/null)"
        fi
    fi

    # 4. Mod files into place, then the game file
    replace_file "$STAGE/HearthstoneAccess.dll" "$MODDIR/HearthstoneAccess.dll" || fail "couldn't install HearthstoneAccess.dll."
    if [ -d "$HERE/Strings" ]; then
        mkdir -p "$MODDIR/Strings" && cp -Rf "$HERE/Strings/." "$MODDIR/Strings/"
    fi
    # Sound cues, where the mod plays them from
    if [ -d "$HERE/Sounds" ]; then
        mkdir -p "$ACC/Sounds" && cp -f "$HERE/Sounds/"*.wav "$ACC/Sounds/" || fail "couldn't install the sounds."
    fi
    # Add-ons, if any, are left as they are: an update of the mod keeps them (and the hooks they carry, write_hook_list)
    if [ -z "${HSA_PREPARE_ONLY:-}" ]; then
        local clean_sum backup="$ACC/backup/Assembly-CSharp.original.dll"
        clean_sum="$(md5 -q "$clean")"
        mkdir -p "$ACC/backup" &&
            { [ "$clean" = "$backup" ] || replace_file "$clean" "$backup"; } &&
            printf '%s\n' "$clean_sum" > "$backup.md5" ||
            fail "couldn't update the backup of the original game file."
    fi
    put_in_place "$STAGE/Assembly-CSharp.dll" "Hearthstone Access $(cat "$HERE/VERSION" 2>/dev/null || echo rewrite)" "$expected"
    rm -f "$ACC/.helper-disabled"
    keep_update_kit
    add_helper_step
    check_mod_against_game "$clean" > /dev/null
    if [ -n "${HSA_PREPARE_ONLY:-}" ]; then
        say_and_print "prepared $(grep -c '^skipped: ' "$STAGE/patch.out" 2>/dev/null)"
        return 0
    fi
    say_and_print "Done: the Hearthstone Access rewrite is installed. Start Hearthstone from Battle.net as usual. To go back to your previous build, run: hsa-rewrite.sh back"
}

# After an add-on is installed or removed (its app runs this): the game file prepared again from the clean one, with
# the hooks of the add-ons installed now. Only the game file changes.
cmd_repatch() {
    require_tools
    require_closed
    local clean expected
    expected="$(md5 -q "$GAME")"
    [ "$(kind_of "$GAME")" = "rewrite" ] || fail "the Hearthstone Access rewrite isn't installed in the game. Install it first."
    clean="$(find_clean)"
    [ -n "$clean" ] || fail "couldn't find the original game file for this version of Hearthstone."
    mkdir -p "$STAGE" || fail "couldn't create $STAGE."
    write_hook_list "$STAGE/hooks-all.txt" || fail "couldn't read the hook list. Nothing was changed."
    log "preparing the game file again for the add-ons"
    HSA_SKIP_UNMATCHED=1 "$PATCHER" patch "$clean" "$STAGE/Assembly-CSharp.dll" "$STAGE/hooks-all.txt" > "$STAGE/patch.out" 2>&1 || { cat "$STAGE/patch.out" >> "$LOG"; fail "the game file couldn't be prepared (see $LOG). Nothing was changed."; }
    cat "$STAGE/patch.out" >> "$LOG"
    "$PATCHER" verify "$STAGE/Assembly-CSharp.dll" >> "$LOG" 2>&1 || fail "the prepared game file didn't pass its check. Nothing was changed."
    "$PATCHER" ilcheck "$STAGE/Assembly-CSharp.dll" "$clean" "$MANAGED" >> "$LOG" 2>&1 || fail "the prepared game file failed the code check (see $LOG). Nothing was changed."
    put_in_place "$STAGE/Assembly-CSharp.dll" "Hearthstone Access $(cat "$HERE/VERSION" 2>/dev/null || echo rewrite)" "$expected"
    say_and_print "Done: the game file is ready for your add-ons."
}

cmd_back() {
    require_closed
    local clean expected original_mvid
    expected="$(md5 -q "$GAME")"
    [ -f "$SAVED/Assembly-CSharp.dll" ] || fail "there's no saved build to go back to."
    [ "$(kind_of "$SAVED/Assembly-CSharp.dll")" = "hsa" ] || fail "the saved file isn't a Hearthstone Access build."
    clean="$(find_clean)"
    [ -n "$clean" ] || fail "couldn't find the original game file for this version."
    original_mvid="$(cat "$SAVED/original-mvid" 2>/dev/null)"
    if [ -n "$original_mvid" ]; then
        [ "$(mvid_of "$clean")" = "$original_mvid" ] || fail "the saved mod is for a different Hearthstone build."
    else
        # Existing confirmed build 54 saves predate the version file.
        [ "$(md5 -q "$clean")" = "cf25eeb1fe0b8b25d703e032ae803f89" ] || fail "couldn't match the saved mod to this Hearthstone build."
    fi
    put_in_place "$SAVED/Assembly-CSharp.dll" "$(cat "$SAVED/installed-from.txt" 2>/dev/null || echo 'previous build')" "$expected"
    say_and_print "Done: your previous build is back. The rewrite stays in Accessibility/HearthstoneAccess; run install to use it again."
}

cmd_clean() {
    require_closed
    local clean expected
    expected="$(md5 -q "$GAME")"
    clean="$(find_clean)"
    [ -n "$clean" ] || fail "couldn't find the original game file for this version."
    touch "$ACC/.helper-disabled"
    replace_game "$clean" "$expected"
    [ "$(kind_of "$GAME")" = "clean" ] || fail "the game file didn't come out right."
    log "original game file put back; helper disabled"
    say_and_print "Done: the original game file is back and the background helper is paused. Run install or back to use a mod again."
}

case "${1:-status}" in
    status) cmd_status ;;
    install) cmd_install ;;
    prepare) HSA_PREPARE_ONLY=1; cmd_install ;;
    back) cmd_back ;;
    clean) cmd_clean ;;
    update-game) cmd_update_game ;;
    repatch) cmd_repatch ;;
    *) echo "usage: $0 status | install | prepare | back | clean | update-game | repatch"; exit 2 ;;
esac
