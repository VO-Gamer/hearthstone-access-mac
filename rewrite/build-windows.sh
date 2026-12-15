#!/bin/bash
# Builds the Windows package in rewrite/dist/windows/HearthstoneAccess (public since 30 November 2026: attach it to the
# Mac release, never as its own "Latest" release, since the Mac apps' updater reads the latest release). Run ./build.sh
# first: this reuses its mod DLL and checks.
#   HearthstoneAccess.dll  the same mod DLL as the Mac (it picks Windows speech and paths at runtime)
#   hsa-patcher.exe        the patcher, self-contained for Windows x64 (no .NET needed)
#   hooks.txt, Strings/, Sounds/, VERSION
# Speech DLLs come from windows/speech (the official HSA's Tolk set, git-ignored); the installer is windows/hsa-windows.ps1. The hooks are only checked against the Mac game's libraries so far: rerun the checks against the
# Windows game's Managed folder (WIN_MANAGED=<folder>) once a copy is here.
set -euo pipefail
cd "$(dirname "$0")"
SRC=dist/HearthstoneAccessRewrite
OUT=dist/windows/HearthstoneAccess
[ -f "$SRC/HearthstoneAccess.dll" ] || { echo "Run ./build.sh first"; exit 1; }
rm -rf "$OUT" && mkdir -p "$OUT"
dotnet publish Patcher -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=true -p:EnableCompressionInSingleFile=true -nologo -v q -o dist/patcher-win-x64
cp "$SRC/HearthstoneAccess.dll" "$SRC/hooks.txt" "$SRC/VERSION" "$OUT/"
cp -R "$SRC/Strings" "$SRC/Sounds" "$OUT/"
cp dist/patcher-win-x64/hsa-patcher.exe "$OUT/"
if [ -d windows/speech ]; then cp windows/speech/*.dll "$OUT/"; else echo "Note: no speech DLLs yet (windows/speech): the mod will be silent"; fi
# The message editor's catalog and the built-in Short set (the same as the Mac app's), and the release page for updates
[ -f "$SRC/rewrite-messages.txt" ] || { echo "No rewrite-messages.txt in $SRC: run ./build.sh again"; exit 1; }
python3 app/make-phrases-catalog.py "$SRC/Strings/enUS/ACCESSIBILITY.txt" "$OUT/phrases-catalog.json" "$SRC/rewrite-messages.txt" windows >/dev/null
python3 app/make-short-set.py "$SRC/Strings/enUS/ACCESSIBILITY.txt" "$OUT/short-phrases.txt" >/dev/null
tr -d '[:space:]' < app/update-repo.txt > "$OUT/update-repo.txt"
# The installer and its background helper (windows/hsa-windows.ps1), the double-click launcher and the instructions
cp windows/hsa-windows.ps1 "windows/Install Hearthstone Access.cmd" windows/README-Windows.txt "$OUT/"
# Which patcher this is, by its source code (the published program differs from build to build even with the same
# code): the installer reuses the game file it prepared before when the game, the hooks and this are unchanged
cat Patcher/*.cs Patcher/Patcher.csproj | md5 -q > "$OUT/patcher-id.txt"
# The Windows game's own libraries, when there's a copy: the same checks build.sh runs for the Mac
if [ -n "${WIN_MANAGED:-}" ]; then
    REFS="$(mktemp -d)"; cp "$WIN_MANAGED/Assembly-CSharp.dll" "$REFS/"
    dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll refcheck "$OUT/HearthstoneAccess.dll" "$REFS" "$WIN_MANAGED"
    HSA_PLATFORM=windows HSA_MANAGED="$WIN_MANAGED" dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll patch "$REFS/Assembly-CSharp.dll" "$REFS/patched.dll" Mod/hooks.txt
    dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll ilcheck "$REFS/patched.dll" "$REFS/Assembly-CSharp.dll" "$WIN_MANAGED"
    HSA_MANAGED="$WIN_MANAGED" dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll has "$REFS/Assembly-CSharp.dll" $(grep -v '^#' Mod/classic-names.txt)
    rm -rf "$REFS"
fi
# Same public-build rules as the Mac package
# (no "| grep -q" in these checks: under pipefail its early exit can turn a match into a pass)
if grep -rqa -- "$HOME" "$OUT"; then echo "The home folder path is in the package:"; grep -rl -a "$HOME" "$OUT"; exit 1; fi
# The main package must never carry the add-on
if [ -f "$OUT/HearthstoneAccessPersonal.dll" ]; then echo "The add-on is in the main Windows package!"; exit 1; fi
# The app (windows/App, .NET Framework 4.8): "Hearthstone Access.exe", the Windows version of the Mac app
dotnet build windows/App -c Release -nologo -v q
# The zip to copy to the PC or attach to the release: the app and the read me, everything else in files\
PKG="dist/windows/package/Hearthstone Access for Windows"
rm -rf dist/windows/package && mkdir -p "$PKG"
cp "windows/App/bin/Release/net48/Hearthstone Access.exe" "windows/App/bin/Release/net48/Hearthstone Access.exe.config" "$PKG/"
cp windows/README-Windows.txt "$PKG/README.txt"
cp -R "$OUT" "$PKG/files"
rm -f "$PKG/files/README-Windows.txt"
rm -f "dist/windows/Hearthstone Access for Windows.zip"
(cd dist/windows/package && zip -qr "../Hearthstone Access for Windows.zip" "Hearthstone Access for Windows")
echo "Windows package: $OUT ($(cat "$OUT/VERSION")), zip: dist/windows/Hearthstone Access for Windows.zip"
