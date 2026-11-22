$ErrorActionPreference = 'Stop'
$directory = Join-Path $PSScriptRoot 'local\recomp\checks'
New-Item -ItemType Directory -Path $directory -Force | Out-Null
$executable = Join-Path $directory 'machine-checks.exe'
& clang++ -std=c++17 -O1 (Join-Path $PSScriptRoot 'test\recomp-machine.cpp') -o $executable
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar testes do backend nativo.' }
& $executable
if ($LASTEXITCODE -ne 0) { throw 'Testes do backend nativo falharam.' }
