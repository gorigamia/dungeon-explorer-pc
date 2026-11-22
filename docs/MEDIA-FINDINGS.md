# Inventário inicial — 1 de novembro de 2026

Pasta fornecida pelo usuário: `E:\ROMS\PCE`. Leitura realizada sem modificar os arquivos de origem. Inventário completo com hashes SHA-256 em `local/media-inventory.json`.

| Arquivo | Tamanho | Observação |
| --- | ---: | --- |
| Dungeon Explorer (USA).pce | 393216 bytes | 48 bancos de 8 KiB por tamanho |
| Dungeon Explorer (Japan).pce | 393216 bytes | 48 bancos de 8 KiB por tamanho |
| Dungeon Explorer II (USA).chd | 389046423 bytes | Cabeçalho CHD v5 |
| Dungeon Explorer II (Japan).chd | 387590820 bytes | Cabeçalho CHD v5 |

Regiões e títulos acima são os nomes dos arquivos, ainda não confirmados contra um catálogo de dumps. Começar a análise pela edição USA, mantendo a japonesa como variante separada.

Os dois CHDs declaram codecs `cdlz`, `cdzl`, `cdfl`, unidades de 2448 bytes e blocos de 19584 bytes. Não declaram dependência de CHD pai. Isso não verifica a integridade do payload nem descreve a divisão de faixas. `chdman` não foi encontrado no PATH; próximo passo de mídia: disponibilizar um decodificador CHD, verificar o disco e extrair/inventariar as faixas para análise de código e áudio.

Foram encontradas oito BIOS em ZIP. Duas versões 3.0 foram extraídas para uso local, sem incluir no código-fonte:

- `local/bios/syscard3-japan.pce`: MD5 `38179df8f4ac870017db21ebcbf53114`.
- `local/bios/syscard3-usa.pce`: MD5 `0754f903b52e3b3342202bdafb13efa5`.

## Verificação posterior dos CDs

Foi compilado o libchdr, commit `47d794151b2b64f6aba60304e6480f4f5a2bc24b`, e integrado via DLL ao desktop. Todos os blocos de ambos os discos foram descomprimidos e seus SHA-1 dos dados conferidos com os cabeçalhos:

- USA: `8bde93146fea3f454d6dd14d9984348256603a15` — confere.
- Japão: `b7cbfe2579758e055470f68fa6df47eb24095e8c` — confere.

Cada disco contém 34 faixas: duas `MODE1_RAW` (2 e 34) e 32 de áudio. Metadados de tamanho e pregap estão em `local/desktop-checks.log`. A integridade dos dados foi conferida contra o hash declarado; o hash combinado de metadados e um catálogo externo ainda não foram verificados.

Nenhum desses resultados comprova que os jogos já executam ou que a recompilação é viável. A análise HuC6280 e a implementação de runtime permanecem pendentes.

Formato de cabeçalho consultado: [MAME — chd.h](https://github.com/mamedev/mame/blob/master/src/lib/util/chd.h).
