# Validação do estágio atual

Verificações executadas em 1 de novembro de 2026:

- `node --test`: seis casos, incluindo hashes, CUE ausente, cancelamento e cabeçalhos CHD.
- `test-desktop.ps1`: hash SHA-256 de fixture, progresso monotônico e completo, cancelamento e erro de faixa ausente no backend C#.
- `test-desktop.ps1 -RealMedia`: decodificação integral de Dungeon Explorer II USA e Japão, SHA-1 dos dados idêntico ao declarado em cada CHD.
- Medição/arranjo WPF das telas de biblioteca e CD em 1360×768, 1920×1080, 3840×2160, 3440×1440 e 880×600. Nenhuma exigiu rolagem vertical. Isso testa layout e escala; não substitui teste físico em monitores com DPI distintos.
- Aplicação aberta e inspecionada visualmente: biblioteca com fotos, seleção de II, leitura CHD com animação/progresso/log e menu ESC.
- Entrada atualizada para SDL2. Um dispositivo físico foi identificado como Xbox 360 Controller; a aba com foto/esquema e tabela foi inspecionada visualmente.
- Controle virtual SDL2: conexão/nome, botão, analógico, direcional, soltura, deadzone e resolução da ação remapeada passaram. Testes de Bluetooth, diferentes fabricantes e multiplayer dentro do jogo permanecem pendentes.
- Captura WPF em uma árvore real não exibida, sem enviar eventos ao Windows: tecla, ESC, Delete, persistência e isolamento entre jogadores passaram. Arquivos de teste ficam em uma pasta isolada, sem alterar os perfis do usuário.

Pendente: execução dos jogos, BIOS, comparação com hardware, áudio do jogo, tela cheia exclusiva/ocupação integral do monitor, saves e estados. F11 nesta etapa maximiza a janela sem bordas. Não há validação de fidelidade de gameplay nesta versão.
