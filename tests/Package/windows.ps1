# Optional Windows release check. Opens only the isolated package, with its music and output muted.
# Uses a shared WASAPI endpoint. Synthetic messages exercise the Godot fallback, not Raw Input.
[CmdletBinding()]
param([string]$Package = (Join-Path $PSScriptRoot "../../build/windows"))
$ErrorActionPreference = "Stop"
$Package = (Resolve-Path -LiteralPath $Package).Path
$exe = Join-Path $Package "YOKKO Neko.exe"
if (!(Test-Path -LiteralPath $exe)) { throw "Export the Windows package first." }
$root = Join-Path $PSScriptRoot "../../build/package-check"
$fixtureRoot = (New-Item -ItemType Directory -Path (Join-Path $root ([guid]::NewGuid().ToString("N"))) -Force).FullName
$profileDir = (New-Item -ItemType Directory -Path "$fixtureRoot/Godot/app_userdata/YOKKO Neko" -Force).FullName
$selectDir = (New-Item -ItemType Directory -Path "$profileDir/song-select" -Force).FullName
$fixture = (New-Item -ItemType Directory -Path "$fixtureRoot/tiny" -Force).FullName
Set-Content "$profileDir/home.cfg" -Value "[ui]`ngain=0.0`nmuted=true`nmotion=false" -Encoding ascii
Set-Content "$profileDir/play-tuning.cfg" -Value "[play]`nraw=0`nmusic=0`nhits=0" -Encoding ascii
$sources = @{ Roots=@($fixture); Active=$fixture } | ConvertTo-Json
[IO.File]::WriteAllText("$selectDir/sources.json", $sources, [Text.UTF8Encoding]::new($false))
@'
osu file format v14

[General]
AudioFilename: silence.wav
Mode: 3

[Metadata]
Title:Package smoke
Artist:Neko
Creator:Test
Version:Single

[Difficulty]
CircleSize:4
OverallDifficulty:5

[TimingPoints]
0,500,4,1,0,100,1,0

[HitObjects]
64,192,300,1,0,0:0:0:0:
'@ | Set-Content -LiteralPath "$fixture/single.osu" -Encoding ascii
# A 750 ms silent PCM fixture, 48 kHz stereo, 16-bit.
$bytes = 48000 * 3
$wav = [IO.BinaryWriter]::new([IO.File]::Create("$fixture/silence.wav"))
try {
    $wav.Write([Text.Encoding]::ASCII.GetBytes("RIFF"))
    $wav.Write([int](36 + $bytes))
    $wav.Write([Text.Encoding]::ASCII.GetBytes("WAVEfmt "))
    $wav.Write([int]16)
    $wav.Write([int16]1)
    $wav.Write([int16]2)
    $wav.Write([int]48000)
    $wav.Write([int]192000)
    $wav.Write([int16]4)
    $wav.Write([int16]16)
    $wav.Write([Text.Encoding]::ASCII.GetBytes("data"))
    $wav.Write($bytes)
    $wav.Write([byte[]]::new($bytes))
} finally { $wav.Dispose() }

if (!("NekoGameCheck" -as [type])) {
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class NekoGameCheck {
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr key, IntPtr value);
}
'@
}

$log = Join-Path $fixtureRoot "run.log"
$envSaved = $env:APPDATA, $env:LOCALAPPDATA
try {
    $env:APPDATA = $fixtureRoot
    $env:LOCALAPPDATA = $fixtureRoot
    $p = Start-Process -FilePath $exe -WorkingDirectory $Package -WindowStyle Hidden -PassThru -ArgumentList @(
        "--display-driver", "windows", "--audio-driver", "Dummy", "--windowed", "--position", "-3650,100",
        "--resolution", "2560x1440", "--max-fps", "120", "--quit-after", "1600", "--log-file", ('"' + $log + '"'))
} finally {
    $env:APPDATA, $env:LOCALAPPDATA = $envSaved
}
function Send-NekoCheckKey([int]$virtual,[int]$scan) {
  $p.Refresh()
  $gameHandle=$p.MainWindowHandle
  if($gameHandle -eq 0 -or $p.HasExited){ throw "Isolated window not ready" }
  $down=($scan -shl 16) -bor 1
  [void][NekoGameCheck]::PostMessage($gameHandle,0x100,$virtual,$down)
  Start-Sleep -Milliseconds 35
  [void][NekoGameCheck]::PostMessage($gameHandle,0x101,$virtual,($down -bor 0xc0000000))
}
function Wait-NekoCheckFile([string]$path,[int]$limit){
  $timer=[Diagnostics.Stopwatch]::StartNew()
  while(!(Test-Path -LiteralPath $path) -and !$p.HasExited -and $timer.ElapsedMilliseconds -lt $limit){Start-Sleep -Milliseconds 70}
  return Test-Path -LiteralPath $path
}
"Isolated profile: $fixtureRoot"
try{
  [void](Wait-NekoCheckFile "$profileDir/originals" 3200)
  Start-Sleep -Milliseconds 600
  # The first P focuses Play, the second opens song selection.
  Send-NekoCheckKey 80 25
  Start-Sleep -Milliseconds 200
  Send-NekoCheckKey 80 25
  if(!(Wait-NekoCheckFile "$selectDir/index" 2300)){throw 'Selection did not restore the isolated song'}
  Start-Sleep -Milliseconds 900
  Send-NekoCheckKey 13 28
  if(!(Wait-NekoCheckFile "$selectDir/shelves.json" 2100)){throw 'Gameplay did not start'}
  "Started with real WASAPI"
  Start-Sleep -Milliseconds 1740
  Send-NekoCheckKey 68 32
  if(!(Wait-NekoCheckFile "$selectDir/scores.jsonl" 3200)){throw 'Missing result in isolated profile'}
  Start-Sleep -Milliseconds 150
  $score = Get-Content "$selectDir/scores.jsonl" | ConvertFrom-Json
  $score | Select-Object Title,Keys,Score,Accuracy,Combo,DurationMs,Difficulty,ReplayId | Format-List
  if(!$score.ReplayId -or !(Test-Path -LiteralPath "$selectDir/replays/$($score.ReplayId).ynr")){throw 'Missing native trace'}
  if ($score.Keys -ne 4 -or $score.Title -ne "Package smoke" -or !$score.Configuration -or !$score.Judgement) {
      throw "Missing score context"
  }
  "Exported Windows game passed selection, start, judgement, score and replay."
} finally {
  if(!$p.HasExited){[void]$p.CloseMainWindow(); [void]$p.WaitForExit(2200)}
  if (Select-String -LiteralPath $log -Pattern "^(SCRIPT ERROR|ERROR):") { throw "Playback error. Check $log" }
}
