# Controle original e remapeamento

A aba mostra uma fotografia do NEC PC Engine PI-PD001, com linhas para os comandos, e uma tabela com uma entrada de teclado e uma de controle para cada ação. Teclado e controle podem ser usados no mesmo perfil. O jogador escolhe o dispositivo na lista; USB/Bluetooth não exigem modos diferentes na interface. A disponibilidade depende do suporte do sistema e SDL2 ao dispositivo.

## Funções conferidas nos manuais

| Botão | Dungeon Explorer | Dungeon Explorer II |
| --- | --- | --- |
| Direcional | Mover personagem e navegar | Mover personagem e navegar |
| I | Magia, confirmar e avançar conversa | Magia, confirmar e avançar conversa |
| II | Disparar arma | Atacar, cancelar e acelerar conversa |
| Select | Alternar tipo de magia | Selecionar poção |
| Run | Iniciar e pausar/exibir status | Iniciar, pausar/exibir status e reviver personagem |

Fontes: [manual original de Dungeon Explorer, diagrama de comandos](https://www.tg-16.com/contributors/bernie/Dungeon_Explorer/Dungeon_Explorer.pdf) e [manual original de Dungeon Explorer II, página impressa 8](https://www.tg-16.com/contributors/bernie/Dungeon_Explorer_II/Dungeon_Explorer_II.pdf). Cópia local do segundo em `local/reference/Dungeon-Explorer-II-manual.pdf`.

## Uso

1. Escolha jogo, jogador (1–5) e controle conectado. O teclado continua disponível.
2. Clique na coluna Teclado ou Controle da ação desejada e pressione a entrada.
3. Durante a captura, ESC cancela, Delete remove e o prazo de 15 segundos evita que a tela fique aguardando indefinidamente. Perda de foco ou desconexão cancela a captura do controle.
4. Pressione as entradas: os indicadores da tabela e contornos do esquema acendem. A zona morta inicial dos analógicos é 30%.
5. Perfis são salvos na configuração local, separados por jogo e jogador. Reutilizar uma entrada troca as ações em conflito. Select e Menu podem compartilhar a entrada porque o menu usa pressão longa de 0,7 segundos.

Os modelos conhecidos pelo SDL2 usam os comandos padronizados (A/B, Start/Back e direcional); dispositivos genéricos expõem números de botões/eixos. A captura prefere comandos padronizados quando disponíveis. O dispositivo selecionado é lembrado pelo GUID/caminho; se for desconectado, o perfil é preservado e a lista mostra esse estado. Não há troca silenciosa para outro controle.

As entradas já resolvem para ações do PC Engine na camada `InputProfile.Resolve`. O runtime dos jogos ainda não consome essas ações porque não está implementado. Isso não demonstra fidelidade de gameplay ou multiplayer.

## Dependência e testes

SDL2 2.32.10 x64 oficial, ZIP SHA-256 `6cf9706eefd0a4a06dc764007934d428afaf029fabdd408a9e646048c91e18fb`. `setup-input.ps1` verifica o arquivo antes de extrair. Licença zlib e README acompanham o build local.

`test-desktop.ps1` verifica bindings, conflitos, remoção, persistência, ações opostas, isolamento por jogador e captura WPF sem enviar teclas ao Windows. Um controle virtual SDL2 verifica enumeração, nome, botão, eixo, direcional, soltura e resolução da ação. A interface detectou o dispositivo físico local como Xbox 360 Controller. Transporte Bluetooth e diferentes fabricantes ainda precisam de testes físicos.
