#!/bin/bash
# Hearthstone Access Helper: runs the helper script kept in the same folder as this app
# (/Applications/Hearthstone/Accessibility/keep-mod-installed.sh), so the script can be updated without changing
# this app, and macOS keeps the app's permissions.
folder="$(cd "$(dirname "$0")/../../.." && pwd)"
exec /bin/bash "$folder/keep-mod-installed.sh" "$@"
