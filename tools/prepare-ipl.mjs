import { readFile,writeFile,mkdir } from 'node:fs/promises';
import { resolve,join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { createHash } from 'node:crypto';
import { recompileBoot } from './recompile-boot.mjs';

export function locateIpl(track) {
 const signature=Buffer.from('PC Engine CD-ROM SYSTEM');
 const candidates=[];
 for(let offset=32;offset+128<track.length;offset+=2048)if(track.subarray(offset,offset+signature.length).equals(signature))candidates.push(offset-32);
 if(candidates.length!==1)throw new Error('Esperado exatamente um cabeçalho IPL alinhado ao setor.');
 const headerOffset=candidates[0],h=track.subarray(headerOffset,headerOffset+128);
 const record=h.readUIntBE(0,3),sectors=h[3],load=h.readUInt16LE(4),entry=h.readUInt16LE(6);
 const recordZero=headerOffset/2048-1,start=(recordZero+record)*2048,length=sectors*2048;
 if(recordZero<0||!sectors||start<0||start+length>track.length)throw new Error('Extensão IPL fora da faixa.');
 if(load<0x2000||load+length>0x4000||entry<load||entry>=load+length)throw new Error('Este diagnóstico suporta somente IPL inteiramente em WRAM.');
 if(h[13]!==0)throw new Error('Opening mode IPL requer implementação adicional.');
 return {headerSector:headerOffset/2048,recordZero,record,sectors,load,entry,mpr:[255,248,...h.subarray(8,13),0],physical:0x1f0000+(load&8191),payload:Buffer.from(track.subarray(start,start+length))};
}
export async function prepareIpl(trackPath,outDirectory) {
 const track=await readFile(trackPath),ipl=locateIpl(track);await mkdir(outDirectory,{recursive:true});
 const payload=join(outDirectory,'ipl-program.bin');await writeFile(payload,ipl.payload);
 await recompileBoot(payload,join(outDirectory,'translated.hpp'),[0],{base:ipl.physical,entry:ipl.entry});
 await writeFile(join(outDirectory,'ipl-layout.hpp'),`constexpr uint16_t ipl_load=${ipl.load},ipl_entry=${ipl.entry};\nconstexpr uint8_t ipl_mpr[8]={${ipl.mpr.join(',')}};\n`);
 const report={...ipl,payload:undefined,trackSha256:createHash('sha256').update(track).digest('hex'),payloadSha256:createHash('sha256').update(ipl.payload).digest('hex'),biosHandoffValidated:false};
 await writeFile(join(outDirectory,'ipl.json'),JSON.stringify(report,null,2)+'\n');return report;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href){try{console.log(JSON.stringify(await prepareIpl(process.argv[2],process.argv[3])));}catch(e){console.error(e.message);process.exitCode=1;}}
