param([string]$OutputDirectory = '', [ValidateSet('0','1','2')][string]$Optimization = '1')
$ErrorActionPreference = 'Stop'
$output = Join-Path $PSScriptRoot 'local\recomp\de1-usa'
$header = Join-Path $output 'translated.hpp'
if (-not (Test-Path -LiteralPath $header)) { throw 'Execute build-boot.ps1 -Target de1-usa antes.' }
$app = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) } else { Join-Path $PSScriptRoot 'local\app' }
New-Item -ItemType Directory -Path $app -Force | Out-Null
& clang++ -std=c++17 ('-O' + $Optimization) -static -shared -I $output (Join-Path $PSScriptRoot 'native\recomp\session.cpp') -o (Join-Path $app 'de_runtime_de1.dll')
if ($LASTEXITCODE -ne 0) { throw 'Falha no build do runtime nativo.' }
Write-Output 'Runtime experimental nativo de Dungeon Explorer I compilado.'
