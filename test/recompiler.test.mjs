import test from 'node:test';
import assert from 'node:assert/strict';
import { mkdtemp,mkdir,writeFile,readdir,unlink,rmdir } from 'node:fs/promises';
import { join,resolve } from 'node:path';
import { spawnSync } from 'node:child_process';
import { recompileBoot } from '../tools/recompile-boot.mjs';
import { locateIpl } from '../tools/prepare-ipl.mjs';

test('native AOT fixture: flags, loop, stack, hardware stop and wrong-source guard', async t=>{
 if(spawnSync('clang++',['--version']).error){t.skip('clang++ indisponível');return;}
 const checksRoot=resolve('local/recomp/checks');await mkdir(checksRoot,{recursive:true});
 const directory=await mkdtemp(join(checksRoot,'de-aot-test-'));
 try {
  const rom=Buffer.alloc(8192,0xea);
  Buffer.from('78d8a9ff5301a9f85302a97f1869018510a203cad0fda9fe38e90185112040e1ad0018','hex').copy(rom);
  Buffer.from([0xe8,0xe8,0x60]).copy(rom,320);rom.writeUInt16LE(0xe000,8190);
  const media=join(directory,'fixture.pce');await writeFile(media,rom);
  await recompileBoot(media,join(directory,'translated.hpp'));
  const executable=join(directory,'aot-check.exe');
  const compiled=spawnSync('clang++',['-std=c++17','-O0','-I',directory,resolve('native/recomp/boot_runner.cpp'),'-o',executable],{encoding:'utf8',timeout:120000});
  assert.equal(compiled.status,0,compiled.stderr);
  const run=spawnSync(executable,[media],{encoding:'utf8',timeout:10000});assert.equal(run.status,0,run.stderr);
  const result=JSON.parse(run.stdout);assert.equal(result.reason,'hardware_pending');
  assert.equal(result.a,253);assert.equal(result.x,2);assert.equal(result.p,0x15);assert.equal(result.s,255);
  assert.equal(result.mpr[0],255);assert.equal(result.mpr[1],248);assert.equal(result.gamePlayable,false);
  rom[80]^=1;await writeFile(media,rom);
  const wrong=spawnSync(executable,[media],{encoding:'utf8',timeout:10000});assert.equal(wrong.status,2);assert.match(wrong.stderr,/differs/);
 } finally {for(const name of await readdir(directory))await unlink(join(directory,name));await rmdir(directory);}
});

test('AOT RAM variants accept known layouts and reject changed code without executing it',async t=>{
 if(spawnSync('clang++',['--version']).error){t.skip('clang++ indisponível');return;}
 const root=resolve('local/recomp/checks');await mkdir(root,{recursive:true});const directory=await mkdtemp(join(root,'ram-variants-'));
 try{
  const inputs=[];for(const value of [17,34]){const bytes=Buffer.alloc(8192);bytes[0]=0xa9;bytes[1]=value;bytes[2]=0x60;const path=join(directory,`ram-${value}.bin`);await writeFile(path,bytes);inputs.push(path);}
  const header=join(directory,'variants.hpp');const generated=spawnSync(process.execPath,[resolve('tools/prepare-ram-variants.mjs'),header,...inputs],{encoding:'utf8'});assert.equal(generated.status,0,generated.stderr);
  const source=join(directory,'check.cpp');await writeFile(source,`#include "${resolve('native/recomp/machine.hpp').replaceAll('\\','/')}"
namespace image {
#include "variants.hpp"
}
int main(){de::Machine m;de::Cpu c;c.mpr.fill(248);m.ram[0]=0xa9;m.ram[2]=0x60;
for(int value:{17,34}){c.pc=0x2000;m.ram[1]=value;image::translated_step(c,m);if(c.a!=value||c.pc!=0x2002)return 1;}
c.pc=0x2100;m.call(c,0x2002);image::translated_step(c,m);if(c.pc!=0x2100)return 4; // shared RTS exists only in the first variant
c.pc=0x2000;m.ram[1]=99;auto cycles=c.cycles;try{image::translated_step(c,m);return 2;}catch(const de::Stop& e){if(e.category!="code_changed"||c.pc!=0x2000||c.cycles!=cycles)return 3;}return 0;}`);
  const executable=join(directory,'check.exe');const compiled=spawnSync('clang++',['-std=c++17','-O1',source,'-o',executable],{encoding:'utf8',timeout:120000});assert.equal(compiled.status,0,compiled.stderr);
  const run=spawnSync(executable,[],{encoding:'utf8',timeout:10000});assert.equal(run.status,0,run.stderr);
 }finally{for(const name of await readdir(directory))await unlink(join(directory,name));await rmdir(directory);}
});

function trackFixture(){
 const track=Buffer.alloc(4*2048),header=track.subarray(2048,2176);
 header.writeUIntBE(2,0,3);header[3]=1;header.writeUInt16LE(0x3000,4);header.writeUInt16LE(0x3003,6);
 Buffer.from([0,1,2,3,4]).copy(header,8);header.write('PC Engine CD-ROM SYSTEM',32);track.fill(0xea,4096,6144);return track;
}
test('IPL: record addressing, WRAM load, entry and MPR',()=>{
 const result=locateIpl(trackFixture());assert.equal(result.headerSector,1);assert.equal(result.recordZero,0);
 assert.equal(result.payload.length,2048);assert.equal(result.payload[0],0xea);assert.equal(result.physical,0x1f1000);
 assert.equal(result.entry,0x3003);assert.deepEqual(result.mpr,[255,248,0,1,2,3,4,0]);
});
test('IPL: rejects ambiguous signatures, invalid lengths and unsupported loads',()=>{
 let track=trackFixture();track.write('PC Engine CD-ROM SYSTEM',3*2048+32);assert.throws(()=>locateIpl(track),/exatamente/);
 track=trackFixture();track[2048+3]=0;assert.throws(()=>locateIpl(track),/Extensão/);
 track=trackFixture();track.writeUInt16LE(0xa000,2048+4);assert.throws(()=>locateIpl(track),/WRAM/);
});
