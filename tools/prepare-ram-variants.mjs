import {readFile,writeFile} from 'node:fs/promises';
import {basename} from 'node:path';
import {recompileBoot,translateInstruction} from './recompile-boot.mjs';
const [output,...snapshots]=process.argv.slice(2);
const cd=snapshots[0]==='--cd';if(cd)snapshots.shift();
const size=cd?262144:8192,base=cd?0x0d0000:0x1f0000;
let banks=cd?[0,1,2,3,4,5,6,7]:[0];
if(snapshots[0]?.startsWith('--banks='))banks=snapshots.shift().substring(8).split(',').map(Number);
if(!banks.length||banks.some(b=>!Number.isInteger(b)||b<0||b*8192>=size))throw new Error('Banco de código inválido.');
if(!output||!snapshots.length)throw new Error('Esperado destino e snapshots WRAM.');
const lines=['// Locally generated AOT variants. No runtime opcode decoding.','#pragma once','#include <cstring>'];
function literal(name,bytes){
 lines.push(`const char ${name}[] =`);
 for(let at=0;at<bytes.length;at+=1024)lines.push('"'+[...bytes.subarray(at,at+1024)].map(b=>'\\'+b.toString(8).padStart(3,'0')).join('')+'"');
 lines.push(';');
}
const known=new Map();
for(let i=0;i<snapshots.length;i++){
 const bytes=await readFile(snapshots[i]);if(bytes.length!==size)throw new Error('Tamanho de snapshot inválido.');
 const name=`${output}.variant${i}.hpp`;
 const skipOffsets=new Set(),lengths=Buffer.alloc(size);
 for(const bank of banks)for(let o=bank*8192;o<Math.min(size,(bank+1)*8192);o++){
  const ins=translateInstruction(bytes,o);if(!ins||o+ins.length>size)continue;
  const key=o+':'+bytes.subarray(o,o+ins.length).toString('hex');
  if(known.has(key))skipOffsets.add(o);else{known.set(key,true);lengths[o]=ins.length;}
 }
 await recompileBoot(snapshots[i],name,banks,{base,entry:0,skipOffsets});
 lines.push(`namespace variant${i} {`,`#include "${basename(name)}"`,'}');
 literal(`variant${i}_bytes`,bytes);literal(`variant${i}_lengths`,lengths);
}
lines.push(`inline bool matches(de::Cpu& c,de::Machine& m,const char* bytes,const char* lengths){const uint32_t address=c.physical(c.pc);if(address<${base}||address>=${base+size})return false;unsigned offset=address-${base},length=uint8_t(lengths[offset]);if(!length||offset+length>${size})return false;for(unsigned i=1;i<length;i++)if(c.physical(uint16_t(c.pc+i))!=address+i)return false;return std::memcmp(m.${cd?'cd_ram':'ram'}.data()+offset,bytes+offset,length)==0;}`);
lines.push('inline void translated_step(de::Cpu& c,de::Machine& m){');
for(let i=0;i<snapshots.length;i++)lines.push(`if(matches(c,m,variant${i}_bytes,variant${i}_lengths)){variant${i}::translated_step(c,m);return;}`);
lines.push('throw de::Stop("code_changed","No AOT RAM variant matches current instruction bytes",c.physical(c.pc));}');
await writeFile(output,lines.join('\n'));
