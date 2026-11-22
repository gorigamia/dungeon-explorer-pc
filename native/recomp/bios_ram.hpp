#pragma once
#include "machine.hpp"
namespace de {
// Known Super System Card 3.0 parameterized RAM routines, identified in traces.
// Only these fixed entry points/layouts are accepted; this is not a CPU decoder.
inline bool bios_ram_step(Cpu& c,Machine& m){
 const uint32_t address=c.physical(c.pc);
 if(address==0x1f0286&&m.ram[0x286]==0xe3&&m.ram[0x28d]==0x60){
  auto word=[&](unsigned at){return uint16_t(m.ram[at]|uint16_t(m.ram[at+1])<<8);};
  c.pc=uint16_t(c.pc+7);m.transfer(c,word(0x287),word(0x289),word(0x28b),3);return true;
 }
 if(address==0x1f028e&&m.ram[0x290]==0x60){
  const uint8_t mask=m.ram[0x28f];
  if(m.ram[0x28e]==0x43){c.clear_t();for(int i=0;i<8;i++)if(mask&(1<<i))c.a=c.mpr[i];c.pc+=2;c.tick(4);return true;}
  if(m.ram[0x28e]==0x53){c.clear_t();for(int i=0;i<8;i++)if(mask&(1<<i))c.mpr[i]=c.a;c.pc+=2;c.tick(5);return true;}
 }
 if((address==0x1f028d||address==0x1f0290)&&m.ram[address&8191]==0x60){c.clear_t();m.rts(c);c.tick(7);return true;}
 return false;
}
}
