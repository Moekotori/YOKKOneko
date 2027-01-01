[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet("audio","video")][string]$Module,
    [ValidateSet("arm64-v8a","x86_64")][string]$Abi = "arm64-v8a",
    [string]$Sdk = $env:ANDROID_HOME,
    [string]$Ndk = $env:ANDROID_NDK_ROOT
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (!$Sdk) { $Sdk = $env:ANDROID_SDK_ROOT }
if (!$Sdk) { $Sdk = Join-Path $env:LOCALAPPDATA "Android/Sdk" }
if (!$Ndk) {
    $Ndk = (Get-ChildItem -LiteralPath (Join-Path $Sdk "ndk") -Directory |
        Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName "build/cmake/android.toolchain.cmake") } |
        Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1).FullName
}
if (!$Ndk) { throw "No complete Android NDK was found." }
$toolchain = Join-Path $Ndk "build/cmake/android.toolchain.cmake"
if (!(Test-Path -LiteralPath $toolchain)) { throw "Set ANDROID_NDK_ROOT to an Android NDK directory." }
$out = Join-Path $root "build/android/$Module/$Abi"
$target = "yokko_${Module}_native"
$options = if ($Module -eq "audio") { "-DBUILD_TESTING=OFF" } else { "-DYOKKO_VIDEO_SMOKE=OFF" }
cmake -G Ninja -S (Join-Path $root "native/$Module") -B $out "-DCMAKE_TOOLCHAIN_FILE=$toolchain" "-DANDROID_ABI=$Abi" "-DANDROID_PLATFORM=android-26" "-DANDROID_STL=c++_static" "-DCMAKE_BUILD_TYPE=Release" $options
if ($LASTEXITCODE) { exit $LASTEXITCODE }
cmake --build $out --target $target --parallel 4
if ($LASTEXITCODE) { exit $LASTEXITCODE }
Get-Item -LiteralPath (Join-Path $out "lib$target.so") | Select-Object FullName,Length
