import {recompileBoot} from './recompile-boot.mjs';
import {stat} from 'node:fs/promises';
const [input,output]=process.argv.slice(2);
if(!input||!output||(await stat(input)).size!==8192)throw new Error('Esperado snapshot WRAM de 8192 bytes e destino do cabeçalho.');
console.log(JSON.stringify(await recompileBoot(input,output,[0],{base:0x1f0000})));
