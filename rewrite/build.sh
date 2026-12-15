#!/bin/bash
# Builds everything and makes the package in rewrite/dist/HearthstoneAccessRewrite:
#   hsa-rewrite.sh, hsa-patcher and hsa-patcher-x64 (Apple silicon and Intel; self-contained, no .NET needed), HearthstoneAccess.dll, Strings/, VERSION
# Then runs the core tests. Usage: ./build.sh
set -euo pipefail
cd "$(dirname "$0")"
# The game's teammate viewers (TeammateViewer, a UnityEngine.Object made with "new") always look null to == and !=,
# which silently broke the Duos teammate's choices (30 November 2026). Test them with "is null" or ReferenceEquals.
if grep -rniE '[A-Za-z]*(discover|hand|minion|hero|secret|gamemodebutton|heroselect)viewer[A-Za-z]* *[!=]= *null' Mod --include='*.cs' | grep -v '^\S*: *//' | grep .; then
    echo "A teammate viewer is compared with == null or != null (always true for them): use 'is null' instead."; exit 1
fi
# The bug report (mod options, F3) opens a new issue on the project's GitHub page: the same repository as the releases
REPO="$(tr -d ' \n' < app/update-repo.txt)"
grep -q "internal const string Repository = \"$REPO\";" Mod/LogReport.cs || { echo "Mod/LogReport.cs: Repository isn't $REPO (app/update-repo.txt)"; exit 1; }
OUT=dist/HearthstoneAccessRewrite
VERSION="$(sed -n 's/.*public const string Version = "\(.*\)";.*/\1/p' Mod/Entry.cs)"
rm -rf "$OUT" && mkdir -p "$OUT/Strings"
dotnet build Mod -c Release -nologo -v q
dotnet build Patcher -c Release -nologo -v q
dotnet publish Patcher -c Release -r osx-arm64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=true -p:EnableCompressionInSingleFile=true -nologo -v q -o dist/patcher-arm64
# Intel Macs (and Apple silicon under Rosetta): hsa-rewrite.sh picks this one by uname -m
dotnet publish Patcher -c Release -r osx-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=true -p:EnableCompressionInSingleFile=true -nologo -v q -o dist/patcher-x64
cp Mod/bin/Release/net472/HearthstoneAccess.dll "$OUT/"
cp dist/patcher-arm64/hsa-patcher "$OUT/"
cp dist/patcher-x64/hsa-patcher "$OUT/hsa-patcher-x64"
cp Mod/hooks.txt "$OUT/"
# Which patcher this is, by its source code (the published program differs from build to build even with the same
# code): the installer reuses the game file it prepared before when the game, the hooks and this are unchanged
cat Patcher/*.cs Patcher/Patcher.csproj | md5 -q > "$OUT/patcher-id.txt"
cp install/hsa-rewrite.sh "$OUT/" && chmod +x "$OUT/hsa-rewrite.sh" "$OUT/hsa-patcher" "$OUT/hsa-patcher-x64"
echo "$VERSION" > "$OUT/VERSION"
# Hearthstone Access's sound cues (Battlegrounds pair and triple hovers, Duos pings), installed to Accessibility/Sounds
mkdir -p "$OUT/Sounds" && cp /Applications/Hearthstone/Accessibility/Sounds/*.wav "$OUT/Sounds/"
# The old mod's message catalog (Hearthstone Access's own text, not game code), for installs without build 54
for d in /Applications/Hearthstone/Strings/*/; do
    [ -f "$d/ACCESSIBILITY.txt" ] && mkdir -p "$OUT/Strings/$(basename "$d")" && cp "$d/ACCESSIBILITY.txt" "$OUT/Strings/$(basename "$d")/"
done
# On a Mac that never had build 54: the copy the rewrite installed
if [ ! -f "$OUT/Strings/enUS/ACCESSIBILITY.txt" ]; then
    for d in /Applications/Hearthstone/Accessibility/HearthstoneAccess/Strings/*/; do
        [ -f "$d/ACCESSIBILITY.txt" ] && mkdir -p "$OUT/Strings/$(basename "$d")" && cp "$d/ACCESSIBILITY.txt" "$OUT/Strings/$(basename "$d")/"
    done
fi
[ -f "$OUT/Strings/enUS/ACCESSIBILITY.txt" ] || { echo "Hearthstone Access's message catalog wasn't found: install Hearthstone Access for Mac first."; exit 1; }
# The rewrite's own messages (the ones that catalog doesn't have), for the apps' "Change what the mod says"; this also
# stops the build when a message can't work (two wordings, a {n} part the code doesn't fill in). Mod and Core only:
# the add-ons' names stay out of the package.
python3 -I app/make-rewrite-messages.py "$OUT/Strings/enUS/ACCESSIBILITY.txt" "$OUT/rewrite-messages.txt" Mod Core
# Every API the mod uses must exist in the game's own (trimmed) libraries
REFS="$(mktemp -d)"; cp "/Applications/Hearthstone/Accessibility/backup/Assembly-CSharp.original.dll" "$REFS/Assembly-CSharp.dll"
dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll refcheck "$OUT/HearthstoneAccess.dll" "$REFS" /Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed
# The hooks must apply to this game build and produce verifiable code with nothing missing
HSA_MANAGED=/Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll patch "$REFS/Assembly-CSharp.dll" "$REFS/patched.dll" Mod/hooks.txt
dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll ilcheck "$REFS/patched.dll" "$REFS/Assembly-CSharp.dll" /Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed
mkdir "$REFS/p" && cp "$REFS/patched.dll" "$REFS/p/Assembly-CSharp.dll"
dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll refcheck "$REFS/p/Assembly-CSharp.dll" /Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed
# Every game name the classic match code reads by reflection must exist
HSA_MANAGED=/Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll has "$REFS/Assembly-CSharp.dll" $(grep -v '^#' Mod/classic-names.txt)
rm -rf "$REFS"
dotnet build Tests -nologo -v q
dotnet Tests/bin/Debug/net8.0/Tests.dll
# The main package: no add-on code
# (no "| grep -q" in these checks: under pipefail its early exit can turn a match into a pass)
if [ -e "$OUT/addons" ] || [ -e "$OUT/HearthstoneAccessPersonal.dll" ]; then echo "An add-on is in the main package!"; exit 1; fi
if grep -q '^pa-' "$OUT/hooks.txt"; then echo "Add-on hooks (pa-*) are in the main package's hooks.txt!"; exit 1; fi
# Public-build rules: nothing from this Mac's home folder (the user's name) in any file
if grep -rqa -- "$HOME" "$OUT"; then echo "The home folder path is in the package:"; grep -rl -a "$HOME" "$OUT"; exit 1; fi
# How much of the mod still reads the screen, per area (roadmap Phase 2); never stops the build
python3 -I tools/measure.py . || echo "(the screen-read measure failed)"
echo "Package: $OUT ($VERSION)"
