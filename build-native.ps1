$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$vendor = Join-Path $projectRoot 'local\vendor\libchdr'
$pinnedCommit = '47d794151b2b64f6aba60304e6480f4f5a2bc24b'
if (-not (Test-Path -LiteralPath (Join-Path $vendor 'CMakeLists.txt'))) {
    throw 'Baixe https://github.com/rtissera/libchdr.git para local/vendor/libchdr e use o commit indicado neste script.'
}
$actual = & git -C $vendor rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $actual -ne $pinnedCommit) { throw 'Commit de libchdr diferente do fixado no projeto.' }
$build = Join-Path $projectRoot 'local\native-build'
& cmake -S (Join-Path $projectRoot 'native') -B $build -G 'MinGW Makefiles' -DCMAKE_BUILD_TYPE=Release
if ($LASTEXITCODE -ne 0) { throw 'Falha na configuração nativa.' }
& cmake --build $build --parallel 4
if ($LASTEXITCODE -ne 0) { throw 'Falha no build nativo.' }
$destination = Join-Path $projectRoot 'local\app'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $build 'de_media.dll') -Destination $destination
$licenses = Join-Path $destination 'licenses\libchdr'
New-Item -ItemType Directory -Path $licenses -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $vendor 'LICENSE.txt') -Destination $licenses
Copy-Item -LiteralPath (Join-Path $vendor 'deps') -Destination $licenses -Recurse -Force
Write-Output 'Leitor CHD compilado e instalado localmente.'
