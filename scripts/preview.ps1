param([switch]$Editor, [switch]$Lab, [switch]$Mods, [switch]$NativeAudio, [switch]$SongSelect)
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
$previewWindow = @('--windowed', '--borderless', '--resolution', '2560x1440')
if ($Editor) { & $engine --path $project --editor; exit }
if (-not (Test-Path -LiteralPath (Join-Path $project '.godot/imported'))) {
    $proc = Start-Process -FilePath $engine -ArgumentList '--headless --import' -WorkingDirectory $project -WindowStyle Hidden -Wait -PassThru
    if ($proc.ExitCode -ne 0) { throw 'Godot import failed.' }
}
if ($NativeAudio) {
    $mina = Join-Path $root 'build/minacalc/Release/neko_minacalc.dll'
    $minaTime = if (Test-Path -LiteralPath $mina) { (Get-Item -LiteralPath $mina).LastWriteTimeUtc } else { [datetime]::MinValue }
    $minaUpdate = Get-ChildItem -LiteralPath (Join-Path $root 'native/minacalc') -Recurse -File |
        Where-Object { ($_.Extension -in '.cpp', '.h' -or $_.Name -eq 'CMakeLists.txt') -and $_.LastWriteTimeUtc -gt $minaTime } |
        Select-Object -First 1
    if ($minaUpdate) {
        & (Join-Path $PSScriptRoot 'build-minacalc.ps1')
    }
    if (!(Test-Path -LiteralPath (Join-Path $root 'build/audio/Release/yokko_audio_native.dll'))) {
        & (Join-Path $PSScriptRoot 'build-audio.ps1') -Configuration Release
        if ($LASTEXITCODE) { exit $LASTEXITCODE }
    }
    dotnet build (Join-Path $project 'YokkoNeko.csproj') -c Debug
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    # Keep Godot from holding the default endpoint open in shared mode.
    & $engine --path $project --audio-driver Dummy res://app/windows.tscn
}
elseif ($SongSelect -or $Mods) {
    if (-not (Test-Path -LiteralPath (Join-Path $project '.godot/mono/temp/bin/Debug/YokkoNeko.dll'))) {
        dotnet build (Join-Path $project 'YokkoNeko.csproj') -c Debug
        if ($LASTEXITCODE) { exit $LASTEXITCODE }
    }
    $scene = if ($Mods) { 'res://dev/mods_preview.tscn' } else { 'res://dev/song_select_preview.tscn' }
    & $engine --path $project @previewWindow --audio-driver Dummy $scene
}
elseif ($Lab) { & $engine --path $project @previewWindow res://dev/home_preview.tscn }
else { & $engine --path $project @previewWindow }
