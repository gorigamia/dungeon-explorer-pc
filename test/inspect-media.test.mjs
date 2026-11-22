import test from 'node:test';
import assert from 'node:assert/strict';
import { mkdtemp, writeFile, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { createHash } from 'node:crypto';
import { inspectMedia } from '../tools/inspect-media.mjs';

async function fixture(run) {
  const folder = await mkdtemp(join(tmpdir(), 'de-media-'));
  try { await run(folder); } finally { await rm(folder, { recursive: true, force: true }); }
}

test('HuCard: hash correto, progresso real e identidade não presumida', () => fixture(async folder => {
  const media = join(folder, 'test.pce');
  const data = Buffer.alloc(1500000, 123);
  await writeFile(media, data);
  const events = [];
  const result = await inspectMedia({ game: 1, media }, event => events.push(event));
  assert.equal(result.files[0].sha256, createHash('sha256').update(data).digest('hex'));
  assert.equal(result.total, data.length);
  assert.equal(result.identityVerified, false);
  assert.equal(result.runtimeReady, false);
  const progress = events.filter(event => event.type === 'progress');
  assert.equal(progress.at(-1).percent, 100);
  assert.ok(progress.every((event, index) => !index || event.loaded >= progress[index - 1].loaded));
}));

test('CD: resolve nomes com espaços, deduplica faixas e exige BIOS', () => fixture(async folder => {
  const media = join(folder, 'disc.cue');
  await writeFile(media, 'FILE "disc track.bin" BINARY\n TRACK 01 MODE1/2352\nFILE "disc track.bin" BINARY\n TRACK 02 AUDIO\n');
  await writeFile(join(folder, 'disc track.bin'), Buffer.alloc(2352));
  const bios = join(folder, 'syscard3.pce');
  await writeFile(bios, Buffer.alloc(8192));
  await assert.rejects(inspectMedia({ game: 2, media }), /BIOS/);
  const result = await inspectMedia({ game: 2, media, bios });
  assert.equal(result.files.length, 3);
}));

test('não conclui inspeção quando uma faixa falta', () => fixture(async folder => {
  const media = join(folder, 'disc.cue');
  await writeFile(media, 'FILE "missing.bin" BINARY\n');
  const events = [];
  await assert.rejects(inspectMedia({ game: 2, media, bios: join(folder, 'bios.pce') }, event => events.push(event)), /ENOENT/);
  assert.equal(events.some(event => event.type === 'complete'), false);
}));

test('cancelamento interrompe antes de emitir conclusão', () => fixture(async folder => {
  const media = join(folder, 'test.pce');
  await writeFile(media, Buffer.alloc(8192));
  const controller = new AbortController();
  controller.abort();
  await assert.rejects(inspectMedia({ game: 1, media, signal: controller.signal }), { name: 'AbortError' });
}));
