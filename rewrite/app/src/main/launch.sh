#!/bin/bash
# Hearthstone Access for Mac (unofficial port): installs, updates and removes the Hearthstone Access mod.
#
# Rewrite 1.0: the mod is the Hearthstone Access rewrite (Resources/rewrite). Its installer (hsa-rewrite.sh prepare)
# makes the game file on this Mac from Hearthstone's own original file, so the app carries no game code and works
# for any Hearthstone version its hooks still fit; the background helper then puts that file in the game, and when
# Hearthstone updates, the helper has the rewrite prepare itself again (hsa-rewrite.sh update-game).
#
# The app runs this script; Contents/MacOS/HearthstoneAccess is a small launcher for it, so that macOS treats
# what it does as this app. Everything it does is logged to ~/Library/Logs/Hearthstone Access.log
#
# How the mod stays installed: Battle.net puts the original game file back whenever you press Play. A background
# helper ("Hearthstone Access Helper.app" in /Applications/Hearthstone/Accessibility, started at login by the
# LaunchAgent com.hearthstoneaccess.keepmod) puts the mod back straight away. Only the helper ever changes
# Hearthstone.app, so it's the only thing macOS may ask permission for (App Management), and that permission
# survives updates of this app.

set -u
export PATH="/usr/local/share/dotnet:/usr/local/bin:/opt/homebrew/bin:$HOME/.dotnet:/usr/bin:/bin:/usr/sbin:/sbin"

RES="$(cd "$(dirname "$0")" && pwd)"
APP="$(cd "$RES/../.." && pwd)"
. "$RES/app-info.sh"
. "$RES/update.sh"
# say(): the same voice and speed as the mod's system voice
. "$RES/speak.sh"

HS="/Applications/Hearthstone"
ACC="$HS/Accessibility"
GAME_APP="$HS/Hearthstone.app"
GAME_DLL="$GAME_APP/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
GAME_BINARY="Hearthstone.app/Contents/MacOS/Hearthstone"
STRINGS="$HS/Strings/enUS"
MOD_DIR="$ACC/mod"
PREVIOUS_MODS="$MOD_DIR/previous-mods.txt"
BACKUP="$ACC/backup/Assembly-CSharp.original.dll"
REWRITE="$RES/rewrite"
REWRITE_VERSION="$(cat "$REWRITE/VERSION" 2>/dev/null)"
INSTALLED_LABEL="Hearthstone Access $REWRITE_VERSION"
LABEL="com.hearthstoneaccess.keepmod"
AGENT="$HOME/Library/LaunchAgents/$LABEL.plist"
DOMAIN="gui/$(id -u)"
HELPER_NAME="Hearthstone Access Helper.app"
HELPER_APP="$ACC/$HELPER_NAME"
HELPER_EXE="$HELPER_APP/Contents/MacOS/HearthstoneAccessHelper"
INSTALLED_APP="$ACC/Hearthstone Access.app"
# Add-ons downloaded with a newer version, put in place by that version once it has installed the mod
PENDING_ADDONS="$ACC/.pending-addons"
# Asks the mod to close Hearthstone (it watches for this file in the game)
QUIT_REQUEST="$ACC/.quit-game-request"
STATUS="$ACC/.helper-status"
REQUEST="$ACC/.helper-request"
DISABLED="$ACC/.helper-disabled"
LOG="$HOME/Library/Logs/Hearthstone Access.log"
APP_MANAGEMENT_SETTINGS="x-apple.systempreferences:com.apple.preference.security?Privacy_AppBundles"
LOGIN_ITEMS_SETTINGS="x-apple.systempreferences:com.apple.LoginItems-Settings.extension"

ITEM_INSTALL="Install Hearthstone Access"
ITEM_UPDATE="Repair Hearthstone Access"
ITEM_REMOVE="Remove Hearthstone Access"
ITEM_PHRASES="Change what the mod says"
ITEM_README="Open the read me"
ITEM_CHECK="Check for a newer version"

ORIG_SRC=""
ORIG_MD5=""

log() { echo "$(date '+%Y-%m-%d %H:%M:%S') $*" >> "$LOG"; }
md5_of() {
    [ -f "$1" ] || return 0
    if [ -s "$1.md5" ] && [ "$1.md5" -nt "$1" ]; then
        cat "$1.md5"
    else
        md5 -q "$1" 2>/dev/null
    fi
}
game_build() { grep -aoE '[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+' "$HS/.product.db" 2>/dev/null | head -1; }

# dialog MESSAGE BUTTON... : shows a dialog and prints the button chosen. The last button is the default one.
# Prints "Cancel" if the dialog was cancelled.
dialog() {
    local message="$1"
    shift
    # An automatic update (from the background helper) shows nothing: whatever would have asked is left as it is
    if [ -n "${AUTO:-}" ]; then
        log "automatic update, no dialog: $message"
        echo "Cancel"
        return 0
    fi
    osascript - "$TITLE" "$message" "$@" 2>/dev/null <<'APPLESCRIPT'
on run argv
    set theTitle to item 1 of argv
    set theMessage to item 2 of argv
    set theButtons to items 3 thru -1 of argv
    activate
    try
        set answer to display dialog theMessage with title theTitle buttons theButtons default button (count of theButtons) with icon note
        return button returned of answer
    on error number -128
        return "Cancel"
    end try
end run
APPLESCRIPT
}

