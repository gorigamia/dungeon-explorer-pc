import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { resolve, dirname } from 'node:path';
import { createHash } from 'node:crypto';
import { pathToFileURL } from 'node:url';

// Experimental ahead-of-time translation. Every supported instruction becomes
// C++ statements at build time. There is no HuC6280 opcode interpreter fallback.
export function translateInstruction(rom, offset) {
 const opcode=rom[offset], byte=rom[offset+1], word=byte | rom[offset+2]<<8;
 const out=(length,code,cycles=2)=>({length,code,cycles});
 const group=opcode&0xe0, mode=opcode&0x1f;
 const modes={1:[2,`m.zpword(c,uint8_t(${byte}+c.x))`,7],5:[2,`0x2000|${byte}`,4],9:[2,null,2],13:[3,`${word}`,5],17:[2,`uint16_t(m.zpword(c,${byte})+c.y)`,7],18:[2,`m.zpword(c,${byte})`,7],21:[2,`0x2000|uint8_t(${byte}+c.x)`,4],25:[3,`uint16_t(${word}+c.y)`,5],29:[3,`uint16_t(${word}+c.x)`,5]};
 if(mode in modes && opcode!==0x89) {
  const [len,addr,cycles]=modes[mode];const value=addr?`m.read(c,${addr})`:`${byte}`;
  if(group===0x80)return out(len,`c.clear_t();m.write(c,${addr},c.a);`,cycles);
  if(group===0xa0)return out(len,`c.a=${value};c.nz(c.a);`,cycles);
  if(group===0xc0)return out(len,`c.compare(c.a,${value});`,cycles);
  if(group===0x60||group===0xe0)return out(len,`m.binary(c,${value},${group===0xe0});`,cycles);
  return out(len,`m.logical(c,${value},${group===0?0:group===0x20?1:2});`,cycles);
 }
 if([0x0a,0x2a,0x4a,0x6a].includes(opcode))return out(1,`c.a=m.shift(c,c.a,${[0x0a,0x2a,0x4a,0x6a].indexOf(opcode)});`);
 if([6,14,22,30].includes(mode)&&[0,0x20,0x40,0x60,0xc0,0xe0].includes(group)) {
  const absolute=mode===14||mode===30,indexed=mode===22||mode===30;
  const address=absolute?`uint16_t(${word}${indexed?'+c.x':''})`:`0x2000|uint8_t(${byte}${indexed?'+c.x':''})`;
  const code=group===0xc0||group===0xe0?`value=uint8_t(value+(${group===0xc0?-1:1}));c.nz(value);`:`value=m.shift(c,value,${group>>5});`;
  return out(absolute?3:2,`uint16_t address=${address};uint8_t value=m.read(c,address);${code}m.write(c,address,value);`,absolute?7:6);
 }
 if([0x03,0x13,0x23].includes(opcode))return out(2,`c.clear_t();m.vdc_direct(${opcode===3?0:opcode===0x13?2:3},${byte});`,5);
 if([0x02,0x22,0x42].includes(opcode)) { const [a,b]=opcode===2?['x','y']:opcode===0x22?['a','x']:['a','y'];return out(1,`c.clear_t();uint8_t temp=c.${a};c.${a}=c.${b};c.${b}=temp;`,3); }
 if(opcode===0x58)return out(1,'c.clear_t();c.p&=~4;c.irq_delay=2;');
 if(opcode===0x28)return out(1,'c.p=uint8_t(m.pop(c)|16);c.irq_delay=2;',4);
 if(opcode===0x40)return out(1,'c.p=uint8_t(m.pop(c)|16);uint8_t low=m.pop(c);uint8_t high=m.pop(c);c.pc=uint16_t(low|(uint16_t(high)<<8));c.irq_delay=2;',7);
 if([0x83,0x93,0xa3,0xb3].includes(opcode)) {
  const abs=opcode===0x93||opcode===0xb3,index=opcode===0xa3||opcode===0xb3;
  const address=abs?`uint16_t(${rom[offset+2]|rom[offset+3]<<8}${index?'+c.x':''})`:`0x2000|uint8_t(${rom[offset+2]}${index?'+c.x':''})`;
  return out(abs?4:3,`uint8_t value=m.read(c,${address});c.p=uint8_t((c.p&~0xe2)|(value&0xc0)|((value&${byte})==0?2:0));`,abs?8:7);
 }
 if((opcode&15)===15) {
  const bit=(opcode>>4)&7,set=opcode>=0x80,displacement=rom[offset+2]<128?rom[offset+2]:rom[offset+2]-256;
  return out(3,`c.clear_t();if(${set?'':'!'}(m.read(c,0x2000|${byte})&${1<<bit})){c.pc=uint16_t(c.pc+(${displacement}));extra=2;}`,6);
 }
 if([0x24,0x2c,0x34,0x3c,0x89].includes(opcode)) {
  const absolute=opcode===0x2c||opcode===0x3c;
  const value=opcode===0x89?`${byte}`:absolute?`m.read(c,uint16_t(${word}${opcode===0x3c?'+c.x':''}))`:`m.read(c,0x2000|uint8_t(${byte}${opcode===0x34?'+c.x':''}))`;
  return out(absolute?3:2,`uint8_t value=${value};c.p=uint8_t((c.p&~0xe2)|(value&0xc0)|((c.a&value)==0?2:0));`,opcode===0x89?2:absolute?5:4);
 }
 const immediate={0xa9:'a',0xa2:'x',0xa0:'y'};
 if(opcode in immediate) return out(2,`c.${immediate[opcode]}=${byte};c.nz(c.${immediate[opcode]});`);
 if([0xb4,0xb6,0xbc,0xbe].includes(opcode)) {
  const abs=opcode===0xbc||opcode===0xbe,reg=opcode===0xb4||opcode===0xbc?'y':'x',index=reg==='y'?'x':'y';
  return out(abs?3:2,`c.${reg}=m.read(c,${abs?`uint16_t(${word}+c.${index})`:`0x2000|uint8_t(${byte}+c.${index})`});c.nz(c.${reg});`,abs?5:4);
 }
 if(opcode===0x94||opcode===0x96)return out(2,`c.clear_t();m.write(c,0x2000|uint8_t(${byte}+c.${opcode===0x94?'x':'y'}),c.${opcode===0x94?'y':'x'});`,4);
 const loads={0xad:['a',`m.read(c,${word})`,5],0xae:['x',`m.read(c,${word})`,5],0xac:['y',`m.read(c,${word})`,5],0xa5:['a',`m.read(c,0x2000|${byte})`,4],0xa6:['x',`m.read(c,0x2000|${byte})`,4],0xa4:['y',`m.read(c,0x2000|${byte})`,4],0xbd:['a',`m.read(c,uint16_t(${word}+c.x))`,5],0xb9:['a',`m.read(c,uint16_t(${word}+c.y))`,5]};
 if(opcode in loads){const [reg,expr,cycles]=loads[opcode];return out([0xa5,0xa6,0xa4].includes(opcode)?2:3,`c.${reg}=${expr};c.nz(c.${reg});`,cycles);}
 const stores={0x8d:['a',`${word}`,3,5],0x8e:['x',`${word}`,3,5],0x8c:['y',`${word}`,3,5],0x85:['a',`0x2000|${byte}`,2,4],0x86:['x',`0x2000|${byte}`,2,4],0x84:['y',`0x2000|${byte}`,2,4],0x9c:['0',`${word}`,3,5],0x64:['0',`0x2000|${byte}`,2,4],0x74:['0',`0x2000|uint8_t(${byte}+c.x)`,2,4],0x9e:['0',`uint16_t(${word}+c.x)`,3,5],0x9d:['a',`uint16_t(${word}+c.x)`,3,5],0x99:['a',`uint16_t(${word}+c.y)`,3,5]};
 if(opcode in stores){const [reg,addr,len,cy]=stores[opcode];return out(len,`c.clear_t();m.write(c,${addr},${reg==='0'?'0':'c.'+reg});`,cy);}
 const moves={0xaa:['x','a'],0xa8:['y','a'],0x8a:['a','x'],0x98:['a','y'],0xba:['x','s']};
 if(opcode in moves){const [to,from]=moves[opcode];return out(1,`c.${to}=c.${from};c.nz(c.${to});`);}
 const inc={0x1a:['a',1],0x3a:['a',-1],0xe8:['x',1],0xca:['x',-1],0xc8:['y',1],0x88:['y',-1]};
 if(opcode in inc){const [reg,delta]=inc[opcode];return out(1,`c.${reg}=uint8_t(c.${reg}+(${delta}));c.nz(c.${reg});`);}
 const branches={0xf0:'c.p&2',0xd0:'!(c.p&2)',0x10:'!(c.p&128)',0x30:'c.p&128',0x90:'!(c.p&1)',0xb0:'c.p&1',0x50:'!(c.p&64)',0x70:'c.p&64',0x80:'true'};
 if(opcode in branches){const displacement=byte<128?byte:byte-256;return out(2,`c.clear_t();if(${branches[opcode]}){c.pc=uint16_t(c.pc+(${displacement}));extra=2;}`);}
 if([0xc9,0xe0,0xc0].includes(opcode))return out(2,`c.compare(c.${opcode===0xc9?'a':opcode===0xe0?'x':'y'},${byte});`);
 if([0xc4,0xcc,0xe4,0xec].includes(opcode)){const abs=opcode===0xcc||opcode===0xec;return out(abs?3:2,`c.compare(c.${opcode<0xe0?'y':'x'},m.read(c,${abs?word:`0x2000|${byte}`}));`,abs?5:4);}
 if([0x29,0x09,0x49].includes(opcode))return out(2,`m.logical(c,${byte},${opcode===0x09?0:opcode===0x29?1:2});`);
 if(opcode===0x0d||opcode===0x2d)return out(3,`m.logical(c,m.read(c,${word}),${opcode===0x0d?0:1});`,5);
 if(opcode===0x69||opcode===0xe9)return out(2,`m.binary(c,${byte},${opcode===0xe9});`);
 if(opcode===0x65||opcode===0xe5)return out(2,`m.binary(c,m.read(c,0x2000|${byte}),${opcode===0xe5});`,4);
 if(opcode===0x53)return out(2,`c.clear_t();for(int i=0;i<8;i++)if(${byte}&(1<<i))c.mpr[i]=c.a;`,5);
 if(opcode===0x43)return out(2,`c.clear_t();for(int i=0;i<8;i++)if(${byte}&(1<<i))c.a=c.mpr[i];`,4);
 if([0x73,0xc3,0xd3,0xe3,0xf3].includes(opcode))return out(7,`m.transfer(c,${word},${rom[offset+3]|rom[offset+4]<<8},${rom[offset+5]|rom[offset+6]<<8},${[0x73,0xc3,0xd3,0xe3,0xf3].indexOf(opcode)});`,0);
 if(opcode===0x4c)return out(3,`c.clear_t();c.pc=${word};`,4);
 if(opcode===0x6c||opcode===0x7c)return out(3,`c.clear_t();c.pc=m.word(c,uint16_t(${word}${opcode===0x7c?'+c.x':''}));`,7);
 if(opcode===0x20)return out(3,`c.clear_t();m.call(c,${word});`,7);
 if(opcode===0x44)return out(2,`c.clear_t();m.call(c,uint16_t(c.pc+(${byte<128?byte:byte-256})));`,8);
 if(opcode===0x60)return out(1,`c.clear_t();m.rts(c);`,7);
 const stack={0x48:['push','a'],0xda:['push','x'],0x5a:['push','y'],0x08:['push','p'],0x68:['pop','a'],0xfa:['pop','x'],0x7a:['pop','y']};
 if(opcode in stack){const [op,reg]=stack[opcode];return out(1,op==='push'?`c.clear_t();m.push(c,c.${reg});`:`c.${reg}=m.pop(c);c.nz(c.${reg});`,op==='push'?3:4);}
 const flags={0x78:'c.p|=4;',0xd8:'c.p&=~8;',0x18:'c.p&=~1;',0x38:'c.p|=1;',0xb8:'c.p&=~64;',0xf8:'c.p|=8;'};
 if(opcode in flags)return out(1,`c.clear_t();${flags[opcode]}`);
 if(opcode===0x9a)return out(1,'c.clear_t();c.s=c.x;');
 if((opcode&15)===7) {
  const bit=(opcode>>4)&7,set=opcode>=0x80;
  return out(2,`c.clear_t();uint8_t value=m.read(c,0x2000|${byte});m.write(c,0x2000|${byte},uint8_t(value${set?'|':'&~'}${1<<bit}));`,7);
 }
 if([0x04,0x0c,0x14,0x1c].includes(opcode)) {
  const absolute=opcode===0x0c||opcode===0x1c, address=absolute?`${word}`:`0x2000|${byte}`, reset=opcode===0x14||opcode===0x1c;
  return out(absolute?3:2,`uint8_t value=m.read(c,${address});uint8_t test=uint8_t(value${reset?'&uint8_t(~c.a)':'|c.a'});c.p=uint8_t((c.p&~0xe2)|(value&0xc0)|(test==0?2:0));m.write(c,${address},uint8_t(value${reset?'&uint8_t(~c.a)':'|c.a'}));`,absolute?7:6);
 }
 if(opcode===0xea)return out(1,'c.clear_t();');
 if(opcode===0xf4)return out(1,'c.p|=32;');
 if(opcode===0x54||opcode===0xd4)return out(1,`c.tick(3);c.fast=${opcode===0xd4};`,0);
 if([0x62,0x82,0xc2].includes(opcode))return out(1,`c.clear_t();c.${opcode===0x62?'a':opcode===0x82?'x':'y'}=0;`);
 return null;
}

