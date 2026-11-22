# Experiência e plano técnico

## Objetivo

Recompilação nativa para Windows de Dungeon Explorer I e II, preservando lógica, gráficos, música, áudio de CD, controles e temporização. Uma interface moderna envolve os jogos em uma única janela. Emulação integrada é uma alternativa técnica diferente; não será apresentada como recompilação nem adotada silenciosamente.

## Fluxo da janela

1. Biblioteca com dois cartões grandes: Dungeon Explorer I / HuCard e Dungeon Explorer II / CD-ROM². Navegação por teclado, mouse e controle.
2. Seleção de mídia. I: arquivo `.pce`. II: `.cue` e faixas referenciadas ou CHD, mais seleção explícita da BIOS. Exibir o caminho, permitir trocar e lembrar os caminhos por jogo. O leitor CHD nativo já está integrado para inspeção e descompressão.
3. Inspeção: HuCard entrando no PC Engine ou CD girando, conforme o título. Log abaixo com operações reais e nomes dos arquivos. Barra de progresso por bytes realmente lidos, incluindo BIOS. Não usar temporizador ou progresso inventado. A animação acompanha a atividade; não promete representar acesso físico ao console.
4. Resultado: mídia inspecionada, hashes, avisos e erros compreensíveis. Arquivos legíveis não significam jogo identificado ou compatível. Só habilitar Continuar para execução quando mídia, BIOS aplicável e runtime compatível estiverem prontos. Em caso de erro, oferecer trocar arquivo ou tentar novamente.
5. Partida na mesma janela, sem console ou launcher externo visível. Para CD, preservar inicialização pela BIOS quando suportada pelo runtime.

## Direção visual

Fundo grafite profundo, painéis discretos, tipografia legível e acentos dourados. Identidade de aventura e exploração, sem excesso de efeitos. Layout inicial de referência 1280 × 800, redimensionável e adaptado a DPI. Foco visível em todos os controles; redução de movimento e volume da interface configuráveis. Arte original dos jogos somente quando extraída da mídia ou fornecida com autorização.

## Controles e menu

Notificação no canto ao conectar ou desconectar controle, com nome fornecido pelo dispositivo e som breve na conexão. Deduplicar eventos e permitir silenciar. Enumerar controles já conectados no início. Suportar navegação sem mouse e recuperação depois de desconexão.

ESC abre o menu. Select é um botão original do PC Engine: oferecer uma opção explícita para usar Select como atalho do menu e explicar o conflito; padrão sugerido para controle: manter Select pressionado, com comportamento configurável e testes para evitar comandos acidentais. Ao abrir o menu, suspender entrada de jogo e execução/áudio de forma consistente; restaurar ao fechar.

Configurações previstas:

- Áudio: dispositivo de saída, volume mestre, música/efeitos quando o runtime permitir, volume da interface, mudo e recuperação de dispositivo removido.
- Vídeo: resolução, janela/tela cheia, proporção original/4:3/inteira/esticar, escala inteira, filtro e sincronização. Manter interface legível e não recortar o jogo.
- Controles: jogador/dispositivo, remapeamento, zonas mortas e turbo configurável para botões suportados. Preservar multiplayer dos títulos conforme validação.
- Saves: backup de saves persistentes, slots opcionais de savestate, carregar/salvar e confirmação antes de sobrescrever. Estados devem conter identificação do jogo, revisão e versão do runtime; recusar incompatibilidade.
- Geral: idioma da interface, caminhos da mídia/BIOS, notificações, redução de movimento e restauração dos padrões.

Opções só devem ficar ativas quando realmente implementadas pelo backend. Configurações persistidas por usuário, separadas da mídia, com escrita atômica e versão de esquema.

## Arquitetura prevista

Separar interface, biblioteca/inspeção de mídia, serviços de plataforma e runtime. Uma API de sessão deve expor carregar, iniciar, pausar, retomar, parar, quadro de vídeo, amostras de áudio, entrada, save persistente e estados. Eventos estruturados alimentam a interface, sem interpretar texto de terminal. Leitura e hashing ficam fora da thread de interface, com cancelamento.

A ferramenta inicial `tools/inspect-media.mjs` verifica extensão, presença e tamanho, resolve faixas CUE e produz progresso e hashes reais. O desktop implementa o mesmo fluxo em C#, acrescido de decodificação CHD pelo adaptador `native/chd_bridge.c` e verificação do SHA-1 do payload. Nenhum deles identifica o jogo por catálogo externo ou valida a semântica da BIOS.

## Implementação da interface

WPF/.NET Framework 4.8, compilação local sem SDK adicional, XAML e fotos incorporados no executável. O layout usa uma cena de referência de 1360×768, ampliada/reduzida proporcionalmente; a dimensão excedente acompanha a proporção da janela, com largura de conteúdo limitada para ultrawide. O manifesto declara DPI PerMonitorV2. Textos, foco, margens e imagens escalam juntos, mantendo os scans com sua proporção original. 4K foi verificado por medição de layout, não em um monitor 4K físico.

Fotografias/scans: HuCard USA e capa USA; CD japonês identificado como tal. A foto não determina a região da ROM. Referências e atribuições em `assets/media/SOURCES.md`.

## Etapas e critérios de conclusão

1. **Mídia e inventário:** obter dumps do usuário, região/revisão, hashes, mapa HuC6280, bancos e layout do CD. Investigar código carregado em RAM, rotinas de BIOS, interrupções e comportamento de hardware antes de escolher a estratégia de tradução. Ferramenta estrutural inicial disponível; análise binária pendente.
2. **Interface Windows:** implementar o fluxo visual em janela única, seleção nativa, animações, progresso real, cancelamento e recuperação de erros. Escolher stack depois de uma prova técnica de apresentação de vídeo, áudio e entrada na mesma janela.
3. **Runtime nativo:** análise e tradução do código de cada jogo, modelo de memória e serviços de hardware necessários, incluindo execução de BIOS ou tratamento fiel de suas rotinas. Confirmar viabilidade com trecho executável e comparação com referência antes de prometer jogo completo.
4. **Integração:** vídeo e áudio sincronizados, entrada e multiplayer, menu, dispositivos, notificações, persistência e estados opcionais.
5. **Validação:** comparação com hardware/referência para intro, gameplay, áudio, transições, saves e final; testes de DPI, tela cheia, conexão de controle, troca de dispositivo, arquivos inválidos e sessões longas.
6. **Distribuição:** build reproduzível, pacote Windows e documentação. Distribuir código e recursos próprios; carregar os dados dos jogos e BIOS fornecidos pelo usuário.

## Referência técnica consultada

[Beetle PCE FAST — documentação oficial Libretro](https://docs.libretro.com/library/beetle_pce_fast/) descreve um núcleo de emulação PC Engine/CD, BIOS e formatos suportados. Serve como referência de alternativa e requisitos, não como implementação de recompilação deste projeto.