# choose PROMPT ITEM... : shows a list to choose from and prints the item chosen, or nothing if cancelled.
choose() {
    local prompt="$1"
    shift
    osascript - "$TITLE" "$prompt" "$@" 2>/dev/null <<'APPLESCRIPT'
on run argv
    set theTitle to item 1 of argv
    set thePrompt to item 2 of argv
    set theItems to items 3 thru -1 of argv
    activate
    set picked to choose from list theItems with title theTitle with prompt thePrompt default items {item 1 of theItems} OK button name "Continue" cancel button name "Quit"
    if picked is false then return ""
    return item 1 of picked
end run
APPLESCRIPT
}

# Shows a problem, with a button that opens the log in TextEdit
problem() {
    log "problem: $*"
    # A copy that's easy to find (and to send with a bug report)
    [ -d "$ACC" ] && cp -f "$LOG" "$ACC/Hearthstone Access app.log" 2>/dev/null
    local answer
    answer="$(dialog "$*" "Open Log" "OK")"
    if [ "$answer" = "Open Log" ]; then
        open -e "$LOG"
    fi
}

is_installed() {
    [ -f "$AGENT" ] || [ -d "$HELPER_APP" ] || [ -f "$MOD_DIR/Assembly-CSharp.dll" ]
}

is_known_mod() {
    [ -n "$1" ] || return 1
    [ "$1" = "$(md5_of "$MOD_DIR/Assembly-CSharp.dll")" ] && return 0
    grep -qx "$1" "$PREVIOUS_MODS" 2>/dev/null
}

# What a game file is: clean (Hearthstone's own), rewrite, hsa (an older Hearthstone Access build), or other
kind_of() {
    local patcher="$ACC/.hsa-patcher-check" src="$REWRITE/hsa-patcher"
    # Intel Macs use the x64 patcher, as the installer does
    if [ "$(uname -m)" = "x86_64" ] && [ -f "$REWRITE/hsa-patcher-x64" ]; then
        src="$REWRITE/hsa-patcher-x64"
    fi
    if [ ! -x "$patcher" ] || ! cmp -s "$src" "$patcher"; then
        mkdir -p "$ACC" && cp -f "$src" "$patcher" && xattr -d com.apple.quarantine "$patcher" 2>/dev/null; chmod +x "$patcher"
    fi
    # The patcher reads the game's own libraries (mscorlib and the rest) from the game's Managed folder: without
    # HSA_MANAGED it can't read a clean game file, so the backup looked unrecognised
    HSA_MANAGED="$(dirname "$GAME_DLL")" "$patcher" inspect "$1" 2>/dev/null | head -1
}

remember_mod() {
    [ -n "$1" ] || return 0
    mkdir -p "$MOD_DIR"
    grep -qx "$1" "$PREVIOUS_MODS" 2>/dev/null || echo "$1" >> "$PREVIOUS_MODS"
}

ensure_game_closed() {
    while pgrep -f "$GAME_BINARY" >/dev/null 2>&1; do
        local answer
        answer="$(dialog "Hearthstone is running. Quit Hearthstone, then choose Try Again." "Cancel" "Try Again")"
        [ "$answer" = "Try Again" ] || return 1
    done
    return 0
}

# Works out which file holds Hearthstone's original Assembly-CSharp.dll (ORIG_SRC) and its checksum (ORIG_MD5).
# If a mod is in the game right now, the original is the backup taken when the mod was installed.
detect_original() {
    local game_md5 kind
    game_md5="$(md5_of "$GAME_DLL")"
    if [ -z "$game_md5" ]; then
        problem "Hearthstone's game files are incomplete. Open Battle.net, let it finish updating or repairing Hearthstone, then try again."
        return 1
    fi
    kind="$(kind_of "$GAME_DLL")"
    if [ "$kind" = "clean" ]; then
        ORIG_SRC="$GAME_DLL"
        ORIG_MD5="$game_md5"
    elif [ -f "$BACKUP" ] && [ "$(kind_of "$BACKUP")" = "clean" ] && { [ "$kind" = "rewrite" ] || [ "$kind" = "hsa" ] || is_known_mod "$game_md5"; }; then
        remember_mod "$game_md5"
        ORIG_SRC="$BACKUP"
        ORIG_MD5="$(md5 -q "$BACKUP")"
    else
        problem "Hearthstone has a changed game file that Hearthstone Access doesn't recognise. In Battle.net, select Hearthstone, open the options menu next to Play, choose Scan and Repair and wait for it to finish. Then try again."
        return 1
    fi
    log "game $(game_build), game file $game_md5 ($kind), original $ORIG_MD5 (from $ORIG_SRC)"
    return 0
}

write_agent() {
    mkdir -p "$HOME/Library/LaunchAgents"
    cat > "$AGENT" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>Label</key>
    <string>$LABEL</string>
    <key>ProgramArguments</key>
    <array>
        <string>$HELPER_EXE</string>
        <string>--watch</string>
        <string>$GAME_DLL</string>
    </array>
    <key>RunAtLoad</key>
    <true/>
    <key>KeepAlive</key>
    <true/>
    <key>ProcessType</key>
    <string>Background</string>
    <key>AssociatedBundleIdentifiers</key>
    <array>
        <string>$HELPER_BUNDLE_ID</string>
    </array>
</dict>
</plist>
PLIST
}

