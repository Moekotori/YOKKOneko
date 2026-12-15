[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [string]$AsioSdkDir = $env:YOKKO_ASIO_SDK_DIR,
    [switch]$WasapiOnly,
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root 'build/audio'
if ($WasapiOnly) {
    $AsioSdkDir = ''
} else {
    if (!$AsioSdkDir) { $AsioSdkDir = Join-Path $root '.tools/ASIOSDK' }
    foreach ($header in 'asio.h','asiosys.h','iasiodrv.h') {
        if (!(Test-Path -LiteralPath (Join-Path $AsioSdkDir "common/$header"))) {
            throw 'Set YOKKO_ASIO_SDK_DIR to the ASIO SDK root or explicitly use -WasapiOnly.'
        }
    }
    $AsioSdkDir = (Resolve-Path -LiteralPath $AsioSdkDir).Path
}
cmake -S (Join-Path $root 'native/audio') -B $build -G 'Visual Studio 17 2022' -A x64 "-DYOKKO_ASIO_SDK_DIR:PATH=$AsioSdkDir" -DBUILD_TESTING=ON
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$target = if ($Test) { 'yokko_audio_native_tests' } else { 'yokko_audio_native' }
cmake --build $build --config $Configuration --target $target --parallel
if ($LASTEXITCODE) { exit $LASTEXITCODE }
if ($Test) {
    ctest --test-dir $build -C $Configuration --output-on-failure
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    dotnet run --project (Join-Path $root 'tests/AudioSmoke') -c $Configuration "-p:AudioNativeConfiguration=$Configuration"
} else {
    dotnet build (Join-Path $root 'platform/windows/Audio') -c $Configuration "-p:AudioNativeConfiguration=$Configuration"
}
exit $LASTEXITCODE
