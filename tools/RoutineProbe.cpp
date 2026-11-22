#include "../native/recomp/machine.hpp"
#include <memory>
#include <fstream>
#include <iostream>
namespace code {
#include "cd-translated.hpp"
}
int main(int argc,char** argv){
 if(argc!=2)return 2;auto machine=std::make_unique<de::Machine>();auto& m=*machine;de::Cpu c;m.cd=true;
 std::ifstream input(argv[1],std::ios::binary);input.read(reinterpret_cast<char*>(m.cd_ram.data()),m.cd_ram.size());if(!input)return 2;
 c.mpr={255,248,104,105,106,111,112,0};c.fast=true;c.pc=0xdead;m.call(c,0x8d9d);
 m.ram[0x3b]=3;m.ram[0x3c]=5;m.ram[0x39]=12;m.video.registers[5]=0xcc;
 try{while(c.pc!=0xdead&&c.instructions<10000)code::translated_step(c,m);}
 catch(const de::Stop& e){std::cerr<<e.what()<<" address="<<std::hex<<e.address<<" pc="<<c.pc<<'\n';return 1;}
 std::cout<<"PC="<<std::hex<<c.pc<<" first="<<m.video.vram[643]<<" second="<<m.video.vram[707]<<" next="<<m.video.vram[644]<<" P="<<unsigned(c.p)<<" MARR="<<m.video.registers[1]<<" MAWR="<<m.video.registers[0]<<" steps="<<std::dec<<c.instructions<<'\n';
 return c.pc==0xdead&&m.video.vram[643]==0xc000&&m.video.vram[707]==0xc010&&(c.p&1)?0:1;
}
