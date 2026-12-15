#!/bin/bash
# Hearthstone Access for Mac: checks the project's GitHub releases for a newer version and downloads it.
# Sourced by the Hearthstone Access app and the background helper. Uses only what every Mac has
# (curl, JavaScript for Automation, shasum), sends nothing about the player (a plain request to GitHub's public
# release list), and downloads only from this project's own release page. Turned off by a file named
# no-update-check in /Applications/Hearthstone/Accessibility.
#
# A release is a GitHub release tagged vMAJOR.MINOR (v1.1), with the assets Hearthstone-Access-for-Mac.zip
# and SHA256SUMS.txt (shasum -a 256 lines).
#
# Needs: UPDATE_REPO ("owner/name", written when the app is built; empty turns this off), SHORT_VERSION (this
# app's version, such as 1.0), and a log function.

UPDATE_REPO="${UPDATE_REPO:-}"
UPDATE_OFF_FILE="/Applications/Hearthstone/Accessibility/no-update-check"
UPDATE_ASSET_MAIN="Hearthstone-Access-for-Mac.zip"
UPDATE_ASSET_SUMS="SHA256SUMS.txt"

# Filled by release_fetch
RELEASE_VERSION=""
RELEASE_NOTES=""
RELEASE_PAGE=""
RELEASE_ASSETS=""

update_checks_enabled() {
    [ -n "$UPDATE_REPO" ] && [ ! -e "$UPDATE_OFF_FILE" ]
}

update_off_reason() {
    if [ -z "$UPDATE_REPO" ]; then
        echo "This copy of Hearthstone Access can't check for a newer version: it was built without a release page."
    else
        echo "Checking for a newer version is turned off (the file no-update-check in the Accessibility folder)."
    fi
}

# The JavaScript (run by osascript) that reads GitHub's answer. A function, not a here-document inside "$(...)":
# macOS's own bash (3.2) misreads quotes and backticks in one of those, and then none of this file loads
release_parser_js() {
    cat <<'JS'
function run(argv) {
    var text = $.NSString.stringWithContentsOfFileEncodingError(argv[0], $.NSUTF8StringEncoding, null);
    if (!text) return "";
    var release;
    try { release = JSON.parse(ObjC.unwrap(text)); } catch (e) { return ""; }
    if (!release || release.draft || release.prerelease || typeof release.tag_name !== "string") return "";
    var m = /^v?(\d+(?:\.\d+)*)$/.exec(release.tag_name);
    if (!m) return "";
    // The first release was numbered 1.0 before the beta numbering (0.1 and up): it counts as 0.1
    var beta = function (v) { return v === "1.0" ? "0.1" : v; };
    m[1] = beta(m[1]);
    var parts = function (v) { return v.split(".").map(function (x) { return parseInt(x, 10); }); };
    var a = parts(m[1]), b = parts(beta(argv[2])), newer = false;
    for (var i = 0; i < Math.max(a.length, b.length); i++) {
        var x = a[i] || 0, y = b[i] || 0;
        if (x !== y) { newer = x > y; break; }
    }
    // Only files on this project's own release page
    var prefix = "https://github.com/" + argv[1] + "/releases/download/";
    var lines = [newer ? "newer" : "same", m[1], release.html_url || ""];
    (release.assets || []).forEach(function (asset) {
        var url = asset.browser_download_url || "";
        if (url.indexOf(prefix) === 0 && /^[A-Za-z0-9._-]+$/.test(asset.name)) lines.push("asset\t" + asset.name + "\t" + url);
    });
    // The notes, for a dialog: the "What's new" section when there is one, without Markdown marks
    var body = (release.body || "").replace(/\r/g, "");
    var section = /^#+\s*What.s new[^\n]*\n([\s\S]*?)(?=^#+\s|$(?![\s\S]))/im.exec(body);
    if (section) body = section[1];
    var notes = body.replace(/\r/g, "").replace(/^#+\s*/gm, "").replace(/\*\*|__|`/g, "")
        .replace(/\[([^\]]*)\]\([^)]*\)/g, "$1").replace(/\n{3,}/g, "\n\n").trim();
    if (notes.length > 700) notes = notes.slice(0, 700).replace(/\s+\S*$/, "") + " …";
    lines.push("notes");
    return lines.join("\n") + "\n" + notes;
}
JS
}

