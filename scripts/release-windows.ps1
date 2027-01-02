[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$')][string]$Version,
    [Parameter(Mandatory)][string]$NotesFile,
    [switch]$Publish,
    [switch]$WasapiOnly
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$notes = (Resolve-Path -LiteralPath $NotesFile).Path
$repo = 'Moekotori/yokko'
$tag = "v$Version"
if (![Security.Cryptography.CngKey]::Exists('YokkoNeko.Windows.Release.v1')) {
    throw 'Windows signing key not found. Use the signing account or restore its key.'
}
if ($Publish) {
    $commit = git -C $root rev-parse HEAD
    if ($LASTEXITCODE) { throw 'Cannot determine the release commit.' }
    $latest = gh release list --repo $repo --exclude-drafts --exclude-pre-releases --limit 1 --json tagName --jq '.[0].tagName // empty'
    if ($LASTEXITCODE) { throw 'Cannot check the latest GitHub release.' }
    if ($latest -and [version]$latest.TrimStart('v') -ge [version]$Version) { throw "Version must exceed $latest." }
}
# A fresh export avoids shipping stale DLLs or files from an older install.
$work = Join-Path $root ("build/releases/$tag/" + [guid]::NewGuid().ToString('N'))
$export = Join-Path $work 'game'
$installer = Join-Path $work 'installer'
$out = Join-Path $work 'assets'
& (Join-Path $PSScriptRoot 'export.ps1') -Platform Windows -OutputDirectory $export -WasapiOnly:$WasapiOnly
if ($LASTEXITCODE) { throw 'Export failed.' }
$data = Join-Path $export 'data_YokkoNeko_windows_x86_64'
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $data 'YOKKO-LICENSE.txt')
@(
    "YOKKO $tag - Mozilla Public License 2.0 (original code only)"
    "Source code: https://github.com/$repo/tree/$tag"
    "License scope and third-party notices: https://github.com/$repo/blob/$tag/NOTICE.md"
    "Built with Godot Engine (MIT) - https://godotengine.org/license/"
) | Set-Content -LiteralPath (Join-Path $data 'YOKKO-SOURCE.txt') -Encoding ASCII
dotnet publish (Join-Path $root 'tools/UpdateInstaller') -c Release -o $installer
if ($LASTEXITCODE) { throw 'Updater build failed.' }
dotnet run --project (Join-Path $root 'tools/Release') -c Release -- $export (Join-Path $installer 'YOKKOUpdate.exe') $Version $notes $out
if ($LASTEXITCODE) { throw 'Release packaging failed.' }
$zip = Join-Path $out "YOKKO-Windows-x64-$tag.zip"
$manifest = Join-Path $out 'windows.json'
$pack = Join-Path $out 'windows.bin'
Get-Item -LiteralPath $zip,$manifest,$pack | Select-Object FullName,Length
if ($Publish) {
    gh release create $tag $zip $manifest $pack --repo $repo --target $commit --latest --title "YOKKO $tag" --notes-file $notes
    if ($LASTEXITCODE) { throw 'GitHub release failed. Inspect the draft before retrying.' }
}
