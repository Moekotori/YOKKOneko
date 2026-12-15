param([switch]$Editor, [switch]$Lab)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'game'
$engine = $env:GODOT4
if (-not $engine) {
    $engine = Join-Path $root '.tools/Godot_v4.6.3-stable_mono_win64/Godot_v4.6.3-stable_mono_win64.exe'
    if (-not (Test-Path -LiteralPath $engine)) {
        $engine = (Get-Command godot -ErrorAction SilentlyContinue).Source
    }
}
if (-not $engine) { throw 'Set GODOT4 to your Godot 4.6.3 .NET executable.' }
if ($Editor) { & $engine --path $project --editor; exit }
if (-not (Test-Path -LiteralPath (Join-Path $project '.godot/imported'))) {
    $proc = Start-Process -FilePath $engine -ArgumentList '--headless --import' -WorkingDirectory $project -WindowStyle Hidden -Wait -PassThru
    if ($proc.ExitCode -ne 0) { throw 'Godot import failed.' }
}
if ($Lab) { & $engine --path $project res://dev/home_preview.tscn }
else { & $engine --path $project }