# Puts the helper app, its script and the LaunchAgent in place. The helper app is only replaced when it has
# changed, because macOS ties its App Management permission to the exact app.
install_helper() {
    local staging="$ACC/.helper-staging"
    HELPER_CHANGED=""
    rm -rf "$staging"
    if ! { mkdir -p "$staging" && tar -xf "$RES/helper.tar" -C "$staging"; } >>"$LOG" 2>&1; then
        problem "Couldn't set up the background helper in /Applications/Hearthstone/Accessibility."
        return 1
    fi
    xattr -dr com.apple.quarantine "$staging" 2>/dev/null
    if [ -d "$HELPER_APP" ] && diff -rq "$staging/$HELPER_NAME" "$HELPER_APP" >/dev/null 2>&1; then
        rm -rf "$staging"
    elif ! { HELPER_CHANGED=yes && launchctl bootout "$DOMAIN/$LABEL" >/dev/null 2>&1;
             rm -rf "$HELPER_APP" && mv "$staging/$HELPER_NAME" "$HELPER_APP" && rm -rf "$staging"; } >>"$LOG" 2>&1; then
        problem "Couldn't replace Hearthstone Access Helper in /Applications/Hearthstone/Accessibility. Delete it there, then try again."
        return 1
    fi
    # Replaced in one step, so nothing ever runs half a script
    if ! cmp -s "$RES/keep-mod-installed.sh" "$ACC/keep-mod-installed.sh" &&
        ! { cp -f "$RES/keep-mod-installed.sh" "$ACC/.keep-mod-installed.sh.new" &&
            mv -f "$ACC/.keep-mod-installed.sh.new" "$ACC/keep-mod-installed.sh"; } >>"$LOG" 2>&1; then
        problem "Couldn't set up the background helper."
        return 1
    fi
    # The update check, for the helper's spoken notice of a newer version
    { cp -f "$RES/update.sh" "$ACC/.update.sh.new" && mv -f "$ACC/.update.sh.new" "$ACC/update.sh" &&
        cp -f "$RES/speak.sh" "$ACC/.speak.sh.new" && mv -f "$ACC/.speak.sh.new" "$ACC/speak.sh" &&
        printf 'UPDATE_REPO=%q\n' "$UPDATE_REPO" > "$ACC/.update-repo"; } >>"$LOG" 2>&1
    local agent_before
    agent_before="$(cat "$AGENT" 2>/dev/null)"
    if ! write_agent >>"$LOG" 2>&1; then
        problem "Couldn't set up the background helper."
        return 1
    fi
    [ "$agent_before" = "$(cat "$AGENT" 2>/dev/null)" ] || HELPER_CHANGED=yes
    # Left over from the installer script in the first beta
    rm -f "$ACC/.mod-installed-stamp"
}

# Keeps a copy of this app next to the mod, so it can be opened again to update or remove it
copy_app() {
    local here there
    here="$(cd "$APP" && pwd -P)"
    there="$(cd "$INSTALLED_APP" 2>/dev/null && pwd -P)"
    [ "$here" = "$there" ] && return 0
    if cmp -s "$RES/app-info.sh" "$INSTALLED_APP/Contents/Resources/app-info.sh"; then
        return 0
    fi
    rm -rf "$INSTALLED_APP.new"
    if ditto "$APP" "$INSTALLED_APP.new" >>"$LOG" 2>&1; then
        xattr -dr com.apple.quarantine "$INSTALLED_APP.new" 2>/dev/null
        rm -rf "$INSTALLED_APP" && mv "$INSTALLED_APP.new" "$INSTALLED_APP"
    else
        rm -rf "$INSTALLED_APP.new"
        log "couldn't keep a copy of the app in $ACC"
    fi
}

# (Re)starts the helper with a request for it, and prints what it reports back (empty if it doesn't answer)
run_helper() {
    local request="$1"
    rm -f "$STATUS"
    echo "$request" > "$REQUEST"
    [ "$request" = "install" ] && rm -f "$DISABLED"
    local i
    if [ -z "${HELPER_CHANGED:-}" ] && launchctl print "$DOMAIN/$LABEL" >/dev/null 2>&1; then
        # Running and unchanged: restart it in place, so it reads the request
        launchctl kickstart -k "$DOMAIN/$LABEL" >>"$LOG" 2>&1
    else
        launchctl bootout "$DOMAIN/$LABEL" >/dev/null 2>&1
        for i in $(seq 1 50); do
            launchctl print "$DOMAIN/$LABEL" >/dev/null 2>&1 || break
            sleep 0.1
        done
        for i in 1 2 3 4 5; do
            launchctl bootstrap "$DOMAIN" "$AGENT" >>"$LOG" 2>&1 && break
            sleep 0.5
        done
        HELPER_CHANGED=""
    fi
    for i in $(seq 1 150); do
        if [ -s "$STATUS" ]; then
            cat "$STATUS"
            return 0
        fi
        sleep 0.1
    done
    return 1
}

stop_helper() {
    launchctl bootout "$DOMAIN/$LABEL" >/dev/null 2>&1
    rm -f "$AGENT"
}

# Asks the helper to put the mod in the game, and helps with whatever stops it
activate_mod() {
    local status answer
    status="$(run_helper install)"
    while true; do
        log "helper: ${status:-no answer}"
        case "$status" in
            installed*)
                return 0
                ;;
            blocked*)
                answer="$(dialog "macOS stopped Hearthstone Access from changing Hearthstone. To allow it:

