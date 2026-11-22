import { open, readdir, stat, mkdir, writeFile, readFile } from 'node:fs/promises';
import { createReadStream } from 'node:fs';
import { createHash } from 'node:crypto';
import { resolve, join, extname } from 'node:path';
import { pathToFileURL } from 'node:url';

// CHD v5 layout: https://github.com/mamedev/mame/blob/master/src/lib/util/chd.h
// Header inspection only; does not decode or validate the compressed disc.
export function parseChdHeader(buffer) {
  if (buffer.length < 124 || buffer.toString('ascii', 0, 8) !== 'MComprHD') throw new Error('Cabeçalho CHD ausente ou truncado.');
  if (buffer.readUInt32BE(12) !== 5 || buffer.readUInt32BE(8) !== 124) throw new Error('Somente cabeçalho CHD v5 é suportado.');
  return {
    version: 5,
    codecs: [16, 20, 24, 28].map(offset => buffer.readUInt32BE(offset) === 0 ? null : buffer.toString('ascii', offset, offset + 4)),
    logicalBytes: buffer.readBigUInt64BE(32).toString(),
    hunkBytes: buffer.readUInt32BE(56), unitBytes: buffer.readUInt32BE(60),
    declaredRawSha1: buffer.subarray(64, 84).toString('hex'),
    declaredCombinedSha1: buffer.subarray(84, 104).toString('hex'),
    requiresParent: buffer.subarray(104, 124).some(byte => byte !== 0),
    payloadVerified: false,
  };
}

export async function inventory(folder) {
  const files = [];
  for (const name of (await readdir(folder)).sort()) {
    if (!/Dungeon Explorer|^\[BIOS\]/i.test(name)) continue;
    const path = join(folder, name);
    const info = await stat(path);
    if (!info.isFile()) continue;
    const hash = createHash('sha256');
    for await (const chunk of createReadStream(path)) hash.update(chunk);
    const entry = { name, path, bytes: info.size, sha256: hash.digest('hex'), identityVerified: false };
    if (extname(name).toLowerCase() === '.chd') {
      const handle = await open(path, 'r');
      try {
        const header = Buffer.alloc(124);
        const { bytesRead } = await handle.read(header, 0, 124, 0);
        entry.chd = parseChdHeader(header.subarray(0, bytesRead));
      } finally { await handle.close(); }
    } else if (/Dungeon Explorer.*\.pce$/i.test(name)) {
      const rom = await readFile(path);
      entry.hucard = { bankBytes: 8192, banks: rom.length / 8192, headerlessBySize: rom.length % 8192 === 0 };
    }
    files.push(entry);
  }
  return { source: resolve(folder), generatedAt: new Date().toISOString(), note: 'Nomes fornecidos pelos arquivos; identidade não verificada. Hash CHD refere-se ao contêiner, não às faixas descomprimidas.', files };
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  try {
    if (!process.argv[2] || !process.argv[3]) throw new Error('Uso: node tools/inventory.mjs pasta arquivo-relatorio.json');
    const report = await inventory(resolve(process.argv[2]));
    const output = resolve(process.argv[3]);
    await mkdir(resolve(output, '..'), { recursive: true });
    await writeFile(output, JSON.stringify(report, null, 2) + '\n');
    console.log(`Inventário: ${report.files.length} arquivos. Relatório: ${output}`);
  } catch (error) { console.error(error.message); process.exitCode = 1; }
}
