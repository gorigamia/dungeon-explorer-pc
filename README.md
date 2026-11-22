# Dungeon Explorer — PC

Projeto para preservar Dungeon Explorer I (HuCard) e II (PC Engine CD) em uma aplicação Windows com janela única.

**Estado atual:** aplicação Windows com biblioteca visual, fotos das mídias, inspeção real e leitor CHD. Dungeon Explorer I USA já executa código recompilado com imagem e áudio na mesma janela; a jogabilidade completa ainda não foi validada. Dungeon Explorer II continua sem execução jogável. ROMs e BIOS não estão no código-fonte. Fontes dos scans estão em `assets/media/SOURCES.md`.

## Aplicação Windows

O executável local fica em `local/app/DungeonExplorer.exe`. Compilar com Windows PowerShell/PowerShell e .NET Framework 4.8 instalado:

```powershell
.\build.ps1
.\test-desktop.ps1
.\test-desktop.ps1 -RealMedia
```

Funciona nesta etapa:

- Janela única, seleção dos dois títulos e caminhos de mídia/BIOS.
- Fotos reais da HuCard USA, capa USA e CD japonês, também usadas na animação de leitura.
- Interface proporcional ao tamanho da janela, com DPI por monitor. Testes de layout WPF em 1360×768, 1920×1080, 3840×2160, 3440×1440 e 880×600.
- Leitura em segundo plano, cancelamento, hashes, log e porcentagem por bytes processados.
- ESC abre configurações; F11 alterna a janela maximizada sem bordas.
- Saída e volume das notificações, teste de som, redução de movimento e preferências locais.
- Detecção e nomes via SDL2, com fallback Windows Multimedia, incluindo controles USB e sem fio reconhecidos pelo sistema.
- Aba Controles com foto do NEC PI-PD001 e esquema das funções. Remapeamento de teclado, botões, direcional e analógicos, teste visual e perfis por jogo/jogador. Captura com cancelamento/timeout e resolução de conflitos.

Continuar está disponível para a revisão USA suportada do I, com imagem, áudio e entradas configuradas. Foram testados seleção do Fighter, saída da taverna, quatro direções e submenu; a partida completa ainda exige validação. O runtime experimental do II já passa pelo boot real da BIOS USA 3.0, menus, seleção de personagem e entrada na introdução. A transição para a partida segue em desenvolvimento; veja `docs/NATIVE-RUNTIME.md`. Turbo, savestates e ajustes completos de áudio permanecem pendentes.

Para preparar a dependência de entrada em outro checkout: `./setup-input.ps1` baixa SDL2 2.32.10 x64 da distribuição oficial e confere SHA-256 antes de extrair. O build copia a DLL, README e licença para a pasta local da aplicação. Detalhes em `docs/CONTROLS.md`.

## Leitor CHD nativo

O build local inclui `de_media.dll`, baseado no [libchdr](https://github.com/rtissera/libchdr), commit `47d794151b2b64f6aba60304e6480f4f5a2bc24b`. Para reconstruir, disponibilize esse checkout em `local/vendor/libchdr`, instale CMake e LLVM-MinGW e execute:

```powershell
.\build-native.ps1
```

O leitor descomprime todos os blocos e compara o SHA-1 dos dados com o cabeçalho. Os CDs USA e Japão fornecidos passaram nessa verificação. Isso não autentica o título em um catálogo externo nem comprova execução correta. Sem a DLL, a interface informa que a inspeção CHD se limita ao contêiner/cabeçalho.

Preferências ficam em `local/app/local/user/settings.json`, com backup na gravação. BIOS extraídas permanecem apenas na árvore local de desenvolvimento; o build local não é um pacote de distribuição.

## Inspecionar a mídia

Requer Node.js 22 ou superior. Não requer instalar pacotes.

```powershell
node tools/inspect-media.mjs --game 1 --media "D:\Jogos\Dungeon Explorer.pce"
node tools/inspect-media.mjs --game 2 --media "D:\Jogos\Dungeon Explorer II.cue" --bios "D:\Jogos\syscard3.pce"
node --test
node tools/inventory.mjs "E:\ROMS\PCE" local/media-inventory.json
```

A saída JSON por linha informa arquivos, bytes lidos, progresso e SHA-256. O processo somente lê a mídia. Validação estrutural não identifica o título, região, revisão ou compatibilidade da BIOS: isso exige comparar hashes com referências verificadas e analisar o conteúdo.

O comando separado `inventory.mjs` inventaria ROMs e BIOS e lê cabeçalhos CHD v5. Não descomprime as faixas nem habilita CHD no inspetor CUE. Relatórios e BIOS extraídas ficam em `local/`, ignorado pelo Git.

Veja [o projeto da experiência e as etapas técnicas](docs/PROJECT.md).

## Recompilação nativa experimental

O tradutor AOT HuC6280 → C++/x64 já produz imagem e áudio do I. O II permanece em diagnósticos de BIOS/IPL. Estado, comandos e limitações em [NATIVE-RUNTIME.md](docs/NATIVE-RUNTIME.md).
