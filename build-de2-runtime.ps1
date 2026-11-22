param([string]$OutputDirectory = '', [ValidateSet('0','1')][string]$Optimization = '1')
$ErrorActionPreference='Stop'
$headers=Join-Path $PSScriptRoot 'local\recomp\de2-bios-usa'
foreach($name in @('translated.hpp','ram-translated.hpp','cd-translated.hpp')){if(-not(Test-Path -LiteralPath (Join-Path $headers $name))){throw ('Tradução AOT ausente: '+$name+'. Execute o diagnóstico do II antes.')}}
$output=if($OutputDirectory){[IO.Path]::GetFullPath($OutputDirectory)}else{Join-Path $PSScriptRoot 'local\app'}
New-Item -ItemType Directory -Path $output -Force | Out-Null
$bridgeSource=Join-Path $PSScriptRoot 'local\app\de_media.dll';$bridgeTarget=Join-Path $output 'de_media.dll'
if(-not [String]::Equals([IO.Path]::GetFullPath($bridgeSource),[IO.Path]::GetFullPath($bridgeTarget),[StringComparison]::OrdinalIgnoreCase)){Copy-Item -LiteralPath $bridgeSource -Destination $bridgeTarget -Force}
& clang++ -std=c++17 ('-O'+$Optimization) -static -shared -I $headers (Join-Path $PSScriptRoot 'native\recomp\session_de2.cpp') (Join-Path $PSScriptRoot 'local\native-build\libde_media.dll.a') -o (Join-Path $output 'de_runtime_de2.dll')
if($LASTEXITCODE -ne 0){throw 'Falha ao compilar runtime nativo do Dungeon Explorer II.'}
Write-Output ('Runtime nativo experimental do II: '+(Join-Path $output 'de_runtime_de2.dll'))
