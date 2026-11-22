import {recompileBoot} from './recompile-boot.mjs';
import {stat} from 'node:fs/promises';
const [input,output,selected='0']=process.argv.slice(2);
if(!input||!output||(await stat(input)).size!==262144)throw new Error('Esperado snapshot Super CD RAM de 262144 bytes.');
console.log(JSON.stringify(await recompileBoot(input,output,selected.split(',').map(Number),{base:0x0d0000,entry:0x4003})));
