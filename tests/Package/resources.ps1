# Check source paths without starting Godot or relying on its local import cache.
[CmdletBinding()]
param([string]$Project = (Join-Path $PSScriptRoot '../../game'))
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Project).Path
if (![IO.File]::Exists((Join-Path $root 'project.godot'))) { throw "Missing project.godot in $root" }

# Use the spelling on disk even on case-insensitive Windows volumes.
$files = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$pending = [Collections.Generic.Stack[string]]::new()
$pending.Push($root)
while ($pending.Count) {
    $folder = $pending.Pop()
    foreach ($child in [IO.Directory]::EnumerateDirectories($folder)) {
        if ([IO.Path]::GetFileName($child).StartsWith('.') -or [IO.File]::Exists("$child/.gdignore")) { continue }
        if ([IO.File]::GetAttributes($child) -band [IO.FileAttributes]::ReparsePoint) { continue }
        $pending.Push($child)
    }
    foreach ($file in [IO.Directory]::EnumerateFiles($folder)) {
        $null = $files.Add($file.Substring($root.Length + 1).Replace('\', '/'))
    }
}

# Match literal resource loads. Export-generated files and save paths are not dependencies.
$literal = '["'']\*?res://([^"''\r\n]+)["'']'
$scriptLoad = '(?:\bextends\s+|\b(?:preload|load|Load(?:<\w+>)?)\s*\(\s*)' + $literal + '(?=\s*(?:[),#]|$))'
$missing = [Collections.Generic.List[string]]::new()
$count = 0
foreach ($file in $files) {
    $extension = [IO.Path]::GetExtension($file)
    if ($extension -in '.tscn', '.tres', '.godot', '.gdshader', '.gdshaderinc') { $pattern = $literal }
    elseif ($extension -in '.gd', '.cs') { $pattern = $scriptLoad }
    else { continue }
    $lines = [IO.File]::ReadAllLines((Join-Path $root $file))
    for ($i = 0; $i -lt $lines.Length; ++$i) {
        $line = $lines[$i]
        if (!$line.Contains('res://') -or $line -match '^\s*(?:#(?!include)|//|;)') { continue }
        foreach ($reference in [regex]::Matches($line, $pattern)) {
            $path = $reference.Groups[1].Value
            ++$count
            if (!$files.Contains($path)) {
                $missing.Add(("{0}:{1} -> res://{2}" -f $file, ($i + 1), $path))
            }
        }
    }
}
if ($missing.Count) { throw "Missing or mis-cased Godot resources:$([Environment]::NewLine)$($missing -join [Environment]::NewLine)" }
Write-Output "Checked $count Godot resource references."
