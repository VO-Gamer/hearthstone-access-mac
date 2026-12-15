#!/bin/bash
# Hearthstone Access background helper (part of Hearthstone Access for Mac).
#
# "Hearthstone Access Helper.app", which macOS starts at login (LaunchAgent com.hearthstoneaccess.keepmod), runs
# this whenever Hearthstone's game file changes. Battle.net puts the original game file back when you press Play;
# this puts the mod back straight away, before the game loads it.
#
# It only ever replaces a file it recognises: the original game file the mod was built for, or an older version
# of the mod. Anything else means Hearthstone was updated: the rewrite then prepares itself for the new version
# (hsa-rewrite.sh update-game); if it can't, the game is left alone until the mod is updated.
#
# The Hearthstone Access app talks to it through files in /Applications/Hearthstone/Accessibility:
#   .helper-request    "install" (check now, without speaking) or "restore" (put the original back and stop)
#   .helper-status     what happened: installed, blocked, deferred, game-updated, restored, restore-failed, disabled,
#                      no-mod
#   .helper-disabled   while this exists the helper does nothing (set by "restore")

HS="${HSA_GAME_DIR:-/Applications/Hearthstone}"
ACC="$HS/Accessibility"
TARGET="$HS/Hearthstone.app/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
MOD="$ACC/mod/Assembly-CSharp.dll"
PREVIOUS_MODS="$ACC/mod/previous-mods.txt"
ORIGINAL="$ACC/backup/Assembly-CSharp.original.dll"
# say(): the same voice and speed as the mod (the app puts speak.sh here; plain /usr/bin/say without it)
[ -f "$ACC/speak.sh" ] && . "$ACC/speak.sh"
LOG="$ACC/keep-mod-installed.log"
STATUS="$ACC/.helper-status"
REQUEST="$ACC/.helper-request"
DISABLED="$ACC/.helper-disabled"
LAST_WARNING="$ACC/.helper-last-warning"

[ -d "$ACC" ] || exit 0

log() { echo "$(date '+%Y-%m-%d %H:%M:%S') $*" >> "$LOG"; }
set_status() { echo "$*" > "$STATUS.new" && mv -f "$STATUS.new" "$STATUS"; }

# Checksum of a file, using the .md5 file the app saved next to it when that's newer than the file
hash_of() {
    [ -f "$1" ] || return 0
    if [ -f "$1.md5" ] && [ "$1.md5" -nt "$1" ]; then
        cat "$1.md5"
    else
        md5 -q "$1" 2>/dev/null
    fi
}

# Speaks a warning once, not every time the same problem comes up again
warn_once() {
    [ -n "$QUIET" ] && return 0
    [ "$(cat "$LAST_WARNING" 2>/dev/null)" = "$1" ] && return 0
    echo "$1" > "$LAST_WARNING"
    say "$2" &
}

# Is Hearthstone running? (Only the app's "restore" request waits for it to be closed.)
game_running() {
    pgrep -x Hearthstone >/dev/null 2>&1
}

# Replaces the game file in one step (a copy next to it, then a rename), so the game never sees half a file. It doesn't
# wait for Hearthstone to close (5 December 2026 review): Battle.net puts the original back as you press Play and starts
# the game seconds later, and the mod has to be back before the game loads the file. A game that already has the file
# open keeps its own copy (macOS never changes an open file under it). $2 is the checksum the game file had when the
# helper decided to replace it: if Battle.net changed the file in the meantime (an update), nothing is replaced (returns
# 2), and the helper runs again when the file changes.
copy_into_game() {
    local error tmp="$TARGET.hsa-new.$$"
    if ! error="$(cp -f "$1" "$tmp" 2>&1)"; then
        rm -f "$tmp"
        log "could not stage the game file: $error"
        return 1
    fi
    if [ "$(md5 -q "$TARGET" 2>/dev/null)" != "$2" ] || { [ -z "$2" ] && [ -e "$TARGET" ]; }; then
        rm -f "$tmp"
        log "the game file changed while the helper was replacing it; nothing replaced (it looks again when the file changes)"
        return 2
    fi
    if error="$(mv -f "$tmp" "$TARGET" 2>&1)"; then
        return 0
    fi
    rm -f "$tmp" 2>/dev/null
    log "could not change Hearthstone.app: $error"
    return 1
}

