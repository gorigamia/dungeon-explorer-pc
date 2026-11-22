#include "../native/recomp/machine.hpp"
#include "../native/recomp/bios_ram.hpp"
#include <cassert>
#include <iostream>
#include <memory>

int main(){
 de::Cpu c;de::Machine m;m.rom.resize(8192,0xea);c.mpr[0]=255;c.mpr[1]=248;
 m.write(c,0x2000,0x42);assert(m.read(c,0x2000)==0x42);c.mpr[2]=249;assert(m.read(c,0x4000)==0x42);
 c.pc=0xe123;auto stack=c.s;m.call(c,0xe700);assert(c.pc==0xe700&&c.s==uint8_t(stack-2));m.rts(c);assert(c.pc==0xe123&&c.s==stack);
 de::Machine mirror;mirror.rom.resize(393216);mirror.rom[0]=1;mirror.rom[131072]=2;mirror.rom[262144]=3;
 assert(mirror.rom_offset(0x40000)==0&&mirror.rom_offset(0x60000)==131072&&mirror.rom_offset(0x80000)==262144&&mirror.rom_offset(0xe0000)==262144);
 c.a=0x7f;c.p=0;m.binary(c,1,false);assert(c.a==0x80&&(c.p&0xc1)==0xc0);
 c.a=0;c.p=1;m.binary(c,1,true);assert(c.a==0xff&&(c.p&1)==0);
 bool trapped=false;c.x=0x10;m.ram[0x10]=0x7f;c.a=0x42;c.p=32;m.binary(c,1,false);assert(m.ram[0x10]==0x80&&c.a==0x42&&(c.p&0xe0)==0xc0);
 c.p=32;m.logical(c,3,0);assert(m.ram[0x10]==0x83&&c.a==0x42&&!(c.p&32));c.p=0x14;
 auto bcd=[](unsigned n){return uint8_t((n/10)*16+n%10);};
 for(int a=0;a<100;a++)for(int b=0;b<100;b++)for(int carry=0;carry<2;carry++)for(int sub=0;sub<2;sub++){
  c.a=bcd(a);c.p=uint8_t(8|64|carry);int result=sub?a-b-(1-carry):a+b+carry;m.binary(c,bcd(b),sub!=0);
  assert(c.a==bcd(unsigned((result+100)%100)));assert(bool(c.p&1)==(sub?result>=0:result>=100));assert(bool(c.p&2)==(c.a==0));assert(c.p&64);
 }
 c.p=0x14;
 for(int i=0;i<5;i++)m.write(c,uint16_t(0x2010+i),uint8_t(i+1));
 m.transfer(c,0x2010,0x2020,5,0);assert(m.read(c,0x2024)==5);
 m.transfer(c,0x2014,0x2034,5,1);assert(m.read(c,0x2030)==1&&m.read(c,0x2034)==5);
 m.transfer(c,0x2010,0x2040,5,2);assert(m.read(c,0x2040)==5);
 m.transfer(c,0x2010,0x2050,5,3);assert(m.read(c,0x2050)==5&&m.read(c,0x2051)==4);
 m.transfer(c,0x2010,0x2060,5,4);assert(m.read(c,0x2064)==1&&m.read(c,0x2063)==2);
 m.video.vdc_write(0,0);m.video.vdc_write(2,255);m.video.vdc_write(3,255);
 m.video.vdc_write(0,2);m.video.vdc_write(2,0x34);m.video.vdc_write(3,0x12);assert(m.video.vram[32767]==0&&m.video.registers[0]==0);
 m.video.vdc_write(2,0x78);m.video.vdc_write(3,0x56);assert(m.video.vram[0]==0x5678&&m.video.registers[0]==1);
 m.video.vram[1]=0xabcd;m.video.vdc_write(0,1);m.video.vdc_write(2,1);assert(m.video.vdc_read(2)==0xcd);
 assert(m.video.vdc_read(3)==0xab&&m.video.registers[1]==1);m.video.vdc_write(0,2);m.video.vdc_read(3);assert(m.video.registers[1]==2);
 m.video.vce_write(2,255);m.video.vce_write(3,1);m.video.vce_write(4,255);m.video.vce_write(5,1);assert(m.video.palette[511]==511&&m.video.palette_index==0);
 trapped=false;try{m.read(c,0x1800);}catch(const de::Stop& e){trapped=e.category=="hardware_pending";}assert(trapped);
 de::Cpu zero;zero.fast=true;zero.mpr.fill(248);auto before=zero.cycles;m.transfer(zero,0x2000,0x2000,0);assert(zero.cycles-before==17+6*65536);
 de::Timer timer;timer.write(0,0);timer.write(1,1);timer.advance(1023);assert(!timer.pending);timer.advance(1);assert(timer.pending&&timer.expirations==1&&timer.remaining==1024);timer.acknowledge();assert(!timer.pending&&timer.enabled);
 de::Psg sound;sound.write(1,255);sound.write(0,0);sound.write(5,255);sound.write(4,223);sound.write(6,31);sound.advance(715909);assert(sound.audio.size()>9590&&sound.audio.size()<9610);assert(sound.audio[0]>0&&sound.audio[0]==sound.audio[1]);
 de::Psg noise;noise.write(0,4);noise.write(4,128);noise.write(7,159);noise.sample(64);assert(noise.voices[4].lfsr==249699); // maximum noise rate: one PSG tick, not 64
 de::InputPort port;port.players[0]=8;port.write(3);port.write(1);port.write(0);assert((port.read(false,false)&15)==7);port.write(1);assert(port.player==1);port.write(3);assert(port.player==0&&(port.read(false,false)&15)==0);
 de::CdRegisters disc;disc.read_sector=[](uint32_t lba,uint8_t* out){if(lba!=123)return false;for(unsigned i=0;i<2048;i++)out[i]=uint8_t(i);return true;};
 disc.write(13,128);assert(disc.read(13)==128);disc.write(13,0);assert(disc.read(13)==0&&disc.read(12)==1);
 disc.write(8,255);disc.write(9,255);disc.write(13,3);disc.write(10,99);disc.write(10,42);disc.write(10,43);
 disc.write(13,8);assert(disc.read(10)==0&&disc.read(10)==0&&disc.read(10)==42&&disc.read(10)==43); // dummy accesses and 16-bit wrap
 disc.adpcm_ram[0]=0x70;disc.write(8,0);disc.write(9,0);disc.write(13,24);disc.write(14,15);disc.write(13,64);
 assert(disc.read(12)==8);disc.adpcm_phase=1;assert(disc.adpcm_sample()==240&&disc.adpcm_index==8);
 disc.adpcm_phase=1;assert(disc.adpcm_sample()==272&&disc.adpcm_index==7&&disc.read(12)==1&&(disc.interrupts&8));
 disc.write(13,0);assert(!(disc.interrupts&12));
 disc.write(0,0);for(uint8_t b:std::array<uint8_t,6>{8,0,0,123,1,0}){assert(disc.read(0)==0xd0);disc.write(1,b);disc.write(2,0xc0);assert(!(disc.read(0)&64));disc.write(2,0x40);}
 assert(disc.read(0)==0xc8&&disc.irq_pending());for(unsigned i=0;i<2048;i++)assert(disc.read(8)==uint8_t(i));assert(disc.bytes==2048&&disc.sectors==1&&disc.read(0)==0xd8);
 disc.write(2,0xa0);disc.write(2,0x20);assert(disc.read(0)==0xf8);disc.write(2,0xa0);disc.write(2,0x20);assert(disc.read(0)==0);
 disc.toc={{0,false},{3590,true}};disc.leadout=20000;disc.write(0,0);
 for(uint8_t b:std::array<uint8_t,10>{0xde,2,2,0,0,0,0,0,0,0}){disc.write(1,b);disc.write(2,128);disc.write(2,0);}
 assert(disc.read(8)==0&&disc.read(8)==0x49&&disc.read(8)==0x65&&disc.read(8)==4&&disc.read(0)==0xd8);
 auto finish_status=[&](){assert(disc.phase==de::CdRegisters::Phase::Status);disc.write(2,128);disc.write(2,0);assert(disc.phase==de::CdRegisters::Phase::Message);disc.write(2,128);disc.write(2,0);assert(disc.phase==de::CdRegisters::Phase::Idle&&!(disc.interrupts&32));};
 disc.write(0,0);assert(disc.phase==de::CdRegisters::Phase::Status&&disc.command[0]==0xde);finish_status();
 disc.write(0,0);for(uint8_t b:std::array<uint8_t,6>{8,0,0,123,1,0}){disc.write(1,b);disc.write(2,128);disc.write(2,0);}
 disc.adpcm_write=65530;disc.write(11,2);assert(disc.read(12)&4);disc.advance(100000);
 assert(!(disc.read(11)&3)&&disc.phase==de::CdRegisters::Phase::Status&&disc.adpcm_write==2042);
 for(unsigned i=0;i<2048;i++)assert(disc.adpcm_ram[uint16_t(65530+i)]==uint8_t(i));
 disc.read_audio=[](uint32_t lba,int16_t* out){if(lba!=0)return false;for(unsigned i=0;i<588;i++){out[i*2]=int16_t(i*10);out[i*2+1]=int16_t(-int(i)*10);}return true;};
 disc.toc={{0,false}};disc.leadout=1;
 auto cd_command=[&](std::array<uint8_t,10> command){if(disc.phase==de::CdRegisters::Phase::Status)finish_status();disc.write(0,0);for(auto b:command){disc.write(1,b);disc.write(2,128);disc.write(2,0);}};
 cd_command({0xd8,1,1,0,0,0,0,0,0,0x80});assert(disc.cdda_state==2&&disc.cdda_lba==0);
 assert(disc.cdda_sample()[0]==0);auto interpolated=disc.cdda_sample();assert(interpolated[0]==9&&interpolated[1]==-9);
 cd_command({0xda,0,0,0,0,0,0,0,0,0});auto paused=disc.cdda_index;for(int i=0;i<20;i++)assert(disc.cdda_sample()[0]==0);assert(disc.cdda_index==paused);
 cd_command({0xd9,2,0xaa,0,0,0,0,0,0,0x80});for(int i=0;i<641;i++)disc.cdda_sample();assert(disc.cdda_state==0&&(disc.interrupts&32));
 cd_command({0xd8,1,1,0,0,0,0,0,0,0x80});cd_command({0xd9,1,0xaa,0,0,0,0,0,0,0x80});for(int i=0;i<1300;i++)disc.cdda_sample();assert(disc.cdda_state==2&&disc.cdda_lba<1);
 disc.write(4,2);assert(disc.cdda_state==0);
 disc.write(15,13);for(int i=0;i<72000;i++)disc.cdda_sample();assert(disc.cdda_gain.value==0&&disc.adpcm_gain.value==1);
 disc.write(15,0);for(int i=0;i<4800;i++)disc.cdda_sample();assert(disc.cdda_gain.value==1&&disc.adpcm_gain.value==1);
 disc.write(15,10);for(int i=0;i<240000;i++)disc.cdda_sample();assert(disc.adpcm_gain.value==0&&disc.cdda_gain.value==1);
 de::Cpu cd_cpu;cd_cpu.mpr[0]=255;auto cd_machine=std::make_unique<de::Machine>();cd_machine->cd=true;assert(cd_machine->read(cd_cpu,0x18c5)==0x55&&cd_machine->read(cd_cpu,0x18c6)==0xaa&&cd_machine->read(cd_cpu,0x18c7)==3);
 c.mpr[1]=248;c.pc=0x228e;c.a=104;m.ram[0x28e]=0x53;m.ram[0x28f]=4;m.ram[0x290]=0x60;assert(de::bios_ram_step(c,m)&&c.mpr[2]==104&&c.pc==0x2290);
 c.pc=0x228e;c.a=0;m.ram[0x28e]=0x43;assert(de::bios_ram_step(c,m)&&c.a==104);
 // A raster write replaces the current background row. It must not add the
 // screen Y again, and the counter must advance without changing BYR itself.
 de::VideoRegisters raster;raster.registers[5]=128;raster.registers[11]=0;raster.registers[13]=7;
 raster.palette[1]=7;raster.palette[2]=56;
 raster.vram[0]=0x100;raster.vram[0x1000]=0x0080;raster.vram[0x1001]=0x8000;
 raster.advance(455*2);assert(raster.drawing[0]==raster.rgb(1));
 raster.advance(455);assert(raster.drawing[512]==raster.rgb(2));
 raster.vdc_write(0,8);raster.vdc_write(2,0);raster.vdc_write(3,0);
 raster.advance(455);assert(raster.drawing[1024]==raster.rgb(1));
 raster.advance(455);assert(raster.drawing[1536]==raster.rgb(2)&&raster.registers[8]==0);
 de::VideoRegisters satTiming;satTiming.registers[5]=8;satTiming.registers[13]=1;satTiming.registers[15]=17;
 satTiming.advance(455*4);assert((satTiming.vdc_read(0)&40)==32);satTiming.advance(455*3);assert(!(satTiming.status&8));satTiming.advance(455);assert((satTiming.vdc_read(0)&40)==8);
 de::VideoRegisters gated;gated.registers[6]=64;gated.registers[13]=1;gated.registers[15]=16;gated.advance(455*8);assert(gated.status==0);
 gated.vdc_write(0,18);gated.vdc_write(2,0);gated.vdc_write(3,0);assert(gated.status==0);
 gated.registers[15]=2;gated.vdc_write(3,0);assert(gated.status==16);
 assert(gated.vdc_read(0x101)==0&&gated.status==16); // II reads the unused mirrored VDC port as a zero byte when clearing the BAT
 std::cout<<"PASS: CPU/BCD, BIOS RAM routines, CD sector transfer/TOC, Super System Card identification, VRAM, raster and PSG.\n";
}
