$ErrorActionPreference = 'Stop'
$output = Join-Path $PSScriptRoot 'local\app\SessionChecks.exe'
& (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe') /nologo /target:exe /platform:x64 ('/out:' + $output) (Join-Path $PSScriptRoot 'test\SessionChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o teste da sessão.' }
& $output 'E:\ROMS\PCE\Dungeon Explorer (USA).pce'
if ($LASTEXITCODE -ne 0) { throw 'Teste de sessão falhou.' }
