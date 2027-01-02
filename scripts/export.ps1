[CmdletBinding()]
param(
    [ValidateSet("Windows", "Android")][string]$Platform = "Windows",
    [switch]$Release,
    [switch]$WasapiOnly,
    [string]$Engine = $env:GODOT4,
    [string]$OutputDirectory
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "game"
& (Join-Path $root "tests/Package/resources.ps1") -Project $project
if (!$Engine) {
    $Engine = Join-Path $root ".tools/Godot_v4.6.3-stable_mono_win64/Godot_v4.6.3-stable_mono_win64.exe"
    if (!(Test-Path -LiteralPath $Engine)) { $Engine = (Get-Command godot -ErrorAction SilentlyContinue).Source }
}
if (!$Engine) { throw "Set GODOT4 to Godot 4.6.3 .NET." }
$Engine = (Resolve-Path -LiteralPath $Engine).Path
$destination = Join-Path $root ("build/" + $Platform.ToLowerInvariant())
if ($OutputDirectory) { $destination = [IO.Path]::GetFullPath($OutputDirectory) }
$null = New-Item -ItemType Directory -Path $destination -Force
$log = Join-Path $destination "export.log"
$arguments = @("--headless", "--audio-driver", "Dummy", "--log-file", ('"' + $log + '"'))
if ($Platform -eq "Android") {
    foreach ($module in @("audio", "video")) {
        & (Join-Path $PSScriptRoot "build-android-native.ps1") -Module $module
        if ($LASTEXITCODE) { throw "Android $module build failed." }
    }
    if (!(Test-Path -LiteralPath (Join-Path $project "android/build/gradlew.bat"))) {
        $arguments += "--install-android-build-template"
    }
    $file = Join-Path $destination "YOKKO.apk"
    $mode = if ($Release) { "--export-release" } else { "--export-debug" }
} else {
    & (Join-Path $PSScriptRoot "build-minacalc.ps1")
    & (Join-Path $PSScriptRoot "build-audio.ps1") -WasapiOnly:$WasapiOnly
    if ($LASTEXITCODE) { throw "Windows audio build failed." }
    # Godot .NET loads the editor assembly for both export and the packed layout check.
    dotnet build (Join-Path $project "YokkoNeko.csproj") -c Debug "-p:AudioNativeConfiguration=Release"
    if ($LASTEXITCODE) { throw "Godot editor assembly build failed." }
    $file = Join-Path $destination "YOKKO.exe"
    $mode = "--export-release"
}
$arguments += @($mode, $Platform, ('"' + $file + '"'))
$start = [DateTime]::UtcNow.AddSeconds(-2)
$previousGradle = $env:GRADLE_OPTS
try {
    if ($Platform -eq "Android" -and $env:GRADLE_OPTS -notmatch 'org\.gradle\.daemon=') {
        # Keep the export process independent of a lingering Gradle daemon.
        $env:GRADLE_OPTS = "$previousGradle -Dorg.gradle.daemon=false"
    }
    $proc = Start-Process -FilePath $Engine -ArgumentList $arguments -WorkingDirectory $project -PassThru -WindowStyle Hidden
} finally {
    $env:GRADLE_OPTS = $previousGradle
}
$proc.WaitForExit()
if ($proc.ExitCode -ne 0 -or !(Test-Path -LiteralPath $file) -or (Get-Item -LiteralPath $file).LastWriteTimeUtc -lt $start) {
    throw "Export failed. Check $log and your Godot .NET build logs."
}
# Godot can return success despite a failed editor plug-in or missing C# solution.
$errorsFound = Get-Content -LiteralPath $log -Encoding utf8 |
    Where-Object { $_ -match '^(SCRIPT ERROR|ERROR):' -and $_ -notmatch 'EditorSettings not instantiated.*shutdown_adb_on_exit' }
if ($errorsFound) { throw "Godot reported export errors. Check $log." }
if ($Platform -eq "Windows") {
    $data = Join-Path $destination "data_YokkoNeko_windows_x86_64"
    $pck = [System.IO.Path]::ChangeExtension($file, ".pck")
    foreach ($item in @($pck, (Join-Path $data "YokkoNeko.dll"), (Join-Path $data "yokko_audio_native.dll"),
            (Join-Path $data "neko_minacalc.dll"), (Join-Path $data "Etterna-LICENSE.txt"),
            (Join-Path $data "YokkoNeko.Mixed.dll"), (Join-Path $data "ClearScriptV8.win-x64.dll"),
            (Join-Path $data "Mixed/ManiaMapAnalyser-LICENSE.txt"))) {
        if (!(Test-Path -LiteralPath $item) -or (Get-Item -LiteralPath $item).Length -eq 0) {
            throw "Incomplete export, missing $item"
        }
    }
    # An isolated run verifies the packaged feature override, managed entrypoint and media.
    $qa = Join-Path $root ("build/package-check/" + [guid]::NewGuid().ToString("N"))
    $null = New-Item -ItemType Directory -Path $qa -Force
    $check = Join-Path $qa "launch.log"
    $oldAppData, $oldLocal = $env:APPDATA, $env:LOCALAPPDATA
    try {
        $env:APPDATA = $qa
        $env:LOCALAPPDATA = $qa
        $proc = Start-Process -FilePath $file -WorkingDirectory $destination -WindowStyle Hidden -PassThru -ArgumentList @(
            "--headless", "--audio-driver", "Dummy", "--quit-after", "6", "--log-file", ('"' + $check + '"'))
        if (!$proc.WaitForExit(12000) -or $proc.ExitCode -ne 0 -or
            !(Test-Path -LiteralPath $check) -or
            (Select-String -LiteralPath $check -Pattern '^(SCRIPT ERROR|ERROR):')) { throw "Launch check failed, see $check" }
        # A successful launch can still leave nested controls with a zero-sized rect.
        $layout = Join-Path $qa "layout.log"
        $proc = Start-Process -FilePath $Engine -WorkingDirectory $project -WindowStyle Hidden -PassThru -ArgumentList @(
            "--headless", "--audio-driver", "Dummy", "--quit-after", "30", "--log-file", ('"' + $layout + '"'),
            "--script", "../tests/Package/layout.gd", "--", ('"' + $pck + '"'))
        if (!$proc.WaitForExit(12000) -or $proc.ExitCode -ne 0 -or
            !(Test-Path -LiteralPath $layout) -or
            !(Select-String -LiteralPath $layout -SimpleMatch "Packed layout OK") -or
            (Select-String -LiteralPath $layout -Pattern '^(SCRIPT ERROR|ERROR):')) { throw "Layout check failed, see $layout" }
    } finally {
        $env:APPDATA = $oldAppData
        $env:LOCALAPPDATA = $oldLocal
    }
    $media = Join-Path $qa "Godot/app_userdata/YOKKO Neko/originals"
    $copy = Get-ChildItem -LiteralPath $media -Directory | Select-Object -First 1
    foreach ($item in Get-ChildItem -Path (Join-Path $project "assets/audio/*") -File -Exclude "*.import") {
        $installed = Join-Path $copy.FullName $item.Name
        if ((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $item.FullName).Hash) {
            throw "Bundled file differs from source: $($item.Name)"
        }
    }
} else {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $apk = [System.IO.Compression.ZipFile]::OpenRead($file)
    try {
        foreach ($entry in @("assets/neko_tracks/index.json", "lib/arm64-v8a/libyokko_audio_native.so",
            "lib/arm64-v8a/libyokko_video_native.so", "assets/.godot/mono/publish/arm64/YokkoNeko.dll")) {
            if (!$apk.GetEntry($entry)) { throw "Incomplete APK, missing $entry" }
        }
        foreach ($item in Get-ChildItem -Path (Join-Path $project "assets/audio/*") -File -Exclude "*.import") {
            $entry = $apk.GetEntry("assets/neko_tracks/$($item.Name).bin")
            if (!$entry) { throw "Missing Android media: $($item.Name)" }
            $source = $entry.Open()
            try {
                if ((Get-FileHash -InputStream $source).Hash -ne (Get-FileHash -LiteralPath $item.FullName).Hash) {
                    throw "Android media differs from source: $($item.Name)"
                }
            } finally { $source.Dispose() }
        }
    } finally { $apk.Dispose() }
}
Get-Item -LiteralPath $file | Select-Object FullName,Length
