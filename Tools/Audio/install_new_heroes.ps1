# Copies the 2026-11-30 hero barks and ability sounds into a Castle of Dice worktree (one made from master, which
# already has the audio system), applies the VoiceLines patch and adds the EditMode test.
#   .\install_new_heroes.ps1 -Worktree D:\Unity\castle-voices
# Unlike install_to_worktree.ps1 it does not copy _unity\Assets (those are older copies of the audio scripts).
param([string]$Worktree = "D:\Unity\castle-voices")

$inbox = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path (Join-Path $Worktree "Assets\Scripts\Audio\VoiceLines.cs"))) { throw "Not a Castle of Dice checkout with the audio system: $Worktree" }
$audio = Join-Path $Worktree "Assets\Resources\Audio"

foreach ($slug in "bram", "maren", "kestrel", "grisa", "fennick", "wren", "vesper") {
    $dst = Join-Path $audio "Voice\Barks\$slug"
    New-Item -ItemType Directory -Force $dst | Out-Null
    Copy-Item (Join-Path $inbox "Voice\Barks\$slug\*.ogg") $dst -Force
}
$sfx = Get-ChildItem (Join-Path $inbox "SFX") -Filter *.ogg | Where-Object {
    $_.Name -match '^Ability_(cleric|ranger|barbarian|bard|druid|warlock|pirate)_' -or $_.Name -match '^(GunShot_\d|LuteStrum)\.ogg$' }
$sfx | ForEach-Object { Copy-Item $_.FullName (Join-Path $audio "SFX") -Force }

Copy-Item (Join-Path $inbox "_unity_heroes\Assets\*") (Join-Path $Worktree "Assets") -Recurse -Force
$tools = Join-Path $Worktree "Tools\Audio"
New-Item -ItemType Directory -Force $tools | Out-Null
foreach ($f in "barks.py", "barks_heroes.py", "sfx.py", "gen.py", "audition.py", "install_new_heroes.ps1") { Copy-Item (Join-Path $PSScriptRoot $f) $tools -Force }

git -C $Worktree apply --whitespace=nowarn (Join-Path $PSScriptRoot "new_heroes_voicelines.patch")
if ($LASTEXITCODE -ne 0) { throw "VoiceLines patch did not apply" }
"Copied " + $sfx.Count + " sound effects and the barks of 7 heroes into $audio"
