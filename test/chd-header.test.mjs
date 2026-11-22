import test from 'node:test';
import assert from 'node:assert/strict';
import { parseChdHeader } from '../tools/inventory.mjs';

test('CHD v5: lê inteiros big-endian sem alegar verificação do disco', () => {
  const header = Buffer.alloc(124);
  header.write('MComprHD');
  header.writeUInt32BE(124, 8);
  header.writeUInt32BE(5, 12);
  header.write('cdlz', 16);
  header.writeBigUInt64BE(9007199254740993n, 32);
  header.writeUInt32BE(19584, 56);
  header.writeUInt32BE(2448, 60);
  const result = parseChdHeader(header);
  assert.equal(result.logicalBytes, '9007199254740993');
  assert.deepEqual(result.codecs, ['cdlz', null, null, null]);
  assert.equal(result.unitBytes, 2448);
  assert.equal(result.payloadVerified, false);
  assert.equal(result.requiresParent, false);
  header[104] = 1;
  assert.equal(parseChdHeader(header).requiresParent, true);
});

test('CHD: rejeita truncamento, assinatura inválida e versão não implementada', () => {
  assert.throws(() => parseChdHeader(Buffer.alloc(12)), /truncado/);
  assert.throws(() => parseChdHeader(Buffer.alloc(124)), /ausente/);
  const header = Buffer.alloc(124);
  header.write('MComprHD');
  header.writeUInt32BE(4, 12);
  assert.throws(() => parseChdHeader(header), /v5/);
});
