param([string]$OutputDirectory = '')
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x de 64 bits não encontrado.' }
$destination = if($OutputDirectory){[IO.Path]::GetFullPath($OutputDirectory)}else{Join-Path $projectRoot 'local\app'}
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$references = @('System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.Web.Extensions.dll', 'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll')
$compilerArgs = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', ('/out:' + (Join-Path $destination 'DungeonExplorer.exe')), ('/resource:' + (Join-Path $projectRoot 'desktop\Shell.xaml') + ',Shell.xaml'))
$compilerArgs += '/win32manifest:' + (Join-Path $projectRoot 'desktop\app.manifest')
$photos = @{
    'hucard' = 'dungeon-explorer-hucard-usa.jpg'
    'disc' = 'dungeon-explorer-ii-disc-japan.png'
    'case' = 'dungeon-explorer-ii-case-usa.png'
    'controller' = 'pc-engine-controller-original.png'
}
foreach ($photo in $photos.GetEnumerator()) { $compilerArgs += '/resource:' + (Join-Path $projectRoot ('assets\media\' + $photo.Value)) + ',art.' + $photo.Key }
foreach ($reference in $references) { $compilerArgs += '/reference:' + (Join-Path $framework $reference) }
$compilerArgs += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'desktop') -Filter '*.cs' | ForEach-Object { $_.FullName })
& $compiler @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Falha na compilação.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'desktop\App.config') -Destination (Join-Path $destination 'DungeonExplorer.exe.config') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'assets\media\SOURCES.md') -Destination (Join-Path $destination 'MEDIA-SOURCES.md') -Force
$sdlRuntime = Join-Path $projectRoot 'local\vendor\sdl2\runtime'
if (-not (Test-Path -LiteralPath (Join-Path $sdlRuntime 'SDL2.dll'))) { throw 'SDL2 ausente. Execute setup-input.ps1 e compile novamente.' }
Copy-Item -LiteralPath (Join-Path $sdlRuntime 'SDL2.dll') -Destination $destination -Force
Copy-Item -LiteralPath (Join-Path $sdlRuntime 'README-SDL.txt') -Destination $destination -Force
$sdlLicense = Join-Path $destination 'licenses\SDL2'
New-Item -ItemType Directory -Path $sdlLicense -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $projectRoot 'local\vendor\sdl2\LICENSE.txt') -Destination $sdlLicense -Force
# Local assets remain outside the distributable sources. Never copy ROMs into the build.
$localBios = Join-Path $projectRoot 'local\bios'
if (Test-Path -LiteralPath $localBios) {
    $biosDestination = Join-Path $destination 'local\bios'
    New-Item -ItemType Directory -Path $biosDestination -Force | Out-Null
    Get-ChildItem -LiteralPath $localBios -Filter '*.pce' | Copy-Item -Destination $biosDestination
}
Write-Output ('Aplicação compilada: ' + (Join-Path $destination 'DungeonExplorer.exe'))