# release_fetch: asks GitHub for the latest release. Returns 0 when it's newer than SHORT_VERSION.
release_fetch() {
    RELEASE_VERSION="" RELEASE_NOTES="" RELEASE_PAGE="" RELEASE_ASSETS=""
    update_checks_enabled || return 1
    local json parsed
    json="$(mktemp -t hsa-release)" || return 1
    if ! curl -fsSL --max-time 6 -H "Accept: application/vnd.github+json" \
        "https://api.github.com/repos/$UPDATE_REPO/releases/latest" -o "$json" 2>/dev/null; then
        rm -f "$json"
        log "update check: couldn't reach GitHub"
        return 1
    fi
    parsed="$(release_parser_js | osascript -l JavaScript - "$json" "$UPDATE_REPO" "$SHORT_VERSION" 2>/dev/null)"
    rm -f "$json"
    [ -n "$parsed" ] || { log "update check: GitHub's answer wasn't a release"; return 1; }
    local state
    state="$(echo "$parsed" | sed -n 1p)"
    RELEASE_VERSION="$(echo "$parsed" | sed -n 2p)"
    RELEASE_PAGE="$(echo "$parsed" | sed -n 3p)"
    RELEASE_ASSETS="$(echo "$parsed" | awk '/^notes$/ { exit } /^asset\t/')"
    RELEASE_NOTES="$(echo "$parsed" | sed -n '/^notes$/,$p' | sed 1d)"
    log "update check: latest is $RELEASE_VERSION ($state), this is $SHORT_VERSION"
    [ "$state" = "newer" ]
}

release_asset_url() {
    echo "$RELEASE_ASSETS" | awk -F '\t' -v name="$1" '$2 == name { print $3; exit }'
}

# release_get_app ASSET BUNDLE_ID FOLDER: downloads ASSET from the release found by release_fetch, checks it
# against SHA256SUMS.txt, unpacks it in FOLDER and checks the app inside (its identifier and signature).
# Prints the app's path.
release_get_app() {
    local asset="$1" id="$2" folder="$3" url sums_url expected actual app
    url="$(release_asset_url "$asset")"
    sums_url="$(release_asset_url "$UPDATE_ASSET_SUMS")"
    if [ -z "$url" ] || [ -z "$sums_url" ]; then
        log "update: $asset or $UPDATE_ASSET_SUMS isn't in the release"
        return 1
    fi
    rm -rf "$folder" && mkdir -p "$folder" || return 1
    if ! curl -fsSL --max-time 30 "$sums_url" -o "$folder/sums.txt" 2>>"$LOG" ||
        ! curl -fsSL --max-time 600 "$url" -o "$folder/$asset" 2>>"$LOG"; then
        log "update: couldn't download $asset"
        return 1
    fi
    expected="$(awk -v name="$asset" '{ n = $2; sub(/^\*/, "", n) } n == name { print $1; exit }' "$folder/sums.txt")"
    actual="$(shasum -a 256 "$folder/$asset" | awk '{ print $1 }')"
    if [ -z "$expected" ] || [ "$expected" != "$actual" ]; then
        log "update: $asset doesn't match its checksum (expected ${expected:-none}, got $actual)"
        return 1
    fi
    if ! ditto -x -k "$folder/$asset" "$folder/unpacked" 2>>"$LOG"; then
        log "update: couldn't unpack $asset"
        return 1
    fi
    app="$(find "$folder/unpacked" -maxdepth 2 -name '*.app' -type d | head -1)"
    if [ -z "$app" ] || [ "$(defaults read "$app/Contents/Info" CFBundleIdentifier 2>/dev/null)" != "$id" ]; then
        log "update: $asset doesn't hold the expected app ($id)"
        return 1
    fi
    if ! codesign --verify --strict "$app" 2>>"$LOG"; then
        log "update: the app in $asset isn't intact"
        return 1
    fi
    xattr -dr com.apple.quarantine "$app" 2>/dev/null
    echo "$app"
}
