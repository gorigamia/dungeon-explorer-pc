import { createReadStream } from 'node:fs';
import { readFile, stat, realpath } from 'node:fs/promises';
import { resolve, dirname, extname } from 'node:path';
import { createHash } from 'node:crypto';
import { pathToFileURL } from 'node:url';

export async function inspectMedia({ game, media, bios, signal }, emit = () => {}) {
  if (!['1', '2'].includes(String(game))) throw new Error('Escolha --game 1 ou 2.');
  if (!media) throw new Error('Informe --media com o caminho da mídia.');
  const cd = String(game) === '2';
  const source = resolve(media);
  if (extname(source).toLowerCase() !== (cd ? '.cue' : '.pce')) {
    throw new Error(cd ? 'Selecione um CUE com suas faixas disponíveis.' : 'Selecione um arquivo HuCard .pce.');
  }
  if (cd && !bios) throw new Error('Dungeon Explorer II exige selecionar a BIOS com --bios.');
  const paths = [source];
  if (cd) {
    const cueInfo = await stat(source);
    if (!cueInfo.isFile() || cueInfo.size > 1024 * 1024) throw new Error('CUE inválido ou maior que 1 MiB.');
    const cue = await readFile(source, 'utf8');
    const tracks = [...cue.matchAll(/^\s*FILE\s+(?:"([^"\r\n]+)"|([^\s]+))\s+(\S+)\s*$/gmi)];
    if (!tracks.length) throw new Error('O CUE não contém declarações FILE reconhecidas.');
    for (const track of tracks) {
      if (!['BINARY', 'WAVE'].includes(track[3].toUpperCase())) throw new Error(`Tipo de faixa ainda não suportado: ${track[3]}`);
      paths.push(resolve(dirname(source), track[1] ?? track[2]));
    }
    paths.push(resolve(bios));
  }
  const files = [];
  const seen = new Set();
  for (const path of paths) {
    signal?.throwIfAborted();
    const canonical = await realpath(path);
    if (seen.has(canonical)) continue;
    seen.add(canonical);
    const info = await stat(canonical);
    if (!info.isFile() || info.size === 0) throw new Error(`Arquivo vazio ou inválido: ${canonical}`);
    files.push({ path: canonical, size: info.size });
  }
  const total = files.reduce((sum, file) => sum + file.size, 0);
  let loaded = 0;
  emit({ type: 'start', total, files: files.length });
  for (const file of files) {
    signal?.throwIfAborted();
    emit({ type: 'file', ...file });
    const hash = createHash('sha256');
    let bytes = 0;
    for await (const chunk of createReadStream(file.path, { highWaterMark: 1024 * 1024, signal })) {
      bytes += chunk.length;
      if (bytes > file.size) throw new Error(`Arquivo mudou durante a leitura: ${file.path}`);
      hash.update(chunk);
      loaded += chunk.length;
      emit({ type: 'progress', path: file.path, loaded, total, percent: Math.floor(loaded / total * 100) });
    }
    if (bytes !== file.size) throw new Error(`Arquivo mudou durante a leitura: ${file.path}`);
    file.sha256 = hash.digest('hex');
    emit({ type: 'hashed', ...file });
  }
  const result = { type: 'complete', game: String(game), files, total, identityVerified: false, runtimeReady: false };
  emit(result);
  return result;
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  const options = {};
  try {
    for (let index = 2; index < process.argv.length; index += 2) {
      const key = process.argv[index];
      if (!['--game', '--media', '--bios'].includes(key) || !process.argv[index + 1]) throw new Error('Uso: --game 1|2 --media caminho [--bios caminho]');
      options[key.slice(2)] = process.argv[index + 1];
    }
    await inspectMedia(options, event => process.stdout.write(`${JSON.stringify(event)}\n`));
  } catch (error) {
    process.stderr.write(`${JSON.stringify({ type: 'error', message: error.message })}\n`);
    process.exitCode = 1;
  }
}
