param([switch]$RealMedia)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$destination = Join-Path $PSScriptRoot 'local\app'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$executable = Join-Path $destination 'DesktopChecks.exe'
& (Join-Path $framework 'csc.exe') /nologo /target:exe /platform:x64 ('/out:' + $executable) (Join-Path $PSScriptRoot 'desktop\MediaInspector.cs') (Join-Path $PSScriptRoot 'desktop\ChdReader.cs') (Join-Path $PSScriptRoot 'desktop\LayoutMetrics.cs') (Join-Path $PSScriptRoot 'test\DesktopChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar verificações.' }
if ($RealMedia) { & $executable --real } else { & $executable }
if ($LASTEXITCODE -ne 0) { throw 'Verificações falharam.' }
$layoutExe = Join-Path $destination 'LayoutChecks.exe'
$layoutArgs = @('/nologo', '/target:exe', '/platform:x64', ('/out:' + $layoutExe))
foreach ($ref in @('System.Xaml.dll', 'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll')) { $layoutArgs += '/reference:' + (Join-Path $framework $ref) }
$layoutArgs += @((Join-Path $PSScriptRoot 'desktop\LayoutMetrics.cs'), (Join-Path $PSScriptRoot 'test\LayoutChecks.cs'))
& (Join-Path $framework 'csc.exe') @layoutArgs
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar verificações de layout.' }
& $layoutExe (Join-Path $PSScriptRoot 'desktop\Shell.xaml')
if ($LASTEXITCODE -ne 0) { throw 'Verificações de layout falharam.' }
$inputExe = Join-Path $destination 'InputChecks.exe'
& (Join-Path $framework 'csc.exe') /nologo /target:exe /platform:x64 ('/reference:' + (Join-Path $framework 'System.Web.Extensions.dll')) ('/out:' + $inputExe) (Join-Path $PSScriptRoot 'desktop\InputBindings.cs') (Join-Path $PSScriptRoot 'desktop\Platform.cs') (Join-Path $PSScriptRoot 'desktop\SdlInput.cs') (Join-Path $PSScriptRoot 'test\InputChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar verificações de entrada.' }
& $inputExe
if ($LASTEXITCODE -ne 0) { throw 'Verificações de entrada falharam.' }
$captureDirectory = Join-Path $PSScriptRoot 'local\capture-checks'
New-Item -ItemType Directory -Path $captureDirectory -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $destination 'DungeonExplorer.exe') -Destination $captureDirectory -Force
$captureExe = Join-Path $captureDirectory 'ControlCaptureChecks.exe'
$captureArgs = @('/nologo', '/target:exe', '/platform:x64', ('/out:' + $captureExe), ('/reference:' + (Join-Path $captureDirectory 'DungeonExplorer.exe')))
foreach ($ref in @('System.Xaml.dll', 'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll')) { $captureArgs += '/reference:' + (Join-Path $framework $ref) }
$captureArgs += Join-Path $PSScriptRoot 'test\ControlCaptureChecks.cs'
& (Join-Path $framework 'csc.exe') @captureArgs
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar verificações da captura WPF.' }
& $captureExe
if ($LASTEXITCODE -ne 0) { throw 'Verificações da captura WPF falharam.' }