# When Battle.net has just put the original back (you pressed Play): checks the project's release page, at most every
# 12 hours, and says once per version when a newer Hearthstone Access is out. In the background, so the mod goes back
# into the game straight away. The app put update.sh and .update-repo here; no-update-check turns it off.
announce_update() {
    [ -n "$QUIET" ] && return 0
    [ -f "$ACC/update.sh" ] && [ -f "$ACC/.update-repo" ] && [ ! -e "$ACC/no-update-check" ] || return 0
    if [ -f "$ACC/.update-last-check" ] && [ -z "$(find "$ACC/.update-last-check" -mmin +720 2>/dev/null)" ]; then
        return 0
    fi
    touch "$ACC/.update-last-check"
    (
        . "$ACC/.update-repo"
        SHORT_VERSION="$(sed -n 's/.*Rewrite \([0-9][0-9.]*\).*/\1/p' "$ACC/mod/installed-from.txt" 2>/dev/null)"
        [ -n "$SHORT_VERSION" ] || exit 0
        . "$ACC/update.sh"
        release_fetch || exit 0
        [ "$(cat "$ACC/.update-announced" 2>/dev/null)" = "$RELEASE_VERSION" ] && exit 0
        echo "$RELEASE_VERSION" > "$ACC/.update-announced"
        # After the game's own start-up sounds
        sleep 20
        say "Hearthstone Access Rewrite $RELEASE_VERSION is available. It installs itself after you close Hearthstone."
    ) </dev/null >/dev/null 2>&1 &
}

# Player request (30 November 2026): a newer release installs itself while Hearthstone is closed. When the mod is in
# the game and the game is closed (checked every five minutes), at most every 6 hours: asks GitHub, and if there's a
# newer version, starts the Hearthstone Access app in the Accessibility folder to download and install it with no
# dialogs. Only when Hearthstone.app and its game file are there. no-update-check or no-auto-update turns it off.
auto_update() {
    [ -n "$QUIET" ] && return 0
    local app="$ACC/Hearthstone Access.app"
    [ -d "$app" ] && [ -f "$TARGET" ] && [ -f "$ACC/update.sh" ] && [ -f "$ACC/.update-repo" ] || return 0
    # Only an app that knows "auto-update" (an older one would show its window instead)
    grep -q '"auto-update"' "$app/Contents/Resources/launch.sh" 2>/dev/null || return 0
    [ ! -e "$ACC/no-update-check" ] && [ ! -e "$ACC/no-auto-update" ] || return 0
    pgrep -f "Hearthstone.app/Contents/MacOS/Hearthstone" >/dev/null 2>&1 && return 0
    if [ -f "$ACC/.auto-update-last-check" ] && [ -z "$(find "$ACC/.auto-update-last-check" -mmin +360 2>/dev/null)" ]; then
        return 0
    fi
    touch "$ACC/.auto-update-last-check"
    (
        . "$ACC/.update-repo"
        SHORT_VERSION="$(sed -n 's/.*Rewrite \([0-9][0-9.]*\).*/\1/p' "$ACC/mod/installed-from.txt" 2>/dev/null)"
        [ -n "$SHORT_VERSION" ] || exit 0
        . "$ACC/update.sh"
        release_fetch || exit 0
        # Still closed?
        pgrep -f "Hearthstone.app/Contents/MacOS/Hearthstone" >/dev/null 2>&1 && exit 0
        log "automatic update: $RELEASE_VERSION is out; starting the app to install it"
        open -n -g "$app" --args auto-update
    ) </dev/null >/dev/null 2>&1 &
}

is_previous_mod() {
    [ -n "$1" ] && grep -qx "$1" "$PREVIOUS_MODS" 2>/dev/null
}

if [ -f "$LOG" ] && [ "$(stat -f %z "$LOG" 2>/dev/null || echo 0)" -gt 500000 ]; then
    mv -f "$LOG" "$LOG.old"
fi

QUIET=""
if [ -f "$REQUEST" ]; then
    request="$(cat "$REQUEST")"
    rm -f "$REQUEST"
    log "request: $request"
    case "$request" in
        install)
            QUIET=yes
            rm -f "$LAST_WARNING"
            ;;
        restore)
            if game_running; then
                set_status restore-failed game-running
                exit 0
            fi
            current="$(md5 -q "$TARGET" 2>/dev/null)"
            if [ -n "$current" ] && { [ "$current" = "$(hash_of "$MOD")" ] || is_previous_mod "$current"; }; then
                touch "$DISABLED"
                if [ ! -f "$ORIGINAL" ]; then
                    set_status restore-failed no-backup
                elif copy_into_game "$ORIGINAL" "$current"; then
                    log "original game file put back"
                    set_status restored
                else
                    set_status restore-failed blocked
                fi
            elif [ -n "$current" ]; then
                touch "$DISABLED"
                set_status restored not-modded
            else
                set_status restore-failed game-missing
            fi
            exit 0
            ;;
    esac
fi