export async function recompileBoot(input, output, banks=[0], options={}) {
 const rom=await readFile(input);const base=options.base??0;
 if(!rom.length||(!base&&(rom.length<8192||rom.length%8192)))throw new Error('Esperado arquivo sem cabeçalho e múltiplo de 8 KiB.');
 let fnv=14695981039346656037n;for(const byte of rom)fnv=BigInt.asUintN(64,(fnv^BigInt(byte))*1099511628211n);
 const lines=['// Generated locally from user-supplied media. Do not distribute this file.','#pragma once',`constexpr uint64_t expected_fingerprint=0x${fnv.toString(16)}ull;`,`constexpr size_t expected_size=${rom.length};`];
 // Bound optimizer work per function. One enormous switch makes optimized
 // builds disproportionately expensive as more ROM banks are translated.
 const chunks=new Map();
 let translated=0;
 for(const bank of banks){if(!Number.isInteger(bank)||bank<0||bank*8192>=rom.length)throw new Error('Banco inválido.');for(let o=bank*8192;o<Math.min((bank+1)*8192,rom.length);o++){
  const ins=translateInstruction(rom,o);if(!ins||o+ins.length>rom.length||options.skipOffsets?.has(o))continue;
  const cdRam=base>=0x0d0000&&base<0x110000;
  let guard=base?`if(${[...rom.subarray(o,o+ins.length)].map((byte,i)=>`${cdRam?'m.cd_ram':'m.ram'}[${cdRam?base+o+i-0x0d0000:(base+o+i)&8191}]!=${byte}`).join('||')})throw de::Stop("code_changed","RAM code differs from AOT input",${base+o});`:'';
  if(base&&o%8192+ins.length>8192)guard+=`if(${Array.from({length:ins.length-1},(_,i)=>`c.physical(uint16_t(c.pc+${i+1}))!=${base+o+i+1}`).join('||')})throw de::Stop("translation_pending","cross-page RAM instruction has different bank mapping",${base+o});`;
  if(!base&&o%8192+ins.length>8192)guard+=`if(${Array.from({length:ins.length-1},(_,i)=>`m.rom_offset(c.physical(uint16_t(c.pc+${i+1})))!=${o+i+1}`).join('||')})throw de::Stop("translation_pending","cross-page instruction has different bank mapping",${o});`;
  const chunk=(base+o)>>>8;if(!chunks.has(chunk))chunks.set(chunk,[]);
  translated++;chunks.get(chunk).push(`case ${base+o}:{${guard}c.pc=uint16_t(c.pc+${ins.length});${ins.code}${ins.cycles?`c.tick(${ins.cycles}+extra);`:''}return;}`);
 }}
 for(const [chunk,cases] of chunks){
  lines.push(`[[gnu::noinline]] inline void translated_chunk_${chunk}(de::Cpu& c,de::Machine& m,uint32_t address){uint64_t extra=0;switch(address){`,...cases,'default:throw de::Stop("translation_pending","instruction address not translated",address);}}');
 }
 lines.push('inline void translated_step(de::Cpu& c,de::Machine& m){const uint32_t address=m.code_address(c);switch(address>>8){');
 for(const chunk of chunks.keys())lines.push(`case ${chunk}:translated_chunk_${chunk}(c,m,address);return;`);
 lines.push('default:throw de::Stop("translation_pending","instruction address not translated",address);}}');
 await mkdir(dirname(resolve(output)),{recursive:true});await writeFile(output,lines.join('\n'));
 const report={input:resolve(input),sha256:createHash('sha256').update(rom).digest('hex'),reset:options.entry??rom.readUInt16LE(0x1ffe),base,banks,translatedOffsets:translated,gamePlayable:false,scope:'experimental boot instructions; unsupported hardware stops explicitly'};
 await writeFile(output+'.json',JSON.stringify(report,null,2)+'\n');return report;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href){try{if(!process.argv[2]||!process.argv[3])throw new Error('Uso: node tools/recompile-boot.mjs ROM saída.hpp [bancos separados por vírgula]');console.log(JSON.stringify(await recompileBoot(process.argv[2],process.argv[3],(process.argv[4]??'0').split(',').map(Number))));}catch(error){console.error(error.message);process.exitCode=1;}}
