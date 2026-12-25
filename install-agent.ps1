# Run after building the desktop tools. No administrator privileges required.
param(
    [string]$Root = $HOME,
    [switch]$CodexOnly,
    [switch]$WorkBuddyOnly,
    [switch]$Uninstall
)
$ErrorActionPreference = 'Stop'
if ($CodexOnly -and $WorkBuddyOnly) { throw 'Select only one agent, or omit both switches.' }
if ([string]::IsNullOrWhiteSpace($Root)) { throw 'Root must name a directory.' }
$Root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
$tools = '.splitpointer'
$codex = '.agents\skills\splitpointer'
$buddy = '.workbuddy\skills\splitpointer'
$skill = 'agent\splitpointer'
# Only fixed destination names are trusted, never paths from the receipt.
$files = [ordered]@{
    desktop = @('bin\Desktop.exe', "$tools\Desktop.exe")
    ctl     = @('bin\spctl.exe', "$tools\spctl.exe")
    codex   = @("$skill\SKILL.md", "$codex\SKILL.md")
    ui      = @("$skill\agents\openai.yaml", "$codex\agents\openai.yaml")
    buddy   = @("$skill\SKILL.md", "$buddy\SKILL.md")
}

function Get-SplitPointerPath([string]$relative) {
    $path = $Root
    foreach ($part in $relative.Split('\')) {
        $path = Join-Path $path $part
        if ((Test-Path -LiteralPath $path) -and
            ((Get-Item -Force -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Refusing to follow link: $path"
        }
    }
    if (Test-Path -LiteralPath $path -PathType Container) { throw "Expected file: $path" }
    return $path
}
function Get-SplitPointerHash([string]$path) {
    return (Get-FileHash -LiteralPath $path -Algorithm SHA256 -ErrorAction Stop).Hash
}

$receipt = Get-SplitPointerPath "$tools\install-v1.txt"
$header = 'SplitPointer managed files v1'
$owned = @{}
if (Test-Path -LiteralPath $receipt) {
    $lines = [IO.File]::ReadAllLines($receipt)
    if ($lines[0] -cne $header) { throw "Unrecognized receipt: $receipt" }
    foreach ($line in ($lines | Select-Object -Skip 1)) {
        if ($line -cnotmatch '^([a-z]+) ([A-F0-9]{64})$' -or
            !$files.Contains($Matches[1]) -or $owned.ContainsKey($Matches[1])) {
            throw "Invalid receipt: $receipt"
        }
        $owned[$Matches[1]] = $Matches[2]
    }
}
$keepTools = $Uninstall -and (($CodexOnly -and $owned.buddy) -or
    ($WorkBuddyOnly -and ($owned.codex -or $owned.ui)))

# Preflight the entire selection before making any change.
$plan = foreach ($key in $files.Keys) {
    if (($CodexOnly -and $key -eq 'buddy') -or
        ($WorkBuddyOnly -and $key -in 'codex','ui') -or
        ($keepTools -and $key -in 'desktop','ctl') -or
        ($Uninstall -and !$owned[$key])) { continue }
    $dest = Get-SplitPointerPath $files[$key][1]
    $present = Test-Path -LiteralPath $dest
    if ($present -and (!$owned[$key] -or (Get-SplitPointerHash $dest) -ne $owned[$key])) {
        throw "Unmanaged or edited file. Back it up and move it first: $dest"
    }
    $src = Join-Path $PSScriptRoot $files[$key][0]
    if (!$Uninstall) {
        if (!(Test-Path -LiteralPath $src -PathType Leaf)) { throw "Missing source: $src" }
        $hash = Get-SplitPointerHash $src
        if ($present -and $hash -eq $owned[$key]) { continue }
    }
    [pscustomobject]@{ Key=$key; Source=$src; Dest=$dest; Present=$present }
}
foreach ($job in $plan) {
    $path = $job.Dest
    if ($job.Present -and (Get-SplitPointerHash $path) -ne $owned[$job.Key]) {
        throw "File changed during installation: $path"
    }
    if ($Uninstall) {
        if ($job.Present) { Remove-Item -LiteralPath $path }
        $owned.Remove($job.Key)
    } else {
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
        [IO.File]::Copy($job.Source, $path, $job.Present)
        $owned[$job.Key] = Get-SplitPointerHash $path
    }
    # Preserve ownership of completed steps even if a later executable is locked.
    if ($owned.Count) {
        $entries = foreach ($name in ($owned.Keys | Sort-Object)) { "$name $($owned[$name])" }
        [IO.File]::WriteAllLines($receipt, [string[]](@($header) + $entries))
    } else {
        Remove-Item -LiteralPath $receipt
    }
    Write-Output $path
}
Write-Output 'SplitPointer agent setup complete.'
