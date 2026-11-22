$ErrorActionPreference = 'Stop'
$destination = Join-Path $PSScriptRoot 'local\vendor\sdl2'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$archive = Join-Path $destination 'SDL2-2.32.10-win32-x64.zip'
Invoke-WebRequest -Uri 'https://github.com/libsdl-org/SDL/releases/download/release-2.32.10/SDL2-2.32.10-win32-x64.zip' -OutFile $archive
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
if ($hash -ne '6cf9706eefd0a4a06dc764007934d428afaf029fabdd408a9e646048c91e18fb') { throw 'Hash do SDL2 divergente; arquivo não será extraído.' }
Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $destination 'runtime') -Force
Invoke-WebRequest -Uri 'https://raw.githubusercontent.com/libsdl-org/SDL/release-2.32.10/LICENSE.txt' -OutFile (Join-Path $destination 'LICENSE.txt')
Write-Output 'SDL2 2.32.10 x64 instalado localmente com SHA-256 conferido.'
