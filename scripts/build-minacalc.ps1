$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root 'build/minacalc'
cmake -S (Join-Path $root 'native/minacalc') -B $build -G 'Visual Studio 17 2022' -A x64
if ($LASTEXITCODE) { throw 'MinaCalc configuration failed.' }
cmake --build $build --config Release --target neko_minacalc --parallel
if ($LASTEXITCODE) { throw 'MinaCalc build failed.' }