1. Choose Open Settings. System Settings opens at Privacy & Security, App Management.
2. Turn on Hearthstone Access Helper. If it isn't in the list, use the Add button below the list and choose it from Applications, Hearthstone, Accessibility.
3. Come back here and choose Try Again." "Cancel" "Open Settings" "Try Again")"
                case "$answer" in
                    "Open Settings")
                        open "$APP_MANAGEMENT_SETTINGS"
                        continue
                        ;;
                    "Try Again")
                        status="$(run_helper install)"
                        continue
                        ;;
                    *)
                        return 1
                        ;;
                esac
                ;;
            "")
                answer="$(dialog "The Hearthstone Access background helper didn't start. In System Settings, General, Login Items & Extensions, make sure Hearthstone Access Helper is allowed to run in the background, then choose Try Again." "Cancel" "Open Settings" "Try Again")"
                case "$answer" in
                    "Open Settings")
                        open "$LOGIN_ITEMS_SETTINGS"
                        continue
                        ;;
                    "Try Again")
                        status="$(run_helper install)"
                        continue
                        ;;
                    *)
                        return 1
                        ;;
                esac
                ;;
            game-updated*|deferred*)
                problem "Hearthstone's game file changed while installing. If Battle.net is updating Hearthstone, wait for it to finish, then open Hearthstone Access again."
                return 1
                ;;
            *)
                problem "The background helper reported a problem: $status"
                return 1
                ;;
        esac
    done
}

# Prepares the rewrite: its files in Accessibility/HearthstoneAccess, and its game file (made here from the original)
# in Accessibility/mod, where the helper installs it from. Then the helper puts it in the game.
install_rewrite() {
    log "installing $INSTALLED_LABEL"
    local result
    if ! {
        mkdir -p "$MOD_DIR" "$ACC/backup" "$STRINGS" &&
        { [ "$ORIG_SRC" = "$BACKUP" ] || cp -f "$ORIG_SRC" "$BACKUP"; } &&
        md5 -q "$BACKUP" > "$BACKUP.md5" &&
        remember_mod "$(md5_of "$MOD_DIR/Assembly-CSharp.dll")" &&
        cp -f "$REWRITE/Strings/enUS/ACCESSIBILITY.txt" "$STRINGS/ACCESSIBILITY.txt"
    } >>"$LOG" 2>&1; then
        problem "Couldn't copy the mod's files into the Hearthstone folder."
        return 1
    fi
    # Build 54's add-ons folder: the rewrite keeps its own add-ons with the mod
    [ -d "$ACC/addons" ] && mkdir -p "$ACC/_to_delete" && rm -rf "$ACC/_to_delete/addons" && mv -f "$ACC/addons" "$ACC/_to_delete/addons"
    # Run from a copy without the download's quarantine mark, which would stop macOS from running the patcher
    local kit="$ACC/.rewrite-staging"
    rm -rf "$kit"
    if ! { ditto "$REWRITE" "$kit" && xattr -dr com.apple.quarantine "$kit" 2>/dev/null; chmod +x "$kit/hsa-rewrite.sh" "$kit/hsa-patcher" "$kit/hsa-patcher-x64" 2>/dev/null; } >>"$LOG" 2>&1; then
        rm -rf "$kit"
        problem "Couldn't copy the mod's files into the Hearthstone folder."
        return 1
    fi
    # Add-ons downloaded with this version go in first: the game file is prepared with the hooks they carry
    apply_pending_addons
    result="$("$kit/hsa-rewrite.sh" prepare 2>>"$LOG")"
    rm -rf "$kit"
    log "rewrite: $result"
    case "$result" in
        "prepared "*) ;;
        *)
            problem "Hearthstone Access couldn't get ready for this version of Hearthstone. ${result#Not done: }"
            return 1
            ;;
    esac
    SKIPPED_HOOKS="${result#prepared }"
    install_helper || { unfinished_update; return 1; }
    copy_app
    activate_mod || { unfinished_update; return 1; }
}

# The mod's own file is already the new one here, but Hearthstone still has the old game file: the new one waits in
# Accessibility/mod until the helper can put it in (7 December 2026, a tester's game ran 0.3.2 with a game file from
# 29 November). The dialogs above say why, but an automatic update shows none, so it says so; the mod says it again
# at each start of the game until the update is finished.
unfinished_update() {
    log "update not finished: the new game file waits in $MOD_DIR for the helper"
    if [ -n "${AUTO:-}" ]; then
        say "Hearthstone Access couldn't finish updating. Open the Hearthstone Access app and choose Repair Hearthstone Access."
    fi
}

finished() {
    local note=""
    if [ "${SKIPPED_HOOKS:-0}" != "0" ] && [ -n "${SKIPPED_HOOKS:-}" ]; then
        note="

This version of Hearthstone is newer than this app, and $SKIPPED_HOOKS of the mod's game hooks no longer fit it, so some things may not be read. A newer version of Hearthstone Access will fix that."
    fi
    if [ -n "${AUTO:-}" ]; then
        log "automatic update finished"
        say "Hearthstone Access is updated to $(cat "$MOD_DIR/installed-from.txt" 2>/dev/null | sed 's/^Hearthstone Access //')."
        return 0
    fi
    if [ -n "${RESTART_GAME:-}" ] && [ -z "$note" ]; then
        say "Hearthstone Access is updated to $(cat "$MOD_DIR/installed-from.txt" 2>/dev/null | sed 's/^Hearthstone Access //'). Starting Hearthstone."
        return 0
    fi
    if [ -n "${WAS_INSTALLED:-}" ]; then
        dialog "Hearthstone Access is updated: $(cat "$MOD_DIR/installed-from.txt" 2>/dev/null).$note" "OK" >/dev/null
        return 0
    fi
    dialog "Hearthstone Access is installed.$note

Turn on VoiceOver, open Battle.net and press Play. A small background helper puts the mod back each time Battle.net checks the game files, and gets it ready again when Hearthstone updates.

To update or remove the mod later, open Hearthstone Access again. A copy is in the Accessibility folder inside the Hearthstone folder in Applications." "OK" >/dev/null
}

