# Backend nativo — estado atual

Decisão do usuário: somente recompilação nativa. O projeto usa tradução AOT HuC6280 → C++/x64; não incorpora um núcleo de emulação. ROMs, BIOS e código gerado ficam em `local/`, fora do Git.

## Dungeon Explorer I USA

A sessão nativa já apresenta quadros na mesma janela WPF e gera áudio PSG estéreo via SDL2. Há serviços de VRAM/paleta, sprites, raster, DMA, temporizador, interrupções e entrada. A revisão aceita é identificada pelo SHA-256 no frontend e pelo fingerprint do arquivo usado na tradução no runtime.

Correção de vídeo em 01/11/2026: BYR passa a carregar um contador vertical interno, incrementado a cada linha ativa. Escritas durante o quadro substituem esse contador, sem somar novamente a linha da tela. No ensaio reproduzível, isso removeu a repetição do cenário na região inferior e revelou corretamente a caixa de diálogo da taverna.

Validação: a sequência corrigida selecionou o Fighter, saiu da taverna, verificou movimento nas quatro direções e abriu/fechou o submenu. A sessão de 5.587 quadros gerou PCM sem clipping. A sequência anterior tentava mover durante a seleção de personagem. Isso não comprova uma partida completa nem fidelidade total de áudio/temporização.

## Dungeon Explorer II

O runtime experimental executa o reset da Super System Card 3.0 USA, consulta o TOC do CHD e carrega o IPL pela interface CD. Passaram visualmente o título, os menus de arquivo/jogadores, a seleção do Fighter Alex e a entrada na introdução. O teste alcançou 2.495 quadros e 68 milhões de instruções. A jogabilidade após a introdução ainda está em validação.

A BIOS USA é validada pelo hash; a revisão japonesa não é intercambiável nesta tradução. O CHD USA analisado também é verificado. A memória de backup de 2 KiB é persistida com substituição atômica. BIOS, ROM e código AOT gerado não são distribuídos no repositório.

O dispositivo ADPCM tem RAM de 64 KiB, ponteiros, acessos iniciais com atraso, transferência DMA do CD, decodificação de nibbles e interrupção de fim de amostra. Testes cobrem reset, retorno do endereço, DMA e valores do decodificador. A introdução avançou até o quadro 15.970, com novas cenas e áudio. Foram acrescentados os overlays e bancos solicitados nesse percurso.

CD-DA lê PCM estéreo big-endian diretamente dos setores de áudio do CHD e converte 44,1 para 48 kHz. Há comandos de início/fim, pausa, repetição, posição/subcanal Q calculado pelo TOC e interrupção de fim. Testes verificam interpolação, pausa, repetição e término, além dos bytes de um setor real. A integração com a partida está em validação. Fader e fidelidade completa ainda estão pendentes. Operações ausentes interrompem explicitamente a execução.

O gerador evita recompilar instruções idênticas no mesmo endereço entre snapshots, mantendo a checagem dos bytes antes da execução. A sonda de sessão pode gravar WRAM/CDRAM no ponto de parada quando `DE_DUMP_PREFIX` está definido, para traduzir o próximo overlay sem injetar estado na sessão.

## Reprodução

```powershell
.\build-boot.ps1 -Target de1-usa
.\build-runtime.ps1
.\build.ps1
.\test-boot.ps1
node --test
.\test-session.ps1
```

O runner aceita `--max-instructions`, `--input-script` e `--dump-prefix`; dumps locais permitem comparar quadros sem alterar a mídia original. `gamePlayable: false` continua indicando que a validação completa está pendente. `build-de2-runtime.ps1 -OutputDirectory local/de2-session-checks -Optimization 0` gera a DLL experimental do II sem substituir o aplicativo instalado.

Aritmética decimal e instruções T têm testes; caminhos ainda não traduzidos e recursos de hardware ausentes interrompem explicitamente a execução. Temporização, cores, transições, controles, multiplayer e sessões longas precisam de comparação adicional. Turbo, savestates e ajustes completos de áudio ainda não estão concluídos.

Referência do comportamento de BYR: [MAME HuC6270](https://github.com/mamedev/mame/blob/master/src/devices/video/huc6270.cpp), contador interno, início de VDW e escrita de BYR. Consultada como documentação técnica; nenhum núcleo foi incorporado.
