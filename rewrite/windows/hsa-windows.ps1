# Hearthstone Access for Windows: install, status, remove, and the background helper.
#
#   hsa-windows.ps1 install       install (or update) Hearthstone Access, and start the background helper
#   hsa-windows.ps1 status        what's installed now
#   hsa-windows.ps1 remove        put the original game file back and stop the helper
#   hsa-windows.ps1 update-game   get ready for a new version of Hearthstone (the helper runs this itself)
#   hsa-windows.ps1 watch         the background helper (a scheduled task runs it as SYSTEM, from the safe copy in
#                                      ProgramData\Hearthstone Access, at startup and logon)
#   hsa-windows.ps1 say           speaks the helper's last notice (its notices task runs it in the player's session)
#   hsa-windows.ps1 add-addon     install an add-on (HearthstoneAccessPersonal.dll next to
#                                      this script) and prepare the game file again with its hooks
#   hsa-windows.ps1 remove-addon  take the add-on out again (kept in Accessibility\HearthstoneAccess\removed)
#
# The Windows version of rewrite/install/hsa-rewrite.sh and the Mac app's keep-mod-installed.sh, with the same rules:
# Hearthstone must be closed to install; the game file is only ever made from a CLEAN game file (kept by checksum in
# Accessibility\HearthstoneAccess\clean); the patched file is checked (verify, ilcheck) before it goes in; the game
# file is replaced in one step and checked again. Battle.net puts the original game file back when it checks the
# game's files, and the helper puts the mod back; when Hearthstone updates, the helper makes the mod's game file
# again from the new clean file (hooks that no longer match are left out and listed in update-report.txt).
# Works with Windows PowerShell 5.1 (Windows 10 and 11). Run through "Install Hearthstone Access.cmd", which asks for
# administrator rights (Hearthstone is in Program Files).