action_install() {
    ensure_game_closed || return 0
    detect_original || return 0
    install_rewrite && finished
}

# Lets the player reword the mod's messages (phrases.js); the game can be running
action_phrases() {
    log "changing messages"
    osascript -l JavaScript "$RES/phrases.js" "$HS" "$TITLE" "$RES/phrases-catalog.json" >>"$LOG" 2>&1 ||
        problem "The message editor stopped unexpectedly."
}

action_remove() {
    local answer
    answer="$(dialog "Remove Hearthstone Access? This puts Hearthstone's original game file back, removes everything it added and turns off the background helper. Your Hearthstone Access settings are kept." "Cancel" "Remove")"
    [ "$answer" = "Remove" ] || return 0
    ensure_game_closed || return 0

    local restored=yes status
    if is_known_mod "$(md5_of "$GAME_DLL")"; then
        restored=""
        if [ -f "$BACKUP" ] && install_helper; then
            status="$(run_helper restore)"
            log "helper: ${status:-no answer}"
            [ "${status%% *}" = "restored" ] && restored=yes
        fi
    fi
    stop_helper
    # The add-ons go too (player request, 30 November 2026: an old one left in addons/ came back with the next
    # install). Moved aside like the add-on apps do, not deleted.
    local rw="$ACC/HearthstoneAccess" addon
    mkdir -p "$ACC/_to_delete"
    for addon in "$rw"/addons/*.dll "$rw/HearthstoneAccessPersonal.dll" "$ACC"/addons/*.dll; do
        [ -f "$addon" ] && mv -f "$addon" "$ACC/_to_delete/$(basename "$addon" .dll) (removed $(date +%Y%m%d-%H%M)).dll" >>"$LOG" 2>&1
    done
    # The mod's own program files, once the game no longer uses them; its settings (classic-options.txt), logs and the
    # saved original files stay
    if [ -n "$restored" ]; then
        rm -rf "$rw/addons" "$rw/HearthstoneAccess.dll" "$rw/hooks.txt" "$rw/Strings" "$rw/VERSION" "$rw/staging" \
            "$rw/hsa-patcher" "$rw/hsa-patcher-x64" "$rw/hsa-rewrite.sh" "$rw/update-report.txt"
    fi
    rm -rf "$HELPER_APP" "$MOD_DIR" "$ACC/Sounds" "$ACC/addons" "$ACC/keep-mod-installed.sh" "$STATUS" "$REQUEST" "$DISABLED" \
        "$ACC/.helper-last-warning" "$ACC/.mod-installed-stamp" "$ACC/update.sh" "$ACC/speak.sh" "$ACC/.update-repo" "$ACC/.update-announced" "$ACC/.update-last-check" "$PENDING_ADDONS" "$QUIT_REQUEST" "$STRINGS/ACCESSIBILITY.txt" "$ACC/.hsa-patcher-check"
    log "removed (original restored: ${restored:-no})"
    if [ -n "$restored" ]; then
        dialog "Hearthstone Access is removed, and Hearthstone is back to normal." "OK" >/dev/null
    else
        dialog "Hearthstone Access is turned off, but the original game file couldn't be put back. To finish, open Battle.net, select Hearthstone, open the options menu next to Play and choose Scan and Repair." "OK" >/dev/null
    fi
}

# The number in "Hearthstone Access Rewrite 1.1" (empty for build 54 and older)
# The first release was "Rewrite 1.0" before the beta numbering (0.1 and up): it counts as 0.1
rewrite_number() { echo "$1" | sed -n 's/.*Rewrite \([0-9][0-9.]*\).*/\1/p' | sed 's/^1\.0$/0.1/'; }

# version_newer A B: true when version A (such as 1.10) is newer than B (1.9)
version_newer() {
    local a="$1" b="$2" x y
    while [ -n "$a" ] || [ -n "$b" ]; do
        x="${a%%.*}"; y="${b%%.*}"
        [ "${x:-0}" -gt "${y:-0}" ] && return 0
        [ "${x:-0}" -lt "${y:-0}" ] && return 1
        [ "$a" = "${a#*.}" ] && a="" || a="${a#*.}"
        [ "$b" = "${b#*.}" ] && b="" || b="${b#*.}"
    done
    return 1
}

# True when a newer Hearthstone Access is installed than this copy of the app has (an old download opened again)
installed_is_newer() {
    local installed
    installed="$(rewrite_number "$(cat "$MOD_DIR/installed-from.txt" 2>/dev/null)")"
    [ -n "$installed" ] && version_newer "$installed" "$(rewrite_number "$REWRITE_VERSION")"
}

# True when this app's rewrite isn't the one installed, and isn't older than it
update_available() {
    [ -n "$REWRITE_VERSION" ] || return 1
    installed_is_newer && return 1
    [ "$(cat "$MOD_DIR/installed-from.txt" 2>/dev/null)" != "$INSTALLED_LABEL" ]
}

# The add-ons the older copy of the app downloaded with this version (action_online_update): put in place once the
# game is closed, just before this version's mod is prepared (so the game file gets the hooks they carry)
apply_pending_addons() {
    [ -d "$PENDING_ADDONS" ] || return 0
    if [ "$(cat "$PENDING_ADDONS/for-version" 2>/dev/null)" = "$SHORT_VERSION" ]; then
        local file target
        while IFS= read -r file; do
            target="$ACC/HearthstoneAccess/${file#"$PENDING_ADDONS/files/"}"
            [ -f "$target" ] || continue
            if cp -f "$file" "$target.new" 2>>"$LOG" && mv -f "$target.new" "$target" 2>>"$LOG"; then
                log "add-on updated: $target"
            else
                rm -f "$target.new"
                log "add-on couldn't be updated: $target"
            fi
        done < <(find "$PENDING_ADDONS/files" -type f 2>/dev/null)
    else
        log "pending add-ons are for $(cat "$PENDING_ADDONS/for-version" 2>/dev/null), not $SHORT_VERSION; left out"
    fi
    rm -rf "$PENDING_ADDONS"
}

# Downloads the newer version found by release_fetch, puts the new app in the
# Accessibility folder (the old one goes to _to_delete), then opens it to update the mod (one more dialog: done).
# "from-game": Hearthstone keeps running while it downloads, then it's quit, and the new app starts it again.
action_online_update() {
    local mode="${1:-}"
    if [ "$mode" = "from-game" ]; then
        say "Downloading Hearthstone Access $RELEASE_VERSION." &
    else
        ensure_game_closed || return 0
    fi
    local work="$ACC/.update-download" app line
    log "updating to $RELEASE_VERSION from GitHub"
    if ! app="$(release_get_app "$UPDATE_ASSET_MAIN" "local.hearthstoneaccess.macport" "$work/main")"; then
        rm -rf "$work"
        problem "Couldn't download Hearthstone Access $RELEASE_VERSION. Check your internet connection and try again, or download it from the project's release page: $RELEASE_PAGE"
        return 0
    fi
    mkdir -p "$ACC/_to_delete"
    rm -rf "$ACC/_to_delete/Hearthstone Access (before the update).app"
    [ -d "$INSTALLED_APP" ] && mv -f "$INSTALLED_APP" "$ACC/_to_delete/Hearthstone Access (before the update).app"
    if ! ditto "$app" "$INSTALLED_APP" 2>>"$LOG"; then
        rm -rf "$INSTALLED_APP" "$work" "$PENDING_ADDONS"
        mv -f "$ACC/_to_delete/Hearthstone Access (before the update).app" "$INSTALLED_APP" 2>/dev/null
        problem "Couldn't put Hearthstone Access $RELEASE_VERSION in the Hearthstone folder."
        return 0
    fi
    rm -rf "$work"
    log "new app in place; opening it to update the mod"
    if [ "$mode" = "auto" ]; then
        open -n -g "$INSTALLED_APP" --args update auto
    elif [ "$mode" = "fresh" ]; then
        open -n "$INSTALLED_APP" --args update fresh
    elif [ "$mode" = "from-game" ]; then
        if ! quit_game; then
            problem "Hearthstone didn't close, so the update isn't installed yet. Quit Hearthstone, then open the Hearthstone Access app in the Accessibility folder and choose Update."
            return 0
        fi
        open -n "$INSTALLED_APP" --args update restart
    else
        open -n "$INSTALLED_APP" --args update
    fi
}

# Closes Hearthstone: the mod closes it the game's own way when it sees QUIT_REQUEST (no permission needed to control
# another app); if it's still open after 20 seconds, it's told to stop. True once it's closed.
quit_game() {
    pgrep -f "$GAME_BINARY" >/dev/null 2>&1 || return 0
    log "asking the mod to close Hearthstone"
    say "Closing Hearthstone to install the update." &
    touch "$QUIT_REQUEST"
    local i
    for i in $(seq 1 40); do
        if ! pgrep -f "$GAME_BINARY" >/dev/null 2>&1; then
            rm -f "$QUIT_REQUEST"
            return 0
        fi
        sleep 0.5
    done
    rm -f "$QUIT_REQUEST"
    log "Hearthstone didn't close; stopping it"
    pkill -TERM -f "$GAME_BINARY" >/dev/null 2>&1
    for i in $(seq 1 30); do
        pgrep -f "$GAME_BINARY" >/dev/null 2>&1 || return 0
        sleep 0.5
    done
    return 1
}

# Starts Hearthstone again through Battle.net (its --exec="launch WTCG", what Play does), so Battle.net signs it in.
# Starting the game itself, even with Battle.net's own arguments, got as far as the login and then the fatal error
# screen ("unable to log you in through the Blizzard services"): the sign-in comes from Battle.net, not the arguments.
# If Hearthstone doesn't start, opens Battle.net and asks for Play instead.
relaunch_game() {
    local bnet=""
    for bnet in "/Applications/Battle.net.app" "$HOME/Applications/Battle.net.app"; do
        [ -x "$bnet/Contents/MacOS/Battle.net" ] && break
        bnet=""
    done
    local i started=""
    if [ -n "$bnet" ]; then
        log "starting Hearthstone through Battle.net"
        # Battle.net running: this hands the command to it. Not running: this starts it, and it launches the game once signed in.
        ( "$bnet/Contents/MacOS/Battle.net" --exec="launch WTCG" >/dev/null 2>&1 & )
        for i in $(seq 1 120); do
            if pgrep -f "$GAME_BINARY" >/dev/null 2>&1; then started=yes; break; fi
            sleep 0.5
        done
    fi
    if [ -n "$started" ]; then
        log "Hearthstone started"
        return 0
    fi
    log "Hearthstone didn't start; opening Battle.net"
    open -a "Battle.net" >/dev/null 2>&1
    say "Hearthstone Access is updated. Press Play in Battle.net to start Hearthstone."
}

# Back to the game after a check from the mod options, if it's still running
back_to_game() {
    pgrep -f "$GAME_BINARY" >/dev/null 2>&1 && open "$GAME_APP" >/dev/null 2>&1
    return 0
}

# "check-from-game": Check for a newer version in the game's mod options
action_check_from_game() {
    # Chosen twice: the second one leaves it to the first (a lock older than 15 minutes is left over from a crash)
    local lock="$ACC/.update-check-running"
    [ -d "$lock" ] && [ -n "$(find "$lock" -maxdepth 0 -mmin +15 2>/dev/null)" ] && rmdir "$lock" 2>/dev/null
    if ! mkdir "$lock" 2>/dev/null; then
        log "already checking (from the game)"
        return 0
    fi
    trap 'rmdir "$ACC/.update-check-running" 2>/dev/null' EXIT
    log "checking for a newer version (from the game)"
    local installed answer notes=""
    installed="$(cat "$MOD_DIR/installed-from.txt" 2>/dev/null | sed 's/^Hearthstone Access //')"
    # This copy of the app already has a newer version than the installed one
    if update_available; then
        answer="$(dialog "This app has $INSTALLED_LABEL, and you have ${installed:-an older version}. Update now? Hearthstone closes, the update is installed, and Hearthstone starts again." "Not Now" "Update")"
        log "chose: $answer"
        if [ "$answer" = "Update" ]; then
            if quit_game; then
                WAS_INSTALLED=yes RESTART_GAME=yes
                action_install
                relaunch_game
            else
                problem "Hearthstone didn't close, so the update isn't installed yet. Quit Hearthstone, then open the Hearthstone Access app and choose Update."
            fi
            return 0
        fi
        back_to_game
        return 0
    fi
    if ! update_checks_enabled; then
        dialog "$(update_off_reason)" "OK" >/dev/null
    elif release_fetch; then
        [ -n "$RELEASE_NOTES" ] && notes="

What's new:
$RELEASE_NOTES"
        answer="$(dialog "Hearthstone Access Rewrite $RELEASE_VERSION is available. You have ${installed:-Rewrite $SHORT_VERSION}.$notes

Update now? It downloads the update, closes Hearthstone, installs it and starts Hearthstone again. It takes a minute or two." "Not Now" "Update")"
        log "chose: $answer"
        if [ "$answer" = "Update" ]; then
            # Back to the game only if it's still open (the download failed)
            action_online_update from-game
            back_to_game
            return 0
        fi
    elif [ -n "$RELEASE_VERSION" ]; then
        dialog "You have the newest version of Hearthstone Access (${installed:-Rewrite $SHORT_VERSION})." "OK" >/dev/null
    else
        dialog "Couldn't check for a newer version. Check your internet connection and try again." "OK" >/dev/null
    fi
    back_to_game
}

# Player request (30 November 2026): new releases install themselves while Hearthstone is closed. Only when the mod
# is installed, the game is closed, and Hearthstone.app and its game file are there (not while Battle.net is
# updating or repairing it).
auto_update_ok() {
    if ! is_installed || [ -f "$DISABLED" ]; then
        log "automatic update: Hearthstone Access isn't installed or is turned off"
        return 1
    fi
    if [ ! -d "$GAME_APP" ] || [ ! -f "$GAME_DLL" ]; then
        log "automatic update: Hearthstone.app or its game file isn't there"
        return 1
    fi
    if pgrep -f "$GAME_BINARY" >/dev/null 2>&1; then
        log "automatic update: Hearthstone is running"
        return 1
    fi
    return 0
}

action_auto_update() {
    local lock="$ACC/.auto-update-running"
    [ -d "$lock" ] && [ -n "$(find "$lock" -maxdepth 0 -mmin +30 2>/dev/null)" ] && rmdir "$lock" 2>/dev/null
    mkdir "$lock" 2>/dev/null || { log "automatic update: already running"; return 0; }
    trap 'rmdir "$ACC/.auto-update-running" 2>/dev/null' EXIT
    log "automatic update: checking"
    auto_update_ok || return 0
    # Downloaded earlier, but the game was started before it could be installed
    if update_available; then
        WAS_INSTALLED=yes
        action_install
        return 0
    fi
    update_checks_enabled || return 0
    if release_fetch; then
        action_online_update auto
    fi
}

# Offers the newer version found by release_fetch. Prints the choice: Update, "More Options", or Cancel.
offer_online_update() {
    local notes=""
    [ -n "$RELEASE_NOTES" ] && notes="

What's new:
$RELEASE_NOTES"
    dialog "Hearthstone Access Rewrite $RELEASE_VERSION is available. You have $(cat "$MOD_DIR/installed-from.txt" 2>/dev/null | sed 's/^Hearthstone Access //').$notes

Download and install it now? It takes a minute. Hearthstone needs to be closed first." "More Options" "Update"
}

action_check() {
    if ! update_checks_enabled; then
        dialog "$(update_off_reason)" "OK" >/dev/null
    elif release_fetch; then
        [ "$(offer_online_update)" = "Update" ] && action_online_update
    elif [ -n "$RELEASE_VERSION" ]; then
        dialog "You have the newest version of Hearthstone Access (Rewrite $SHORT_VERSION)." "OK" >/dev/null
    else
        dialog "Couldn't check for a newer version. Check your internet connection and try again." "OK" >/dev/null
    fi
}

describe_installed() {
    local from status
    from="$(cat "$MOD_DIR/installed-from.txt" 2>/dev/null)"
    status="$(cat "$STATUS" 2>/dev/null)"
    if [ "${status%% *}" = "game-updated" ]; then
        echo "Hearthstone has been updated, and Hearthstone Access couldn't get ready for it on its own. Choose Repair Hearthstone Access."
    elif [ -n "$from" ]; then
        echo "Hearthstone Access is installed: $from."
    else
        echo "Hearthstone Access is installed."
    fi
}

main() {
    mkdir -p "$(dirname "$LOG")"
    log "---- $TITLE $APP_VERSION started from $APP"
    if [ ! -d "$GAME_APP" ]; then
        dialog "Hearthstone wasn't found in your Applications folder. Install it with Battle.net first, then open Hearthstone Access again." "OK" >/dev/null
        return 0
    fi

    # "phrases": opened from the mod options in the game, straight into the message editor, then back to the game
    if [ "${1:-}" = "phrases" ]; then
        log "chose: message editor (from the game)"
        action_phrases
        pgrep -f "$GAME_BINARY" >/dev/null 2>&1 && open "$GAME_APP" >/dev/null 2>&1
        return 0
    fi

    # "auto-update": started by the background helper while Hearthstone is closed (keep-mod-installed.sh
    # auto_update), after it found a newer release. Downloads it and installs it with no dialogs.
    if [ "${1:-}" = "auto-update" ]; then
        AUTO=yes
        action_auto_update
        return 0
    fi

    # "update": opened by an older copy of this app after it downloaded this one
    if [ "${1:-}" = "update" ]; then
        log "chose: update (after downloading this version)${2:+ ($2)}"
        WAS_INSTALLED=yes
        if [ "${2:-}" = "fresh" ]; then
            # A first install: an older download found this newer version before installing
            WAS_INSTALLED=""
            action_install
        elif [ "${2:-}" = "auto" ]; then
            AUTO=yes
            auto_update_ok && action_install
        elif [ "${2:-}" = "restart" ]; then
            # From the game's mod options: Hearthstone was closed for this and starts again afterwards
            RESTART_GAME=yes
            action_install
            relaunch_game
        else
            action_install
        fi
        return 0
    fi

    # From the game's mod options
    if [ "${1:-}" = "check-from-game" ]; then
        action_check_from_game
        return 0
    fi

    local choice
    if is_installed; then
        WAS_INSTALLED=yes
        if installed_is_newer; then
            choice="$(dialog "This copy of the Hearthstone Access app is older than the Hearthstone Access you have installed ($(cat "$MOD_DIR/installed-from.txt" 2>/dev/null)). Open the newer copy, in the Accessibility folder inside the Hearthstone folder in Applications?" "Cancel" "Open It")"
            log "older copy opened; chose: $choice"
            [ "$choice" = "Open It" ] && [ -d "$INSTALLED_APP" ] && open -n "$INSTALLED_APP"
            return 0
        fi
        if update_available; then
            choice="$(dialog "$(describe_installed)

This app has $INSTALLED_LABEL. Update now? Hearthstone needs to be closed first." "More Options" "Update")"
            case "$choice" in
                Update) choice="$ITEM_UPDATE" ;;
                "More Options") choice="" ;;
                *) log "chose: quit"; return 0 ;;
            esac
        fi
        # A newer version on the project's release page
        if [ -z "$choice" ] && ! update_available && release_fetch; then
            case "$(offer_online_update)" in
                Update) log "chose: download $RELEASE_VERSION"; action_online_update; return 0 ;;
                "More Options") ;;
                *) log "chose: quit"; return 0 ;;
            esac
        fi
        [ -n "$choice" ] ||
            choice="$(choose "$(describe_installed) What would you like to do?" "$ITEM_UPDATE" "$ITEM_CHECK" "$ITEM_PHRASES" "$ITEM_REMOVE" "$ITEM_README")"
    else
        # A first install from an older download (player request, 1 December 2026): a newer release is offered first
        if update_checks_enabled && release_fetch; then
            local notes=""
            [ -n "$RELEASE_NOTES" ] && notes="

