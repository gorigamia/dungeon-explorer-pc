param(
 [string]$Media = 'E:\ROMS\PCE\Dungeon Explorer II (USA).chd',
 [string]$Bios = '',
 [int]$Passes = 12,
 [long]$InstructionBudget = 70000000,
 [string]$InputScript = '',
 [ValidateSet('0','1')][string]$Optimization = '0'
)
$ErrorActionPreference = 'Stop'
if (-not $Bios) { $Bios = Join-Path $PSScriptRoot 'local\bios\syscard3-usa.pce' }
if (-not $InputScript) { $InputScript = Join-Path $PSScriptRoot 'test\routes\de2-start.txt' }
if ((Get-FileHash -LiteralPath $Bios -Algorithm SHA256).Hash -ne 'CADAC2725711B3C442BCF237B02F5A5210C96F17625C35FA58F009E0ED39E4DB') { throw 'Este diagnóstico AOT exige a Super System Card 3.0 USA analisada.' }
$work = Join-Path $PSScriptRoot 'local\recomp\de2-bios-usa'
New-Item -ItemType Directory -Path $work -Force | Out-Null
$manifestPath = Join-Path $work 'aot-traces.json'
$ramSnapshots = @(); $cdSnapshots = @(); $banks=@(0,1,2,3,4,5,6,7,10,13,14,15,16,17,18,19)
if (Test-Path -LiteralPath $manifestPath) {
 $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
 $ramSnapshots = @($manifest.ram); $cdSnapshots = @($manifest.cd)
 if($manifest.banks){$banks=@($manifest.banks)}
} else {
 foreach ($name in @('state','loaded','stage2','stage3')) { $path=Join-Path $work ($name+'-wram.bin'); if(Test-Path -LiteralPath $path){$ramSnapshots += $path} }
 foreach ($name in @('stage7','stage10','game-load','next-overlay','world-load','world-next','play-next','play-bank-next','end-cdda')) { $path=Join-Path $work ($name+'-cdram.bin'); if(Test-Path -LiteralPath $path){$cdSnapshots += $path} }
}
& node (Join-Path $PSScriptRoot 'tools\recompile-boot.mjs') $Bios (Join-Path $work 'translated.hpp') '0,1,2,3'
if ($LASTEXITCODE -ne 0) { throw 'Falha ao traduzir BIOS.' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'local\app\de_media.dll') -Destination (Join-Path $work 'de_media.dll') -Force
for ($pass=1; $pass -le $Passes; $pass++) {
 $definitions=@('-DDE_CHD')
 if ($ramSnapshots.Count) {
  & node (Join-Path $PSScriptRoot 'tools\prepare-ram-variants.mjs') (Join-Path $work 'ram-translated.hpp') @ramSnapshots
  if($LASTEXITCODE -ne 0){throw 'Falha ao traduzir variantes WRAM.'};$definitions += '-DDE_BOOT_RAM'
 }
 if ($cdSnapshots.Count) {
  & node (Join-Path $PSScriptRoot 'tools\prepare-ram-variants.mjs') (Join-Path $work 'cd-translated.hpp') '--cd' ('--banks='+($banks -join ',')) @cdSnapshots
  if($LASTEXITCODE -ne 0){throw 'Falha ao traduzir variantes CD RAM.'};$definitions += '-DDE_CD_CODE'
 }
 $runner=Join-Path $work 'de2-diagnostic.exe'
 & clang++ -std=c++17 ('-O'+$Optimization) @definitions -I $work (Join-Path $PSScriptRoot 'native\recomp\boot_runner.cpp') (Join-Path $PSScriptRoot 'local\native-build\libde_media.dll.a') -o $runner
 if($LASTEXITCODE -ne 0){throw 'Falha ao compilar diagnóstico nativo do II.'}
 $prefix=Join-Path $work ('trace-'+[Guid]::NewGuid().ToString('N'))
 $raw = & $runner $Bios --cd --fresh-bram --chd $Media --max-instructions $InstructionBudget --input-script $InputScript --dump-prefix $prefix 2> ($prefix+'-cd.log')
 $raw | Set-Content -LiteralPath ($prefix+'-result.json') -Encoding utf8
 $result=($raw -join [Environment]::NewLine)|ConvertFrom-Json
 Write-Output ('Passo '+$pass+': '+$result.reason+' em $'+([uint32]$result.address).ToString('X')+' · '+$result.instructions+' instruções')
 if($result.reason -eq 'instruction_budget'){Write-Output 'Orçamento de diagnóstico alcançado; jogabilidade não comprovada.';break}
 if($result.reason -notin @('translation_pending','code_changed')){throw ('Função pendente: '+$result.message+' · relatório '+$prefix+'-result.json')}
 $snapshot=$null;$previous=@()
 if($result.address -ge 0x1f0000 -and $result.address -lt 0x1f2000){$snapshot=$prefix+'-wram.bin';$previous=$ramSnapshots}
 elseif($result.address -ge 0x0d0000 -and $result.address -lt 0x110000){$snapshot=$prefix+'-cdram.bin';$previous=$cdSnapshots}
 else{throw ('Endereço requer análise: '+$result.address)}
 if($snapshot.EndsWith('-cdram.bin')){
  $bank=[int][Math]::Floor(($result.address-0x0d0000)/8192)
  if($banks -notcontains $bank){$banks += $bank;@{ram=$ramSnapshots;cd=$cdSnapshots;banks=$banks}|ConvertTo-Json -Depth 4|Set-Content -LiteralPath $manifestPath -Encoding utf8;continue}
 }
 $digest=(Get-FileHash -LiteralPath $snapshot -Algorithm SHA256).Hash
 foreach($old in $previous){if((Get-FileHash -LiteralPath $old -Algorithm SHA256).Hash -eq $digest){throw ('Snapshot já traduzido; instrução ou rotina requer implementação. '+$prefix+'-result.json')}}
 if($snapshot.EndsWith('-wram.bin')){$ramSnapshots += $snapshot}else{$cdSnapshots += $snapshot}
 @{ram=$ramSnapshots;cd=$cdSnapshots;banks=$banks}|ConvertTo-Json -Depth 4|Set-Content -LiteralPath $manifestPath -Encoding utf8
}
