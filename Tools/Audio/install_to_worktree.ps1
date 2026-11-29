# Copies the generated audio and the staged scripts into a Castle of Dice worktree.
#   .\install_to_worktree.ps1 -Worktree D:\Unity\castle-audio
# The edits to existing files (SFXManager.PlayNamed, the AbilityExecutor hook) are made by hand afterwards.
param([string]$Worktree = "D:\Unity\castle-audio")

$inbox = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path (Join-Path $Worktree "Assets\Scripts\Audio\SFXManager.cs"))) { throw "Not a Castle of Dice checkout: $Worktree" }

$audio = Join-Path $Worktree "Assets\Resources\Audio"
foreach ($pair in @(@("SFX", "SFX"), @("Ambience", "Ambience"), @("Voice", "Voice"))) {
    $src = Join-Path $inbox $pair[0]
    $dst = Join-Path $audio $pair[1]
    New-Item -ItemType Directory -Force $dst | Out-Null
    Copy-Item (Join-Path $src "*") $dst -Recurse -Force
}

Copy-Item (Join-Path $inbox "_unity\Assets\*") (Join-Path $Worktree "Assets") -Recurse -Force

$tools = Join-Path $Worktree "Tools\Audio"
New-Item -ItemType Directory -Force $tools | Out-Null
Get-ChildItem $PSScriptRoot -File | Where-Object { $_.Extension -in ".py", ".json", ".ps1" -and $_.Name -ne "candidates.json" } |
    ForEach-Object { Copy-Item $_.FullName $tools -Force }

"Copied: " + (Get-ChildItem $audio -Recurse -Filter *.ogg).Count + " clips into $audio"
