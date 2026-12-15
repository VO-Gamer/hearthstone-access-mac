#!/bin/bash
# Builds the Hearthstone Access for Mac apps (Rewrite 1.0) on a Mac. Run ../build.sh first.
#
#   make-app.sh main         Hearthstone Access: installs the mod (rewrite/dist/HearthstoneAccessRewrite)
#   make-app.sh all          the app
#   make-app.sh release      the app, then the files to upload as a GitHub release (rewrite/dist/release)
#
# Each app: the launcher stub (both Mac architectures), its scripts and payload, signed ad hoc, zipped with its read
# me into rewrite/dist/app/NAME.zip. There's one build for everyone.
# The background helper (helper.tar) is shipped unchanged in every version: macOS ties its App Management permission
# to its exact contents.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
REWRITE="$(cd "$HERE/.." && pwd)"
ROOT="$(cd "$REWRITE/.." && pwd)"
OUT="$REWRITE/dist/app"

APP_VERSION="Rewrite 0.3.8"
SHORT_VERSION="0.3.8"
BUILD_NUMBER="100"
HELPER_ID="local.hearthstoneaccess.keepmod"
PACKAGE="$REWRITE/dist/HearthstoneAccessRewrite"
MOD_VERSION="$(cat "$PACKAGE/VERSION")"
# The GitHub repository ("owner/name") the apps check for newer versions (src/update.sh); in update-repo.txt
UPDATE_REPO="${HSA_UPDATE_REPO:-}"; [ -n "$UPDATE_REPO" ] || UPDATE_REPO="$(tr -d ' \n' 2>/dev/null < "$HERE/update-repo.txt" || true)"

# new_bundle FOLDER NAME ID: an empty app with the launcher and Info.plist; prints the Resources path
new_bundle() {
    local folder="$1" name="$2" id="$3" app="$1/$2.app"
    rm -rf "$folder"
    mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
    local arch
    for arch in x86_64 arm64; do
        xcrun clang -target $arch-apple-macos11.0 -O2 -nostdinc -fno-builtin -fno-stack-protector -fno-common \
            -Wall -Wextra -Werror -c "$HERE/stub/stub.c" -o "$folder/stub-$arch.o"
        xcrun clang -target $arch-apple-macos11.0 -isysroot "$(xcrun --show-sdk-path)" -o "$folder/stub-$arch" "$folder/stub-$arch.o"
    done
    lipo -create "$folder/stub-x86_64" "$folder/stub-arm64" -output "$app/Contents/MacOS/HearthstoneAccess"
    rm -f "$folder"/stub-*
    cat > "$app/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
	<key>CFBundleDevelopmentRegion</key>
	<string>en</string>
	<key>CFBundleDisplayName</key>
	<string>$name</string>
	<key>CFBundleExecutable</key>
	<string>HearthstoneAccess</string>
	<key>CFBundleIdentifier</key>
	<string>$id</string>
	<key>CFBundleInfoDictionaryVersion</key>
	<string>6.0</string>
	<key>CFBundleName</key>
	<string>$name</string>
	<key>CFBundlePackageType</key>
	<string>APPL</string>
	<key>CFBundleShortVersionString</key>
	<string>$SHORT_VERSION</string>
	<key>CFBundleVersion</key>
	<string>$BUILD_NUMBER</string>
	<key>LSMinimumSystemVersion</key>
	<string>11.0</string>
	<key>NSHumanReadableCopyright</key>
	<string>Unofficial Mac version of Hearthstone Access. Not made or supported by Blizzard Entertainment or the Hearthstone Access team.</string>
	<key>LSUIElement</key>
	<true/>
</dict>
</plist>
EOF
    printf 'APPL????' > "$app/Contents/PkgInfo"
}

# finish_bundle FOLDER NAME ID ZIPNAME README [EXTRA_FILE...]: signs, checks and zips
finish_bundle() {
    local folder="$1" name="$2" id="$3" zipname="$4" readme="$5"
    shift 5
    local app="$folder/$name.app"
    find "$app" -type d -exec chmod 755 {} +
    xattr -cr "$app"
    codesign --force --sign - --identifier "$id" "$app"
    codesign --verify --strict "$app"
    local zipdir="$folder/zip/$zipname"
    mkdir -p "$zipdir"
    ditto "$app" "$zipdir/$name.app"
    cp "$readme" "$zipdir/README.txt"
    local extra
    for extra in "$@"; do cp "$extra" "$zipdir/"; done
    local zip="$OUT/$zipname.zip"
    rm -f "$zip"
    (cd "$folder/zip" && ditto -c -k --norsrc --noextattr --noqtn --keepParent "$zipname" "$zip")
    # No macOS metadata files (._*) in the zip
    # Read the complete stream. With pipefail, grep -q can make unzip exit
    # with SIGPIPE and turn a detected match into a successful package.
    if unzip -l "$zip" | grep -F '/._' >/dev/null; then echo "Metadata files in $zip!"; exit 1; fi
    # Nothing from this Mac's home folder (the user's name) in anything shared
    if unzip -p "$zip" | grep -aF -- "$HOME" >/dev/null; then echo "The home folder path is in $zip!"; exit 1; fi
    echo "built $zip"
}