if [ -f "$DISABLED" ]; then
    set_status disabled
    exit 0
fi
if [ ! -f "$MOD" ]; then
    set_status no-mod
    exit 0
fi

current="$(md5 -q "$TARGET" 2>/dev/null)"
mod="$(hash_of "$MOD")"
original="$(hash_of "$ORIGINAL")"

# The game's build (37.0.2.256589) from Battle.net's record, remembered while the mod is in the game
game_build() { grep -aoE '[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+' "$HS/.product.db" 2>/dev/null | head -1; }
BUILD_FILE="$ACC/.game-build"

if [ -z "$current" ]; then
    # Battle.net's hourly check replaces the mod's game file with the original. When it can't reach Blizzard's
    # servers it has already deleted the file and leaves it missing (found 30 November 2026, its log: "cdn hosts
    # exhausted"), and Hearthstone can't start. If Hearthstone.app is there, the game is the same build as when the mod
    # was last in it, and Battle.net has left the folder alone for two minutes, the mod goes back in (what would have
    # happened after Battle.net restored the original).
    build="$(game_build)"
    if [ -d "$HS/Hearthstone.app" ] && [ -d "$(dirname "$TARGET")" ] && [ -n "$build" ] &&
        [ "$build" = "$(cat "$BUILD_FILE" 2>/dev/null)" ] &&
        [ -n "$(find "$(dirname "$TARGET")" -maxdepth 0 -mmin +2 2>/dev/null)" ] &&
        [ -z "$(find "$HS/.patch.result" -mmin -2 2>/dev/null)" ]; then
        if copy_into_game "$MOD" ""; then
            log "the game file was missing (Battle.net couldn't download the original); mod put back for $build"
            set_status installed
            exit 0
        fi
    fi
    set_status game-missing
    exit 0
fi
if [ "$current" = "$mod" ]; then
    set_status installed
    build="$(game_build)"
    [ -n "$build" ] && [ "$build" != "$(cat "$BUILD_FILE" 2>/dev/null)" ] && echo "$build" > "$BUILD_FILE"
    auto_update
    exit 0
fi

replacing=""
if [ -n "$original" ] && [ "$current" = "$original" ]; then
    replacing="the original game file"
elif is_previous_mod "$current"; then
    replacing="an older version of the mod"
fi

if [ -n "$replacing" ]; then
    if copy_into_game "$MOD" "$current"; then
        log "mod installed (replaced $replacing)"
        rm -f "$LAST_WARNING"
        set_status installed
        announce_update
    elif [ "$?" = 2 ]; then
        set_status deferred
    else
        set_status blocked
        warn_once blocked "Hearthstone Access could not put the mod back into Hearthstone. Open the Hearthstone Access app to fix it."
    fi
    exit 0
fi

# Not a file we know. Make sure it isn't still being written before deciding that Hearthstone was updated.
sleep 1
[ "$(md5 -q "$TARGET" 2>/dev/null)" = "$current" ] || exit 0
# Hearthstone Access rewrite (hsa-rewrite-native): it prepares itself for a new version of Hearthstone, from the
# new original game file, with the update kit the app keeps in Accessibility/HearthstoneAccess
UPDATER="$ACC/HearthstoneAccess/hsa-rewrite.sh"
# Not waiting for Hearthstone to close: a game that started with the new original file keeps it, and the mod is ready
# for the next start (and the player hears that it's getting ready)
if [ -x "$UPDATER" ] && grep -qi "rewrite" "$ACC/mod/installed-from.txt" 2>/dev/null; then
    set_status updating
    [ -n "$QUIET" ] || say "Hearthstone was updated. Hearthstone Access is getting ready for it." &
    if result="$(HSA_GAME_DIR="$HS" "$UPDATER" update-game 2>&1)"; then
        log "$result"
        rm -f "$LAST_WARNING"
        set_status installed
        [ -n "$QUIET" ] || say "$(echo "$result" | tail -1)" &
        # Parts of the mod don't match the new game: look for a newer Hearthstone Access now, not in up to 6 hours
        if grep -q '^missing [1-9]' "$ACC/HearthstoneAccess/game-check.txt" 2>/dev/null; then
            rm -f "$ACC/.auto-update-last-check" "$ACC/.update-last-check"
            log "parts of the mod don't match the new game; checking for a newer version next"
        fi
        exit 0
    fi
    log "the rewrite couldn't prepare itself for this version: $result"
fi
set_status game-updated
log "the game file ($current) isn't one this mod was built for: Hearthstone was probably updated. Leaving it alone."
warn_once "updated $current" "Hearthstone was updated. Open the Hearthstone Access app to update Hearthstone Access."
exit 0
