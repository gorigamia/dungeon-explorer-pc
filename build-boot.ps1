param([ValidateSet('de1-usa','de2-bios-usa','de2-ipl-usa')][string]$Target = 'de1-usa', [string]$Banks = '', [switch]$WithRam)
$ErrorActionPreference = 'Stop'
$output = Join-Path $PSScriptRoot ('local\recomp\' + $Target)
New-Item -ItemType Directory -Path $output -Force | Out-Null
$media = if ($Target -eq 'de1-usa') { 'E:\ROMS\PCE\Dungeon Explorer (USA).pce' } else { Join-Path $PSScriptRoot 'local\bios\syscard3-usa.pce' }
$selectedBanks = if ($Banks) { $Banks } elseif ($Target -eq 'de2-bios-usa') { '0,1,2,3' } else { '0,1,2,3,4,5,6,7' }
$definitions = @()
if ($Target -eq 'de1-usa') { $definitions += '-DDE_DE1' }
if ($Target -eq 'de2-ipl-usa') {
    & node (Join-Path $PSScriptRoot 'tools\prepare-ipl.mjs') (Join-Path $PSScriptRoot 'local\analysis\de2-usa\track02-mode1.bin') $output
    if ($LASTEXITCODE -ne 0) { throw 'Falha na preparação IPL.' }
    & node (Join-Path $PSScriptRoot 'tools\recompile-boot.mjs') $media (Join-Path $output 'bios.hpp') '0,1'
    $definitions += '-DDE_IPL'
} else {
    & node (Join-Path $PSScriptRoot 'tools\recompile-boot.mjs') $media (Join-Path $output 'translated.hpp') $selectedBanks
}
if ($LASTEXITCODE -ne 0) { throw 'Falha no tradutor AOT.' }
if ($WithRam) {
    & node (Join-Path $PSScriptRoot 'tools\prepare-ram.mjs') (Join-Path $output 'state-wram.bin') (Join-Path $output 'ram-translated.hpp')
    if ($LASTEXITCODE -ne 0) { throw 'Falha na tradução WRAM.' }
    $definitions += '-DDE_BOOT_RAM'
}
& clang++ -std=c++17 -O1 @definitions -I $output (Join-Path $PSScriptRoot 'native\recomp\boot_runner.cpp') -o (Join-Path $output 'boot-runner.exe')
if ($LASTEXITCODE -ne 0) { throw 'Falha no compilador nativo.' }
$runArgs = @($media)
if ($Target -eq 'de2-bios-usa') { $runArgs += '--cd' }
if ($Target -eq 'de2-ipl-usa') { $runArgs = @((Join-Path $output 'ipl-program.bin'),$media) }
$runArgs += @('--dump-prefix',(Join-Path $output 'state'))
& (Join-Path $output 'boot-runner.exe') @runArgs | Tee-Object -FilePath (Join-Path $output 'boot-result.json')
if ($LASTEXITCODE -ne 0) { throw 'Falha no diagnóstico nativo.' }