param(
    [Parameter(Position = 0)] [string] $Command = "status",
    [string] $GameDir = ""
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2
# No progress bars: Windows PowerShell 5.1 draws one for every download and unzip, which makes them crawl
$ProgressPreference = "SilentlyContinue"

# ---------- where things are ----------

function Find-Hearthstone {
    if ($GameDir -and (Test-Path (Join-Path $GameDir "Hearthstone_Data\Managed\Assembly-CSharp.dll"))) { return $GameDir }
    # Battle.net's uninstall entry
    $keys = @(
        "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone",
        "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone"
    )
    foreach ($k in $keys) {
        try {
            $loc = (Get-ItemProperty -Path $k -ErrorAction Stop).InstallLocation
            if ($loc -and (Test-Path (Join-Path $loc "Hearthstone_Data\Managed\Assembly-CSharp.dll"))) { return $loc.TrimEnd("\") }
        } catch { }
    }
    foreach ($d in @("${env:ProgramFiles(x86)}\Hearthstone", "$env:ProgramFiles\Hearthstone", "C:\Program Files (x86)\Hearthstone")) {
        if ($d -and (Test-Path (Join-Path $d "Hearthstone_Data\Managed\Assembly-CSharp.dll"))) { return $d }
    }
    return $null
}

$Here = Split-Path -Parent $MyInvocation.MyCommand.Path
$HS = Find-Hearthstone
if (-not $HS) {
    Write-Host "Not done: Hearthstone wasn't found. Install it with Battle.net first, or run this with -GameDir followed by the Hearthstone folder."
    exit 1
}
$Managed = Join-Path $HS "Hearthstone_Data\Managed"
$Game = Join-Path $Managed "Assembly-CSharp.dll"
$Acc = Join-Path $HS "Accessibility"
$ModDir = Join-Path $Acc "HearthstoneAccess"
$CleanDir = Join-Path $ModDir "clean"
$Stage = Join-Path $ModDir "staging"
$HelperMod = Join-Path $Acc "mod"                     # the game file the helper installs, and its checksum
$Backup = Join-Path $Acc "backup\Assembly-CSharp.original.dll"
$Disabled = Join-Path $Acc ".helper-disabled"
$Log = Join-Path $ModDir "install.log"
$HelperLog = Join-Path $ModDir "helper.log"
$TaskName = "Hearthstone Access helper"
$NoticeTask = "Hearthstone Access notices"
# A safe copy outside the game folder (11 December 2026, Windows testers): Battle.net can clear the Hearthstone folder,
# Accessibility folder and the helper's own script with it. The helper runs from here, as SYSTEM, and puts back any of
# the mod's files that go missing. Only administrators can change it (the helper runs what's in kit).
if ($env:HSA_TEST_SAFE_DIR) { $Safe = $env:HSA_TEST_SAFE_DIR }   # tests outside Windows
elseif ($env:ProgramData) { $Safe = Join-Path $env:ProgramData "Hearthstone Access" }
else { $Safe = Join-Path $Acc "safe-copy-test" }
$SafeKit = Join-Path $Safe "kit"
$SafeAcc = Join-Path $Safe "Accessibility"
$SafeStrings = Join-Path $Safe "GameStrings\enUS\ACCESSIBILITY.txt"
$KitFiles = @("hsa-windows.ps1", "hsa-patcher.exe", "patcher-id.txt", "hooks.txt", "VERSION", "update-repo.txt")
$AddOnName = "HearthstoneAccessPersonal.dll"           # an add-on; its hooks are inside it
$InstalledAddOn = Join-Path $ModDir $AddOnName
# The patcher and hook list next to this script, or the installed ones (when this runs from the add-on's folder)
function Kit-File([string] $name) {
    $p = Join-Path $Here $name
    if (Test-Path $p) { return $p }
    return (Join-Path $ModDir $name)
}
$Patcher = Kit-File "hsa-patcher.exe"
$env:HSA_PLATFORM = "windows"
$script:Skipped = 0
$script:PatchRecord = $null    # what the prepared game file was made from (Prepare-GameFile, Put-InPlace)
$env:HSA_MANAGED = $Managed

# ---------- small helpers ----------

function Write-Log([string] $file, [string] $text) {
    try {
        New-Item -ItemType Directory -Force -Path (Split-Path $file) | Out-Null
        # Past 1 MB the log becomes .1 (one previous file kept)
        if ((Test-Path $file) -and ((Get-Item $file).Length -gt 1MB)) { Move-Item -Force $file "$file.1" }
        Add-Content -Path $file -Value ("{0} {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $text) -Encoding UTF8
    } catch { }
}
function Log([string] $text) { Write-Log $Log $text }

$script:FailThrows = $false
function Fail([string] $text) {
    Log "FAILED: $text"
    # Inside a step that puts things back when it fails (add-addon): let it
    if ($script:FailThrows) { throw "Not done: $text" }
    Write-Host "Not done: $text"
    exit 1
}

function Md5([string] $file) { (Get-FileHash -Algorithm MD5 -Path $file).Hash.ToLower() }

# A checksum kept in a file ("" when there's none)
function Read-Sum([string] $file) {
    if (-not (Test-Path -LiteralPath $file)) { return "" }
    return ((Get-Content -Raw -LiteralPath $file) -replace '\s', '').ToLower()
}

# What the game file the helper installs was made from (14 December 2026, player: "the update takes a pretty long
# time"): the clean file's checksum, the inputs' (the hook list and the patcher), and how many hooks were left out.
# An update whose game, hooks and patcher are unchanged reuses that file instead of preparing it again (about 15
# seconds), and finds the clean file without reading the 23 MB game file eight times (about 18 seconds).
function Read-PatchRecord {
    $r = @{ clean = ""; inputs = ""; skipped = 0 }
    $f = Join-Path $HelperMod "patched-from.txt"
    if (-not (Test-Path -LiteralPath $f)) { return $r }
    foreach ($l in @(Get-Content -LiteralPath $f)) {
        if ($l -like "clean *") { $r.clean = $l.Substring(6).Trim() }
        elseif ($l -like "inputs *") { $r.inputs = $l.Substring(7).Trim() }
        elseif ($l -like "skipped *") { $r.skipped = [int]$l.Substring(8).Trim() }
    }
    return $r
}

# Which patcher this is: a checksum of its source code, written by the build (the program itself comes out a little
# different from every build, even with the same code); the program's own checksum when there's none
function Patcher-Id {
    $f = Kit-File "patcher-id.txt"
    $id = Read-Sum $f
    if ($id) { return "source-$id" }
    return (Md5 $Patcher)
}

# True when the game file is the one this script installed last (the helper's copy)
function Game-IsOurs {
    $sum = Read-Sum (Join-Path $HelperMod "Assembly-CSharp.dll.md5")
    return [bool]($sum -and (Test-Path -LiteralPath $Game) -and (Md5 $Game) -eq $sum)
}

# Runs the patcher; returns its output lines (and $LASTEXITCODE)
function Patcher {
    $out = @(& $Patcher @args 2>&1 | ForEach-Object { "$_" })
    return $out
}

# clean, rewrite, hsa (the official Hearthstone Access or build 54), or something else
function Kind-Of([string] $file) {
    if (-not (Test-Path $file)) { return "missing" }
    $out = @(Patcher inspect $file)
    if ($out.Count -gt 0) { return ([string]$out[0]).Trim() }
    return "unknown"
}
function Mvid-Of([string] $file) {
    foreach ($l in @(Patcher inspect $file)) { if ($l -like "mvid: *") { return $l.Substring(6).Trim() } }
    return ""
}

# HSA_TEST_IGNORE_RUNNING: tests against a fake game folder (-GameDir) while the real game may be open
function Hearthstone-Running {
    if ($GameDir -and $env:HSA_TEST_IGNORE_RUNNING) { return $false }
    return [bool](Get-Process -Name "Hearthstone" -ErrorAction SilentlyContinue)
}

function Require-Closed {
    if (Hearthstone-Running) { Fail "Hearthstone is running. Quit Hearthstone and run this again." }
}

# Right before the game file is replaced: it must still be the file this run started from (Battle.net may have updated
# or repaired it meanwhile). The player's commands also check that Hearthstone is closed; the watcher doesn't wait for
# that ($mayBeRunning): a file the game already has open can't be replaced, and the watcher just tries again.
function Require-GameFile([string] $expected, [bool] $mayBeRunning = $false) {
    if (-not $mayBeRunning) { Require-Closed }
    if (-not $expected -or -not (Test-Path -LiteralPath $Game) -or (Md5 $Game) -ne $expected) {
        Fail "the game file changed while preparing the mod. Wait for Battle.net to finish and try again."
    }
}

function Require-Kit {
    foreach ($f in @("hsa-patcher.exe", "HearthstoneAccess.dll", "hooks.txt")) {
        if (-not (Test-Path (Join-Path $Here $f))) { Fail "$f is missing next to this script ($Here)." }
    }
}

# The mod's hooks plus the installed add-on's (hsa-patcher addon-hooks reads the ones inside it)
function Write-HookList([string] $out) {
    New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null
    $lines = @(Get-Content -LiteralPath (Kit-File "hooks.txt"))
    if (Test-Path $InstalledAddOn) {
        $extra = @(Patcher addon-hooks $InstalledAddOn)
        if ($LASTEXITCODE -ne 0) { Fail "couldn't read the hooks in $AddOnName. Nothing was changed." }
        if ($extra.Count -gt 0) {
            $lines += ""
            $lines += $extra
            Log "hooks from the add-on $($AddOnName): $(@($extra | Where-Object { $_ -and -not $_.StartsWith('#') }).Count)"
        }
    }
    Set-Content -LiteralPath $out -Value $lines -Encoding UTF8
}

# Replaces a file in one step: a copy next to it, then a move over it
function Replace-File([string] $from, [string] $to, [string] $expectedGameFile = "", [bool] $mayBeRunning = $false) {
    New-Item -ItemType Directory -Force -Path (Split-Path $to) | Out-Null
    $tmp = "$to.hsa-new.$PID"
    try {
        Copy-Item -Force -LiteralPath $from -Destination $tmp
        if ($expectedGameFile) { Require-GameFile $expectedGameFile $mayBeRunning }
        if (Test-Path -LiteralPath $to) {
            [IO.File]::Replace($tmp, $to, [System.Management.Automation.Language.NullString]::Value)
        } else {
            [IO.File]::Move($tmp, $to)
        }
    } finally {
        Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
    }
}

# Says something with the Windows voice (the helper's notices; the mod itself uses the screen reader in the game). The
# helper runs as SYSTEM, which has no sound in the player's session: it leaves the text in the safe copy and starts
# the notices task, which runs "say" as whoever is logged on.
function Running-AsSystem {
    try { return [Security.Principal.WindowsIdentity]::GetCurrent().User.Value -eq "S-1-5-18" } catch { return $false }
}
function Speak([string] $text) {
    if (Running-AsSystem) {
        try {
            Set-Content -Path (Join-Path $Safe "notice.txt") -Value $text -Encoding UTF8
            Start-ScheduledTask -TaskName $NoticeTask
        } catch { }
        return
    }
    try {
        Add-Type -AssemblyName System.Speech
        $s = New-Object System.Speech.Synthesis.SpeechSynthesizer
        $s.Speak($text)
        $s.Dispose()
    } catch { }
}

# Keeps every clean game file seen, named by checksum
function Remember-Clean([string] $file) {
    $sum = Md5 $file
    New-Item -ItemType Directory -Force -Path $CleanDir | Out-Null
    $dest = Join-Path $CleanDir "$sum.dll"
    if (-not (Test-Path -LiteralPath $dest) -or (Md5 $dest) -ne $sum) {
        Replace-File $file $dest
        if ((Md5 $dest) -ne $sum) { Fail "couldn't keep a verified backup of the game file." }
        Log "saved clean game file $sum"
    }
    return $dest
}

# The clean game file for the build installed now, or $null
function Find-Clean {
    # Quick: the game file is ours, and the clean file it was made from is still kept
    if (Game-IsOurs) {
        $made = (Read-PatchRecord).clean
        if ($made) {
            foreach ($f in @($Backup, (Join-Path $CleanDir "$made.dll"))) {
                if ((Test-Path -LiteralPath $f) -and (Md5 $f) -eq $made) { return $f }
            }
        }
    }
    $kind = Kind-Of $Game
    if ($kind -eq "clean") { return (Remember-Clean $Game) }
    $candidates = @()
    if (Test-Path $Backup) { $candidates += $Backup }
    if (Test-Path $CleanDir) { $candidates += (Get-ChildItem -Path $CleanDir -Filter *.dll | ForEach-Object { $_.FullName }) }
    $found = @()
    if ($kind -eq "rewrite") {
        # A patched file keeps the identity (MVID) of the clean file it was made from
        $mvid = Mvid-Of $Game
        if (-not $mvid) { return $null }
        foreach ($f in $candidates) {
            if ((Kind-Of $f) -eq "clean" -and (Mvid-Of $f) -eq $mvid) { $found += $f }
        }
    }
    $sums = @($found | ForEach-Object { Md5 $_ } | Sort-Object -Unique)
    if ($sums.Count -eq 1) { return $found[0] }
    # Battle.net can put back the same game build packaged differently (1 December 2026, Hearthstone 37.2: two clean
    # files with one identity, which patched to the same file). The backup is the newest one seen.
    if ($sums.Count -gt 1 -and ($found -contains $Backup)) { return $Backup }
    return $null
}

# Every game method and field the mod uses must exist in this game file. Hearthstone 37.2 (1 December
# 2026) changed the card lookups the mod calls, so those calls failed and a login popup went unread; the hooks can still
# match when this fails. Writes game-check.txt (the mod reads it when the game starts and says when something is
# missing) and returns how many are missing, or -1 if the check couldn't run.
function Check-ModAgainstGame([string] $clean) {
    try {
        $refs = Join-Path $Stage "refs"
        if (Test-Path $refs) { Remove-Item -Recurse -Force $refs }
        New-Item -ItemType Directory -Force -Path $refs | Out-Null
        Copy-Item -Force $clean (Join-Path $refs "Assembly-CSharp.dll")
        $mod = Join-Path $ModDir "HearthstoneAccess.dll"
        if (-not (Test-Path $mod)) { return -1 }
        Copy-Item -Force $mod $refs
        # Only the mod's own missing names count (the first line, which the mod and the helper read). The add-on isn't
        # public and updates apart from the mod, so an out-of-date add-on is listed for the log but doesn't make the
        # mod say it doesn't match the game (14 December 2026, the player's decision).
        $ran = $false
        $modLines = @(Patcher refcheck $mod $refs $Managed)
        if ($LASTEXITCODE -eq 0 -or $LASTEXITCODE -eq 5) { $ran = $true } else { Log "couldn't check HearthstoneAccess.dll against the game" }
        $modLines | ForEach-Object { Log "  $_" }
        $addOnLines = @()
        if (Test-Path $InstalledAddOn) {
            $addOnLines = @(Patcher refcheck $InstalledAddOn $refs $Managed)
            if (-not ($LASTEXITCODE -eq 0 -or $LASTEXITCODE -eq 5)) { Log "couldn't check $AddOnName against the game" }
            $addOnLines | ForEach-Object { Log "  $_" }
        }
        Remove-Item -Recurse -Force $refs -ErrorAction SilentlyContinue
        if (-not $ran) { return -1 }
        $missingLines = @($modLines | Where-Object { $_ -like "MISSING *" })
        $addOnMissing = @($addOnLines | Where-Object { $_ -like "MISSING *" } | ForEach-Object { "add-on $_" })
        $report = @("missing $($missingLines.Count)", "mod $((Version-Label) -replace '^Hearthstone Access ', '')") + $missingLines + $addOnMissing
        Set-Content -Path (Join-Path $ModDir "game-check.txt") -Value $report -Encoding UTF8
        $extra = if ($addOnMissing.Count -gt 0) { " (and $($addOnMissing.Count) in the add-on, not counted)" } else { "" }
        Log "checked the mod against the game: $($missingLines.Count) missing$extra"
        return $missingLines.Count
    } catch {
        Log "checking the mod against the game failed: $($_.Exception.Message)"
        return -1
    }
}

function Version-Label {
    $v = "rewrite"
    $vf = Join-Path $Here "VERSION"
    if (Test-Path $vf) { $v = (Get-Content -Raw $vf).Trim() }
    return "Hearthstone Access $v"
}

# Patches the clean file into the staging folder and checks the result. $skipUnmatched: leave out hooks that no longer
# match (after a Hearthstone update) instead of failing.
function Prepare-GameFile([string] $clean, [bool] $skipUnmatched) {
    New-Item -ItemType Directory -Force -Path $Stage | Out-Null
    $staged = Join-Path $Stage "Assembly-CSharp.dll"
    if (Test-Path $staged) { Remove-Item -Force $staged }
    if ($skipUnmatched) { $env:HSA_SKIP_UNMATCHED = "1" } else { Remove-Item Env:HSA_SKIP_UNMATCHED -ErrorAction SilentlyContinue }
    $hookList = Join-Path $Stage "hooks-all.txt"
    Write-HookList $hookList
    $cleanSum = Md5 $clean
    $inputs = "$(Md5 $hookList) $(Patcher-Id)"
    $record = Read-PatchRecord
    $ready = Join-Path $HelperMod "Assembly-CSharp.dll"
    $readySum = Read-Sum (Join-Path $HelperMod "Assembly-CSharp.dll.md5")
    if ($record.clean -eq $cleanSum -and $record.inputs -eq $inputs -and $readySum -and (Test-Path -LiteralPath $ready)) {
        Copy-Item -Force -LiteralPath $ready -Destination $staged
        if ((Md5 $staged) -eq $readySum) {
            Remove-Item Env:HSA_SKIP_UNMATCHED -ErrorAction SilentlyContinue
            Log "  the game file prepared before is reused: same game, hooks and patcher ($readySum)"
            $script:Skipped = $record.skipped
            $script:PatchRecord = @("clean $cleanSum", "inputs $inputs", "skipped $($record.skipped)")
            return $staged
        }
        Remove-Item -Force $staged -ErrorAction SilentlyContinue
    }
    $out = @(Patcher patch $clean $staged $hookList)
    $code = $LASTEXITCODE
    Remove-Item Env:HSA_SKIP_UNMATCHED -ErrorAction SilentlyContinue
    $out | ForEach-Object { Log "  $_" }
    if ($code -ne 0 -and -not $skipUnmatched) {
        # A newer Hearthstone than this package was made for: leave out what no longer matches rather than not installing
        return (Prepare-GameFile $clean $true)
    }
    if ($code -ne 0) { Fail "the game file couldn't be prepared (see $Log). Nothing was changed." }
    $v = @(Patcher verify $staged)
    $v | ForEach-Object { Log "  $_" }
    if ($LASTEXITCODE -ne 0) { Fail "the prepared game file didn't pass its check. Nothing was changed." }
    $c = @(Patcher ilcheck $staged $clean $Managed)
    $c | ForEach-Object { Log "  $_" }
    if ($LASTEXITCODE -ne 0) { Fail "the prepared game file failed the code check (see $Log). Nothing was changed." }
    $script:Skipped = @($out | Where-Object { $_ -like "skipped: *" }).Count
    $script:PatchRecord = @("clean $cleanSum", "inputs $inputs", "skipped $($script:Skipped)")
    return $staged
}

# Puts the game file where the helper installs from, and into the game
function Put-InPlace([string] $file, [string] $label, [string] $expected) {
    Require-GameFile $expected
    $sum = Md5 $file
    $record = Join-Path $HelperMod "patched-from.txt"
    Remove-Item -Force -LiteralPath $record -ErrorAction SilentlyContinue
    Replace-File $file (Join-Path $HelperMod "Assembly-CSharp.dll")
    Set-Content -Path (Join-Path $HelperMod "installed-from.txt") -Value $label -Encoding UTF8
    Set-Content -Path (Join-Path $HelperMod "Assembly-CSharp.dll.md5") -Value $sum -Encoding ASCII
    if ($script:PatchRecord) { Set-Content -Path $record -Value $script:PatchRecord -Encoding ASCII }
    Replace-File $file $Game $expected
    if ((Md5 $Game) -ne $sum) { Fail "the game file didn't come out right; run this again." }
    Log "installed $label ($sum)"
}

# What update-game and the helper need, kept next to the mod: this script, the patcher, the hook list, the version
function Keep-Kit {
    Keep-SafeKit
    if ((Resolve-Path $Here).Path -eq (Resolve-Path $ModDir -ErrorAction SilentlyContinue).Path) { return }
    foreach ($f in $KitFiles) {
        $p = Join-Path $Here $f
        if (Test-Path $p) { Replace-File $p (Join-Path $ModDir $f) }
    }
    Keep-App
}

# ---------- the safe copy (outside the game folder) ----------

# Only SYSTEM and administrators may change it; everyone may read it
function Lock-Safe {
    New-Item -ItemType Directory -Force -Path $Safe | Out-Null
    if (-not (Get-Command icacls.exe -ErrorAction SilentlyContinue)) { return }
    # Owned by Administrators: a folder someone made here first would otherwise stay theirs to change
    $null = & icacls.exe $Safe /setowner "*S-1-5-32-544" /T /C 2>&1
    $null = & icacls.exe $Safe /inheritance:r /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-32-545:(OI)(CI)RX" 2>&1
    if ($LASTEXITCODE -ne 0) { Log "couldn't lock the safe copy's folder (icacls exit $LASTEXITCODE)" }
}

# The helper's script and the patcher, from the package being installed (never from the game folder: the helper runs
# them as SYSTEM)
function Keep-SafeKit {
    if ((Test-Path $SafeKit) -and (Resolve-Path $Here).Path -eq (Resolve-Path $SafeKit).Path) { return }
    Lock-Safe
    New-Item -ItemType Directory -Force -Path $SafeKit | Out-Null
    foreach ($f in $KitFiles) {
        $p = Kit-File $f
        if (Test-Path $p) { Replace-File $p (Join-Path $SafeKit $f) }
    }
}

# Parts of the Accessibility folder that aren't kept: logs, work folders, old copies, the kit (kept from the package)
function Skip-InSafe([string] $rel) {
    $parts = @($rel -split '[\\/]')
    foreach ($p in $parts) {
        if (@("staging", ".update-download", "_to_delete", "removed", "Hearthstone Access app.hsa-new") -contains $p) { return $true }
    }
    $name = $parts[-1]
    if ($name -like "*.log" -or $name -like "*.log.*" -or $name -like "*.hsa-new*" -or @(".updating", ".helper-disabled") -contains $name) { return $true }
    if ($parts.Count -eq 2 -and $parts[0] -eq "HearthstoneAccess" -and $KitFiles -contains $name) { return $true }
    return $false
}

function Rel-Path([string] $root, [string] $full) { return $full.Substring($root.Length).TrimStart([char[]]@([char]92, [char]47)) }

# Makes the safe copy match the Accessibility folder (only while the mod is all there)
function Mod-Complete {
    return (Test-Path (Join-Path $ModDir "HearthstoneAccess.dll")) -and (Test-Path (Join-Path $HelperMod "Assembly-CSharp.dll"))
}
function Sync-Safe {
    try {
        if (-not (Mod-Complete) -or -not (Test-Path $Safe)) { return }
        $root = (Resolve-Path $Acc).Path
        New-Item -ItemType Directory -Force -Path $SafeAcc | Out-Null
        $safeRoot = (Resolve-Path $SafeAcc).Path
        $keep = @{}
        foreach ($f in @(Get-ChildItem -LiteralPath $root -Recurse -File -Force)) {
            $rel = Rel-Path $root $f.FullName
            if (Skip-InSafe $rel) { continue }
            $keep[$rel.ToLowerInvariant()] = $true
            $to = Join-Path $safeRoot $rel
            $t = Get-Item -LiteralPath $to -Force -ErrorAction SilentlyContinue
            if ($t -and $t.Length -eq $f.Length -and $t.LastWriteTimeUtc -eq $f.LastWriteTimeUtc) { continue }
            New-Item -ItemType Directory -Force -Path (Split-Path $to) | Out-Null
            Copy-Item -Force -LiteralPath $f.FullName -Destination $to
            (Get-Item -LiteralPath $to -Force).LastWriteTimeUtc = $f.LastWriteTimeUtc
        }
        # Gone from the Accessibility folder (an add-on taken out, an old clean file): gone from the copy too
        foreach ($f in @(Get-ChildItem -LiteralPath $safeRoot -Recurse -File -Force)) {
            if (-not $keep.ContainsKey((Rel-Path $safeRoot $f.FullName).ToLowerInvariant())) { Remove-Item -Force -LiteralPath $f.FullName }
        }
        $theirs = Join-Path $HS "Strings\enUS\ACCESSIBILITY.txt"
        if (Test-Path $theirs) {
            New-Item -ItemType Directory -Force -Path (Split-Path $SafeStrings) | Out-Null
            Copy-Item -Force -LiteralPath $theirs -Destination $SafeStrings
        }
    } catch {
        Log "couldn't update the safe copy: $($_.Exception.Message)"
    }
}

# Puts back every kept file that's missing (never overwrites one that's there); returns how many
function Restore-FromSafe {
    $n = 0
    if (Test-Path $SafeAcc) {
        $safeRoot = (Resolve-Path $SafeAcc).Path
        foreach ($f in @(Get-ChildItem -LiteralPath $safeRoot -Recurse -File -Force)) {
            $to = Join-Path $Acc (Rel-Path $safeRoot $f.FullName)
            if (Test-Path -LiteralPath $to) { continue }
            New-Item -ItemType Directory -Force -Path (Split-Path $to) | Out-Null
            Copy-Item -Force -LiteralPath $f.FullName -Destination $to
            $n++
        }
    }
    foreach ($name in $KitFiles) {
        $from = Join-Path $SafeKit $name
        $to = Join-Path $ModDir $name
        if ((Test-Path $from) -and -not (Test-Path $to)) {
            New-Item -ItemType Directory -Force -Path $ModDir | Out-Null
            Copy-Item -Force -LiteralPath $from -Destination $to
            $n++
        }
    }
    $theirs = Join-Path $HS "Strings\enUS\ACCESSIBILITY.txt"
    if ((Test-Path $SafeStrings) -and (Test-Path (Split-Path $theirs)) -and -not (Test-Path $theirs)) {
        Copy-Item -Force -LiteralPath $SafeStrings -Destination $theirs
        $n++
    }
    return $n
}

# The app (Hearthstone Access.exe, next to the files folder this script is in) is kept in the Accessibility folder,
# with its files: the mod options in the game open it from there (message editor, update check), and Repair works
# from it. The copy it replaces goes to _to_delete.
$InstalledApp = Join-Path $Acc "Hearthstone Access app"
function Keep-App {
    $package = Split-Path -Parent $Here
    if ((Split-Path -Leaf $Here) -ne "files" -or -not (Test-Path (Join-Path $package "Hearthstone Access.exe"))) { return }
    $from = (Resolve-Path $package).Path
    if ((Test-Path $InstalledApp) -and ((Resolve-Path $InstalledApp).Path -eq $from)) { return }
    try {
        $tmp = "$InstalledApp.hsa-new"
        if (Test-Path $tmp) { Remove-Item -Recurse -Force $tmp }
        Copy-Item -Recurse -Force -LiteralPath $from -Destination $tmp
        if (Test-Path $InstalledApp) {
            $old = Join-Path $Acc "_to_delete\Hearthstone Access app (before $(Get-Date -Format 'yyyyMMdd-HHmmss'))"
            New-Item -ItemType Directory -Force -Path (Split-Path $old) | Out-Null
            Move-Item -Force -LiteralPath $InstalledApp -Destination $old
        }
        Move-Item -Force -LiteralPath $tmp -Destination $InstalledApp
        Log "app kept in $InstalledApp"
    } catch {
        Log "couldn't keep the app in the Accessibility folder: $($_.Exception.Message)"
    }
}

# The scheduled task that runs the helper. As SYSTEM since 11 December 2026 (Windows testers): it ran as the account
# that installed it, which on a standard account (or when another account gave the administrator password) had no
# right to change the game file, or only ran when that other account logged on. It starts with Windows and at every
# logon, and is started again if it stops. It runs the script in the safe copy, which Battle.net can't remove.
function Account-Name([string] $sid) {
    return (New-Object Security.Principal.SecurityIdentifier $sid).Translate([Security.Principal.NTAccount]).Value
}
function Register-Helper {
    if (-not (Get-Command Register-ScheduledTask -ErrorAction SilentlyContinue)) {
        Log "no scheduled tasks here (a test outside Windows): helper not registered"
        return
    }
    $script = Join-Path $SafeKit "hsa-windows.ps1"
    if (-not (Test-Path $script)) { $script = Join-Path $ModDir "hsa-windows.ps1" }
    $arg = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$script`" watch -GameDir `"$HS`""
    $action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument $arg
    $triggers = @((New-ScheduledTaskTrigger -AtStartup), (New-ScheduledTaskTrigger -AtLogOn))
    $principal = New-ScheduledTaskPrincipal -UserId (Account-Name "S-1-5-18") -LogonType ServiceAccount -RunLevel Highest
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew -RestartCount 999 -RestartInterval (New-TimeSpan -Minutes 1)
    # The helper from before (as the player's account) is stopped first, so two don't run at once
    try { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue } catch { }
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $triggers -Principal $principal -Settings $settings -Force | Out-Null
    # The helper's spoken notices, in the session of whoever is logged on (any account in Users)
    try {
        $sayArg = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$script`" say -GameDir `"$HS`""
        $sayAction = New-ScheduledTaskAction -Execute "powershell.exe" -Argument $sayArg
        $sayPrincipal = New-ScheduledTaskPrincipal -GroupId (Account-Name "S-1-5-32-545") -RunLevel Limited
        $saySettings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 2) -MultipleInstances IgnoreNew
        Register-ScheduledTask -TaskName $NoticeTask -Action $sayAction -Principal $sayPrincipal -Settings $saySettings -Force | Out-Null
    } catch {
        Log "couldn't set up the helper's spoken notices: $($_.Exception.Message)"
    }
    # An automatic update run by the helper itself: restarting the task would stop the update half way. The new
    # script is used from the next logon.
    if ($env:HSA_NO_HELPER_RESTART) { return }
    # Running now: restart it so it uses this version of the script
    try { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue } catch { }
    Start-ScheduledTask -TaskName $TaskName
    Log "helper registered and started"
}

# ---------- commands ----------

function Cmd-Install {
    Require-Kit
    Require-Closed
    $expected = Md5 $Game
    $kind = if (Game-IsOurs) { "rewrite" } else { Kind-Of $Game }
    if ($kind -eq "hsa") {
        Fail "Hearthstone has another version of Hearthstone Access in it (such as the official one). In Battle.net, select Hearthstone, open the options menu next to Play, choose Scan and Repair and wait for it to finish. Then run this again."
    }
    $clean = Find-Clean
    if (-not $clean) {
        Fail "couldn't find the original game file for this version of Hearthstone. In Battle.net, select Hearthstone, open the options menu next to Play, choose Scan and Repair, then run this again."
    }
    Log "using clean game file $(Md5 $clean)"
    $staged = Prepare-GameFile $clean $false
    Require-GameFile $expected
    $cleanSum = Md5 $clean
    if ($clean -ne $Backup) {
        if ((Test-Path -LiteralPath $Backup) -and (Kind-Of $Backup) -eq "clean") { $null = Remember-Clean $Backup }
        Replace-File $clean $Backup
    }
    Set-Content -Path "$Backup.md5" -Value $cleanSum -Encoding ASCII

    # The mod's files: the mod, its speech (Tolk and its helpers, loaded from this folder), strings and sounds
    New-Item -ItemType Directory -Force -Path $ModDir | Out-Null
    Replace-File (Join-Path $Here "HearthstoneAccess.dll") (Join-Path $ModDir "HearthstoneAccess.dll")
    foreach ($f in @("Tolk.dll", "nvdaControllerClient64.dll", "SAAPI64.dll")) {
        $p = Join-Path $Here $f
        if (Test-Path $p) { Replace-File $p (Join-Path $ModDir $f) }
    }
    $strings = Join-Path $Here "Strings"
    if (Test-Path $strings) {
        New-Item -ItemType Directory -Force -Path (Join-Path $ModDir "Strings") | Out-Null
        Copy-Item -Recurse -Force -Path (Join-Path $strings "*") -Destination (Join-Path $ModDir "Strings")
        # The game's own Strings folder is read first: put the mod's messages there too (an older copy is kept)
        $mine = Join-Path $strings "enUS\ACCESSIBILITY.txt"
        $theirs = Join-Path $HS "Strings\enUS\ACCESSIBILITY.txt"
        if ((Test-Path $mine) -and (Test-Path (Split-Path $theirs))) {
            if ((Test-Path $theirs) -and -not (Test-Path "$theirs.before-hearthstone-access")) { Copy-Item -Force $theirs "$theirs.before-hearthstone-access" }
            Replace-File $mine $theirs
        }
    }
    $sounds = Join-Path $Here "Sounds"
    if (Test-Path $sounds) {
        New-Item -ItemType Directory -Force -Path (Join-Path $Acc "Sounds") | Out-Null
        Copy-Item -Force -Path (Join-Path $sounds "*.wav") -Destination (Join-Path $Acc "Sounds")
    }
    Put-InPlace $staged (Version-Label) $expected
    if (Test-Path $Disabled) { Remove-Item -Force $Disabled }
    Keep-Kit
    Sync-Safe
    Register-Helper
    $null = Check-ModAgainstGame $clean
    if ($script:Skipped -gt 0) {
        Write-Host "Done: Hearthstone Access is installed, but $($script:Skipped) of its game hooks don't match this version of Hearthstone, so some things may not be read. Start Hearthstone from Battle.net as usual."
    } else {
        Write-Host "Done: Hearthstone Access is installed. Start Hearthstone from Battle.net as usual. A background helper keeps it installed when Battle.net checks the game files or updates Hearthstone."
    }
}

function Cmd-UpdateGame {
    Require-Closed
    $expected = Md5 $Game
    if ((Kind-Of $Game) -ne "clean") { Fail "the game file isn't a clean Hearthstone file." }
    $lock = Join-Path $ModDir ".updating"
    if ((Test-Path $lock) -and ((Get-Item $lock).LastWriteTime -lt (Get-Date).AddMinutes(-10))) { Remove-Item -Force $lock; Log "removed a stale update lock" }
    if (Test-Path $lock) { Fail "another update is running." }
    New-Item -ItemType File -Force -Path $lock | Out-Null
    try {
        $clean = Remember-Clean $Game
        $sum = Md5 $clean
        if ($sum -ne $expected) { Fail "the game file changed before it could be backed up." }
        Log "Hearthstone was updated: new clean game file $sum"
        $staged = Prepare-GameFile $clean $true
        Require-GameFile $expected
        if ((Test-Path -LiteralPath $Backup) -and (Kind-Of $Backup) -eq "clean") { $null = Remember-Clean $Backup }
        Replace-File $clean $Backup
        Set-Content -Path "$Backup.md5" -Value $sum -Encoding ASCII
        Put-InPlace $staged (Version-Label) $expected
        $report = @("$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') game file $sum", "Hooks left out because they no longer match the game: $($script:Skipped)")
        Set-Content -Path (Join-Path $ModDir "update-report.txt") -Value $report -Encoding UTF8
        $missing = Check-ModAgainstGame $clean
        Sync-Safe
        if ($missing -gt 0) {
            # The helper checks for a newer Hearthstone Access straight away when it sees this
            Speak "Hearthstone was updated, and parts of Hearthstone Access don't match it yet, so some things may not work until Hearthstone Access is updated. If the game is already open, restart it."
        } elseif ($script:Skipped -gt 0) {
            Speak "Hearthstone Access is ready for the new version of Hearthstone, but $($script:Skipped) of its game hooks no longer match, so some things may not be read."
        } else {
            Speak "Hearthstone Access is ready for the new version of Hearthstone. If the game is already open, restart it."
        }
    } finally {
        Remove-Item -Force $lock -ErrorAction SilentlyContinue
    }
}

function Cmd-Status {
    Write-Host "Hearthstone folder: $HS"
    switch (Kind-Of $Game) {
        "clean" { Write-Host "The game file is the original (no mod)." }
        "rewrite" { Write-Host "Hearthstone Access is installed in the game." }
        "hsa" { Write-Host "Another version of Hearthstone Access (such as the official one) is in the game." }
        default { Write-Host "The game file isn't one this script knows: Hearthstone was probably updated." }
    }
    $from = Join-Path $HelperMod "installed-from.txt"
    if (Test-Path $from) { Write-Host "Helper installs: $((Get-Content -Raw $from).Trim())" }
    $task = $null
    if (Get-Command Get-ScheduledTask -ErrorAction SilentlyContinue) { $task = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue }
    if ($task) { Write-Host "Background helper: $($task.State) (runs as $($task.Principal.UserId))" } else { Write-Host "Background helper: not set up" }
    if (Test-Path (Join-Path $SafeKit "hsa-windows.ps1")) { Write-Host "Safe copy: $Safe" } else { Write-Host "Safe copy: none yet (install again to make one)" }
    if (Test-Path $Disabled) { Write-Host "The helper is paused (remove was run)." }
    if (Test-Path $InstalledAddOn) { Write-Host "Add-on: installed" }
    $report = Join-Path $ModDir "update-report.txt"
    if (Test-Path $report) { Write-Host "Last automatic update: $((Get-Content $report) -join ' ')" }
}

function Cmd-Remove {
    Require-Closed
    $expected = Md5 $Game
    $clean = Find-Clean
    if (-not $clean) { Fail "couldn't find the original game file for this Hearthstone build. In Battle.net, use Scan and Repair instead." }
    Require-GameFile $expected
    New-Item -ItemType File -Force -Path $Disabled | Out-Null
    try { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue } catch { }
    try { Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue } catch { }
    try { Unregister-ScheduledTask -TaskName $NoticeTask -Confirm:$false -ErrorAction SilentlyContinue } catch { }
    Replace-File $clean $Game $expected
    # The safe copy would put the mod's files back if anything ran the helper again
    if (Test-Path $Safe) { Remove-Item -Recurse -Force -LiteralPath $Safe -ErrorAction SilentlyContinue }
    if ((Kind-Of $Game) -ne "clean") { Fail "the game file didn't come out right." }
    # The add-ons go too (30 November 2026: an add-on left behind comes back with the next install). Moved aside.
    if (Test-Path $InstalledAddOn) {
        $removed = Join-Path $ModDir "removed"
        New-Item -ItemType Directory -Force -Path $removed | Out-Null
        Move-Item -Force -LiteralPath $InstalledAddOn -Destination (Join-Path $removed $AddOnName)
        Log "Add-on removed with the mod"
    }
    Log "original game file put back; helper removed"
    Write-Host "Done: the original game file is back, the add-ons and the background helper are removed. Run install to use Hearthstone Access again."
}

# The background helper: every couple of seconds, if the game file changed, put the mod back (Battle.net restored the
# original) or get ready for a new Hearthstone (an unknown clean file). It never touches a file it doesn't recognise.
function Cmd-Watch {
    Write-Log $HelperLog "helper started ($HS)"
    $lastStamp = ""
    $lastNote = ""
    $lastUpdateSum = ""
    $lastUpdateAt = [DateTime]::MinValue
    # Windows PowerShell, for running update-game (pwsh when testing outside Windows)
    $shell = "pwsh"
    if ($env:SystemRoot) {
        $winShell = Join-Path $env:SystemRoot "System32\WindowsPowerShell\v1.0\powershell.exe"
        if (Test-Path $winShell) { $shell = $winShell }
    }
    if ($env:HSA_TEST_SHELL) { $shell = $env:HSA_TEST_SHELL }   # tests outside Windows
    $nextUpdateCheck = (Get-Date).AddMinutes(2)
    $nextSync = Get-Date
    $nextRestore = Get-Date
    while ($true) {
        Start-Sleep -Seconds 2
        try {
            if (Test-Path $Disabled) { continue }
            # The mod's files gone from the game folder (Battle.net cleared it): put them back from the safe copy,
            # before looking at the game file (its checksums are among them). Not when Hearthstone itself is gone.
            if ((Test-Path $Game) -and -not (Mod-Complete) -and (Test-Path $SafeAcc) -and (Get-Date) -ge $nextRestore) {
                $nextRestore = (Get-Date).AddSeconds(30)   # only every 30 s if nothing could be put back
                $n = Restore-FromSafe
                if ($n -gt 0) {
                    $nextRestore = Get-Date
                    Write-Log $HelperLog "put back $n of the mod's files that were missing from the Hearthstone folder"
                    $lastStamp = ""
                    if (Test-Path $Disabled) { continue }
                }
            }
            if ((Get-Date) -ge $nextSync) {
                $nextSync = (Get-Date).AddMinutes(10)
                Sync-Safe
            }
            if ((Get-Date) -ge $nextUpdateCheck) {
                $nextUpdateCheck = (Get-Date).AddHours(6)
                Auto-Update $shell
            }
            if (-not (Test-Path $Game)) { continue }
            $item = Get-Item -LiteralPath $Game
            $stamp = "$($item.Length)|$($item.LastWriteTimeUtc.Ticks)"
            if ($stamp -eq $lastStamp) { continue }
            $current = Md5 $Game
            $modFile = Join-Path $HelperMod "Assembly-CSharp.dll"
            $modSum = ""
            $sumFile = Join-Path $HelperMod "Assembly-CSharp.dll.md5"
            if (Test-Path $sumFile) { $modSum = (Get-Content -Raw $sumFile).Trim() }
            $origSum = ""
            if (Test-Path "$Backup.md5") { $origSum = (Get-Content -Raw "$Backup.md5").Trim() }
            if ($current -eq $modSum) { $lastStamp = $stamp; continue }
            if ($current -eq $origSum -and (Test-Path $modFile)) {
                try {
                    # Not waiting for Hearthstone to close (5 December 2026 review): the mod has to be back before a
                    # starting game loads the file. Nothing is replaced if the file changed meanwhile (an update).
                    $script:FailThrows = $true
                    Replace-File $modFile $Game $current $true
                    if ((Md5 $Game) -eq $modSum) { Write-Log $HelperLog "mod installed (replaced the original game file)" }
                    $lastStamp = ""   # check the result next time round
                } catch {
                    # Hearthstone already running with the original file (it keeps the file open): try again later
                    $note = "couldn't replace the game file yet: $($_.Exception.Message)"
                    if ($note -ne $lastNote) { Write-Log $HelperLog $note; $lastNote = $note }
                } finally {
                    $script:FailThrows = $false
                }
                continue
            }
            $kind = Kind-Of $Game
            if ($kind -eq "clean") {
                if (Hearthstone-Running) { continue }   # wait: Battle.net may still be updating, or the game holds the file
                # The same file again after a failed try: wait 10 minutes (not every 2 seconds)
                if ($current -eq $lastUpdateSum -and (Get-Date) -lt $lastUpdateAt.AddMinutes(10)) { continue }
                $lastUpdateSum = $current
                $lastUpdateAt = Get-Date
                Write-Log $HelperLog "new clean game file $($current): getting ready for the new version of Hearthstone"
                & $shell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File (Kit-File "hsa-windows.ps1") update-game -GameDir $HS *>> $HelperLog
                Write-Log $HelperLog "update-game finished (exit $LASTEXITCODE)"
                # Parts of the mod don't match the new game: look for a newer Hearthstone Access now, not in 6 hours
                $check = Join-Path $ModDir "game-check.txt"
                if ((Test-Path $check) -and ((Get-Content -TotalCount 1 $check) -match '^missing [1-9]')) {
                    Write-Log $HelperLog "parts of the mod don't match the new game; checking for a newer version next"
                    $nextUpdateCheck = Get-Date
                }
                $lastStamp = ""
                continue
            }
            $note = "the game file ($current, $kind) isn't one this helper installs; leaving it alone"
            if ($note -ne $lastNote) { Write-Log $HelperLog $note; $lastNote = $note }
            $lastStamp = $stamp
        } catch {
            Write-Log $HelperLog "helper error: $($_.Exception.Message)"
        }
    }
}

# ---------- updates of Hearthstone Access itself ----------

# The same release page and files as the Mac (update-repo.txt: "owner/name"): Hearthstone-Access-for-Windows.zip and
# SHA256SUMS.txt in the latest release. A file named no-update-check in the Accessibility folder turns checks off,
# no-auto-update only the automatic install.
function Update-Repo {
    if (Test-Path (Join-Path $Acc "no-update-check")) { return $null }
    $f = Join-Path $ModDir "update-repo.txt"
    if (-not (Test-Path $f)) { return $null }
    $repo = (Get-Content -Raw $f).Trim()
    if ($repo -notmatch '^[A-Za-z0-9._-]+/[A-Za-z0-9._-]+$') { return $null }
    return $repo
}

function Version-Number([string] $label) {
    $m = [regex]::Match($label, '(\d+(\.\d+)+)')
    if (-not $m.Success) { return $null }
    $v = $m.Groups[1].Value
    if ($v -eq "1.0") { $v = "0.1" }   # the first release was numbered 1.0 before the beta numbering
    try { return [version]$v } catch { return $null }
}

# The background helper, every 6 hours while Hearthstone is closed: installs a newer release with no questions, then
# says so with the Windows voice
function Auto-Update([string] $shell) {
    try {
        if (Test-Path (Join-Path $Acc "no-auto-update")) { return }
        $repo = Update-Repo
        if (-not $repo) { return }
        if (Hearthstone-Running) { return }
        if ((Kind-Of $Game) -ne "rewrite") { return }
        $have = Version-Number (Version-Label-Installed)
        if (-not $have) { return }
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        $release = Invoke-RestMethod -UseBasicParsing -TimeoutSec 20 -Headers @{ "Accept" = "application/vnd.github+json"; "User-Agent" = "HearthstoneAccess" } "https://api.github.com/repos/$repo/releases/latest"
        if ($release.draft -or $release.prerelease) { return }
        $latest = Version-Number ([string]$release.tag_name)
        if (-not $latest -or $latest -le $have) { return }
        $prefix = "https://github.com/$repo/releases/download/"
        $zipUrl = $null; $sumsUrl = $null
        foreach ($a in $release.assets) {
            $url = [string]$a.browser_download_url
            if (-not $url.StartsWith($prefix)) { continue }
            if ($a.name -eq "Hearthstone-Access-for-Windows.zip") { $zipUrl = $url }
            if ($a.name -eq "SHA256SUMS.txt") { $sumsUrl = $url }
        }
        if (-not $zipUrl -or -not $sumsUrl) { Write-Log $HelperLog "update ${latest}: no Windows download in the release"; return }
        Write-Log $HelperLog "update: $latest is out (this is $have); downloading"
        $work = Join-Path $Acc ".update-download"
        if (Test-Path $work) { Remove-Item -Recurse -Force $work }
        New-Item -ItemType Directory -Force -Path $work | Out-Null
        $zip = Join-Path $work "Hearthstone-Access-for-Windows.zip"
        Invoke-WebRequest -UseBasicParsing -TimeoutSec 600 -Headers @{ "User-Agent" = "HearthstoneAccess" } -Uri $sumsUrl -OutFile (Join-Path $work "sums.txt")
        Invoke-WebRequest -UseBasicParsing -TimeoutSec 600 -Headers @{ "User-Agent" = "HearthstoneAccess" } -Uri $zipUrl -OutFile $zip
        $expected = ""
        foreach ($line in Get-Content (Join-Path $work "sums.txt")) {
            $f = $line -split '\s+'
            if ($f.Count -ge 2 -and $f[1].TrimStart('*') -eq "Hearthstone-Access-for-Windows.zip") { $expected = $f[0].ToLower() }
        }
        $actual = (Get-FileHash -Algorithm SHA256 -Path $zip).Hash.ToLower()
        if (-not $expected -or $expected -ne $actual) { Write-Log $HelperLog "update: the download doesn't match its checksum"; return }
        $unpacked = Join-Path $work "unpacked"
        Expand-Archive -Path $zip -DestinationPath $unpacked -Force
        $script = Get-ChildItem -Path $unpacked -Recurse -Filter "hsa-windows.ps1" | Select-Object -First 1
        if (-not $script) { Write-Log $HelperLog "update: the download has no installer"; return }
        if (Hearthstone-Running) { Write-Log $HelperLog "update: Hearthstone started; trying again later"; return }
        $env:HSA_NO_HELPER_RESTART = "1"
        $out = & $shell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $script.FullName install -GameDir $HS 2>&1 | ForEach-Object { "$_" }
        $code = $LASTEXITCODE
        Remove-Item Env:\HSA_NO_HELPER_RESTART
        Write-Log $HelperLog "update: install finished (exit $code): $($out -join ' ')"
        if ($code -eq 0) {
            Speak "Hearthstone Access is updated to Rewrite $latest."
            Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
        }
    } catch {
        Write-Log $HelperLog "update check failed: $($_.Exception.Message)"
    }
}

# Prepares the game file again from the clean one, with the hooks of what's installed now (after the add-on changes)
function Repatch {
    $expected = Md5 $Game
    if ((Kind-Of $Game) -ne "rewrite") { Fail "Hearthstone Access isn't installed in the game. Install it first." }
    $clean = Find-Clean
    if (-not $clean) { Fail "couldn't find the original game file for this version of Hearthstone." }
    Log "preparing the game file again for the add-ons"
    $staged = Prepare-GameFile $clean $true
    Put-InPlace $staged (Version-Label-Installed) $expected
}

# The version label of the installed mod (the add-on's folder has no VERSION of its own)
function Version-Label-Installed {
    $from = Join-Path $HelperMod "installed-from.txt"
    if (Test-Path $from) { return (Get-Content -Raw $from).Trim() }
    return (Version-Label)
}

function Cmd-AddAddOn {
    Require-Closed
    $dll = Join-Path $Here $AddOnName
    if (-not (Test-Path $dll)) { Fail "$AddOnName is missing next to this script ($Here)." }
    if (-not (Test-Path (Join-Path $ModDir "hsa-patcher.exe"))) { Fail "install Hearthstone Access first." }
    $had = Test-Path $InstalledAddOn
    $previous = Join-Path $ModDir "$AddOnName.previous"
    if ($had) { Copy-Item -Force -LiteralPath $InstalledAddOn -Destination $previous }
    Replace-File $dll $InstalledAddOn
    $script:FailThrows = $true
    try {
        Repatch
    } catch {
        # Put things back as they were
        if ($had) { Move-Item -Force -LiteralPath $previous -Destination $InstalledAddOn } else { Remove-Item -Force -LiteralPath $InstalledAddOn -ErrorAction SilentlyContinue }
        Write-Host "$($_.Exception.Message) The add-on wasn't installed; nothing was changed."
        exit 1
    }
    $script:FailThrows = $false
    Remove-Item -Force -LiteralPath $previous -ErrorAction SilentlyContinue
    Log "add-on installed"
    Sync-Safe
    Write-Host "Done: the add-on is installed. Start Hearthstone from Battle.net as usual. Its settings are in the mod options (F3)."
}

function Cmd-RemoveAddOn {
    Require-Closed
    if (-not (Test-Path $InstalledAddOn)) { Write-Host "No add-on is installed."; return }
    $removed = Join-Path $ModDir "removed"
    New-Item -ItemType Directory -Force -Path $removed | Out-Null
    Move-Item -Force -LiteralPath $InstalledAddOn -Destination (Join-Path $removed $AddOnName)
    Repatch
    Log "add-on removed"
    Sync-Safe
    Write-Host "Done: the add-on is removed (a copy is kept in $removed)."
}

switch ($Command) {
    "add-addon" { Cmd-AddAddOn }
    "remove-addon" { Cmd-RemoveAddOn }
    "install" { Cmd-Install }
    "status" { Cmd-Status }
    "remove" { Cmd-Remove }
    "update-game" { Cmd-UpdateGame }
    "watch" { Cmd-Watch }
    "say" { $f = Join-Path $Safe "notice.txt"; if (Test-Path $f) { Speak ((Get-Content -Raw $f).Trim()) } }
    default { Write-Host "usage: hsa-windows.ps1 install | status | remove | update-game | watch | add-addon | remove-addon"; exit 2 }
}
