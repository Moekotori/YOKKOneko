[CmdletBinding()]
param(
    [ValidateSet("arm64-v8a","x86_64")][string]$Abi = "arm64-v8a",
    [string]$Sdk = $env:ANDROID_HOME,
    [string]$Ndk = $env:ANDROID_NDK_ROOT
)
& (Join-Path $PSScriptRoot "build-android-native.ps1") -Module audio -Abi $Abi -Sdk $Sdk -Ndk $Ndk
if ($LASTEXITCODE) { exit $LASTEXITCODE }