build_main() {
    local name="Hearthstone Access" id="local.hearthstoneaccess.macport" folder="$OUT/main"
    [ -f "$PACKAGE/HearthstoneAccess.dll" ] || { echo "No package in $PACKAGE: run ../build.sh first."; exit 1; }
    # The main app carries no add-on code
    if [ -e "$PACKAGE/addons" ] || [ -e "$PACKAGE/HearthstoneAccessPersonal.dll" ]; then echo "An add-on is in the main package!"; exit 1; fi
    new_bundle "$folder" "$name" "$id"
    local res="$folder/$name.app/Contents/Resources"
    install -m 755 "$HERE/src/main/launch.sh" "$HERE/src/main/keep-mod-installed.sh" "$res/"
    install -m 644 "$HERE/src/update.sh" "$res/update.sh"
    install -m 644 "$HERE/src/speak.sh" "$res/speak.sh"
    install -m 644 "$HERE/src/main/phrases.js" "$res/phrases.js"
    install -m 644 "$HERE/helper.tar" "$res/helper.tar"
    local catalog="$PACKAGE/Strings/enUS/ACCESSIBILITY.txt"
    # With the rewrite's own messages (build.sh lists them), the Mac's: the editor lists every message the mod says
    [ -f "$PACKAGE/rewrite-messages.txt" ] || { echo "No rewrite-messages.txt in $PACKAGE: run ../build.sh again."; exit 1; }
    python3 "$HERE/make-phrases-catalog.py" "$catalog" "$res/phrases-catalog.json" "$PACKAGE/rewrite-messages.txt" mac >/dev/null
    python3 "$HERE/make-short-set.py" "$catalog" "$res/short-phrases.txt" >/dev/null
    sed -e "s|@APP_VERSION@|$APP_VERSION|; s|@REPO@|${UPDATE_REPO:-OWNER/REPOSITORY}|g" "$HERE/src/README.txt" > "$res/README.txt"
    # The player-facing changelog: changelog.md from "## Unreleased" (Rewrite 1.0) on
    python3 "$HERE/public-changelog.py" "$ROOT/changelog.md" "$APP_VERSION" "$res/changelog.txt"
    ditto "$PACKAGE" "$res/rewrite"
    chmod 755 "$res/rewrite/hsa-rewrite.sh" "$res/rewrite/hsa-patcher" "$res/rewrite/hsa-patcher-x64"
    {
        echo "# Written when the app was built"
        printf 'TITLE=%q\n' "$name"
        printf 'APP_VERSION=%q\n' "$APP_VERSION"
        printf 'SHORT_VERSION=%q\n' "$SHORT_VERSION"
        printf 'UPDATE_REPO=%q\n' "$UPDATE_REPO"
        printf 'HELPER_BUNDLE_ID=%q\n' "$HELPER_ID"
        printf 'INTRO=%q\n' "Hearthstone Access for Mac, $APP_VERSION.

This is an unofficial Mac version of Hearthstone Access, the screen reader mod for Hearthstone. It isn't made or supported by the Hearthstone Access team or by Blizzard.

Install Hearthstone Access now? Hearthstone needs to be closed first."
    } > "$res/app-info.sh"
    finish_bundle "$folder" "$name" "$id" "Hearthstone Access for Mac" "$res/README.txt" "$res/changelog.txt"
}

# The files for a GitHub release, in rewrite/dist/release: the zips under the names the updater looks for,
# SHA256SUMS.txt, the release notes (the release's description) and the repository's front page (README.md)
build_release() {
    [ -n "$UPDATE_REPO" ] || { echo "Put the GitHub repository (owner/name) in $HERE/update-repo.txt first."; exit 1; }
    local rel="$REWRITE/dist/release"
    rm -rf "$rel" && mkdir -p "$rel"
    cp "$OUT/Hearthstone Access for Mac.zip" "$rel/Hearthstone-Access-for-Mac.zip"
    # Windows (public since 30 November 2026): the zip from build-windows.sh, when it's this version. The Windows app
    # and its helper update from Hearthstone-Access-for-Windows.zip and this SHA256SUMS.txt.
    local winzip="$REWRITE/dist/windows/Hearthstone Access for Windows.zip"
    if [ -f "$winzip" ] && [ "$(unzip -p "$winzip" "Hearthstone Access for Windows/files/VERSION" 2>/dev/null | tr -d '\r\n')" = "$APP_VERSION" ]; then
        cp "$winzip" "$rel/Hearthstone-Access-for-Windows.zip"
    else
        echo "Note: no Windows zip for $APP_VERSION (run build-windows.sh first): the release is Mac only"
    fi
    (cd "$rel" && shasum -a 256 *.zip > SHA256SUMS.txt)
    sed -e "s|@APP_VERSION@|$APP_VERSION|g; s|@SHORT_VERSION@|$SHORT_VERSION|g; s|@REPO@|$UPDATE_REPO|g" \
        "$HERE/release/release-notes.md" > "$rel/release-notes.md"
    sed -e "s|@APP_VERSION@|$APP_VERSION|g; s|@SHORT_VERSION@|$SHORT_VERSION|g; s|@REPO@|$UPDATE_REPO|g" \
        "$HERE/release/README.md" > "$rel/README.md"
    if grep -rlaiF -e "$HOME" -e "$(id -un)" "$rel" >/dev/null; then echo "Something personal is in $rel!"; exit 1; fi
    echo "release files in $rel (tag: v$SHORT_VERSION)"
}

# Every script the apps run goes through macOS's own bash (3.2), which reads some things differently from a newer
# bash: check them all with it before building
for script in "$HERE"/src/*.sh "$HERE"/src/*/*.sh "$REWRITE/install/hsa-rewrite.sh"; do
    /bin/bash -n "$script" || { echo "$script doesn't load in macOS's own bash"; exit 1; }
done

case "${1:-}" in
    main) build_main ;;
    all) build_main ;;
    release) build_main; build_release ;;
    *) echo "usage: make-app.sh main | all | release"; exit 2 ;;
esac