What's new:
$RELEASE_NOTES"
            case "$(dialog "Hearthstone Access Rewrite $RELEASE_VERSION is available. This download has Rewrite $SHORT_VERSION.$notes

Download and install the newer version instead? It takes a minute. Hearthstone needs to be closed first." "Quit" "Install This Version" "Download Newer")" in
                "Download Newer") log "chose: download $RELEASE_VERSION before the first install"; action_online_update fresh; return 0 ;;
                "Install This Version") log "chose: install this older version" ;;
                *) log "chose: quit"; return 0 ;;
            esac
        fi
        choice="$(dialog "$INTRO" "Quit" "More Options" "Install")"
        case "$choice" in
            Install) choice="$ITEM_INSTALL" ;;
            "More Options") choice="$(choose "What would you like to do?" "$ITEM_INSTALL" "$ITEM_README")" ;;
        esac
    fi
    log "chose: ${choice:-quit}"

    case "$choice" in
        "$ITEM_INSTALL" | "$ITEM_UPDATE") action_install ;;
        "$ITEM_REMOVE") action_remove ;;
        "$ITEM_PHRASES") action_phrases ;;
        "$ITEM_CHECK") action_check ;;
        "$ITEM_README") open -e "$RES/README.txt" ;;
    esac
}

main "$@"
