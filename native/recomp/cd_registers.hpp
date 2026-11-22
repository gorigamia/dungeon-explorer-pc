#pragma once
#include <array>
#include <vector>
#include <functional>
#include <stdexcept>
#include <string>
#include <algorithm>
#include <cstdint>
#include <cstdlib>
#include <iostream>
namespace de {
// Hardware services only. BIOS and game code remain separately AOT translated.
struct CdRegisters {
 enum class Phase { Idle,Command,Data,Status,Message };
 Phase phase=Phase::Idle;
 bool request=false,ack=false,bram_locked=true,bram_dirty=false;
 uint8_t data=0,mask=0,interrupts=0,reset=0,control=0,bram_status=0,adpcm_rate=0;
 std::array<uint8_t,2048> bram{};
 std::vector<uint8_t> adpcm_ram=std::vector<uint8_t>(65536);
 uint16_t adpcm_latch=0,adpcm_read=0,adpcm_write=0,adpcm_length=0;
 uint8_t adpcm_control=0,adpcm_dma=0,adpcm_read_delay=0,adpcm_write_delay=0;
 uint64_t dma_clock=0;bool dma_started=false,adpcm_playing=false;
 uint32_t adpcm_remaining=0;uint16_t adpcm_start=0;bool adpcm_low=false;
 int adpcm_signal=0,adpcm_index=0;double adpcm_phase=0;
 void advance(uint64_t clocks){
  if(!(adpcm_dma&3)){dma_clock=0;return;}
  dma_clock+=clocks*153600;
  while(dma_clock>=7159090){dma_clock-=7159090;
   if(phase==Phase::Data&&request&&!ack){adpcm_ram[adpcm_write++]=data;bytes++;dma_started=true;next();}
   else if(dma_started){adpcm_dma&=uint8_t(~3);dma_clock=0;break;}
  }
 }
 int adpcm_sample(){
  if(!adpcm_playing)return 0;
  adpcm_phase+=32000.0/(16-adpcm_rate)/48000;
  static constexpr int steps[]={16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,1552};
  static constexpr int shift[]={-1,-1,-1,-1,2,4,6,8};
  while(adpcm_phase>=1&&adpcm_playing){adpcm_phase-=1;
   unsigned nibble=adpcm_low?adpcm_ram[adpcm_read]&15:adpcm_ram[adpcm_read]>>4;
   int step=steps[adpcm_index],delta=(step>>3)+((nibble&1)?step>>2:0)+((nibble&2)?step>>1:0)+((nibble&4)?step:0);
   adpcm_signal=std::clamp(adpcm_signal+((nibble&8)?-delta:delta),-2048,2047);
   adpcm_index=std::clamp(adpcm_index+shift[nibble&7],0,48);
   if(adpcm_low)++adpcm_read;adpcm_low=!adpcm_low;
   if(--adpcm_remaining==0){if(adpcm_control&32){adpcm_read=adpcm_start;adpcm_remaining=(uint32_t(adpcm_length)+1)*2;adpcm_low=false;}else{adpcm_playing=false;adpcm_control&=uint8_t(~96);interrupts|=8;}}
  }
  return adpcm_signal*8; // 12-bit decoder, half gain into each stereo output.
 }
 std::vector<uint8_t> command,payload;
 size_t cursor=0;uint64_t commands=0,sectors=0,bytes=0;
 std::function<bool(uint32_t,uint8_t*)> read_sector;
 std::function<bool(uint32_t,int16_t*)> read_audio;
 std::array<int16_t,1176> cdda_buffer{};std::array<int,2> cdda_output{};
 uint32_t cdda_start=0,cdda_lba=0,cdda_end=0,cdda_cached=UINT32_MAX,cdda_phase=0,cdda_index=0;
 uint8_t cdda_state=0,cdda_mode=0;
 struct Gain {double value=1,target=1,step=0;unsigned remaining=0;void ramp(double from,double to,unsigned samples){value=from;target=to;remaining=samples;step=(to-from)/samples;}void tick(){if(remaining){value+=step;if(!--remaining)value=target;}}};
 Gain cdda_gain,adpcm_gain;uint8_t fade_control=0;
 void fade(uint8_t value){
  if(value==fade_control)return;
  switch(value&15){
   case 0:cdda_gain.ramp(0,1,4800);adpcm_gain.ramp(0,1,4800);break;
   case 1:cdda_gain.ramp(0,1,4800);break;
   case 8:case 12:cdda_gain.ramp(1,0,72000);adpcm_gain.ramp(0,1,4800);break;
   case 9:cdda_gain.ramp(1,0,240000);break;
   case 10:adpcm_gain.ramp(1,0,240000);break;
   case 13:cdda_gain.ramp(1,0,72000);break;
   case 14:adpcm_gain.ramp(1,0,72000);break;
   default:throw std::runtime_error("CD audio fader mode pending");
  }fade_control=value;
 }
 uint32_t audio_address(){
  switch(command[9]&0xc0){
   case 0:return (uint32_t(command[3])<<16)|(uint32_t(command[4])<<8)|command[5];
   case 0x40:{uint32_t value=decimal(command[2])*4500+decimal(command[3])*75+decimal(command[4]);if(value<150)throw std::runtime_error("Invalid CD audio MSF address");return value-150;}
   case 0x80:{if(command[2]==0xaa)return leadout;unsigned track=decimal(command[2]);if(!track||track>toc.size())throw std::runtime_error("Invalid CD audio track");return toc[track-1].start;}
  }throw std::runtime_error("CD audio address mode pending");
 }
 std::array<int,2> cdda_sample(){
  cdda_gain.tick();adpcm_gain.tick();
  if(cdda_state!=2){cdda_output={0,0};return cdda_output;}
  if(cdda_lba>=cdda_end){if(cdda_mode==1){cdda_lba=cdda_start;cdda_index=cdda_phase=0;cdda_cached=UINT32_MAX;}else{cdda_state=0;if(cdda_mode==2)interrupts|=0x20;cdda_output={0,0};return cdda_output;}}
  if(cdda_cached!=cdda_lba){if(!read_audio||!read_audio(cdda_lba,cdda_buffer.data()))throw std::runtime_error("CD-DA playback requested a non-audio sector");cdda_cached=cdda_lba;}
  for(unsigned ch=0;ch<2;ch++){int current=cdda_buffer[cdda_index*2+ch],next=cdda_buffer[std::min(cdda_index+1,587u)*2+ch];cdda_output[ch]=current+int(int64_t(next-current)*cdda_phase/48000);}
  cdda_phase+=44100;if(cdda_phase>=48000){cdda_phase-=48000;if(++cdda_index==588){cdda_index=0;++cdda_lba;}}
  return cdda_output;
 }
 struct Track {uint32_t start;bool data;};std::vector<Track> toc;uint32_t leadout=0,last_lba=0;
 static uint8_t bcd(unsigned value){return uint8_t((value/10)*16+value%10);}
 static unsigned decimal(uint8_t value){return (value>>4)*10+(value&15);}
 void msf(uint32_t lba){lba+=150;payload.push_back(bcd(lba/4500));payload.push_back(bcd((lba/75)%60));payload.push_back(bcd(lba%75));}
 void send_payload(){cursor=0;phase=Phase::Data;request=true;data=payload[0];interrupts|=0x40;}
 bool irq_pending()const{return (mask&interrupts&0x7c)!=0;}
 void status(uint8_t value=0){phase=Phase::Status;request=true;data=value;}
  void execute(){
   commands++;
   if(std::getenv("DE_CD_TRACE")){
    std::cerr<<"CD cmd #"<<commands<<':';for(auto byte:command)std::cerr<<' '<<std::hex<<unsigned(byte);std::cerr<<std::dec<<" state="<<int(cdda_state)<<" control="<<int(adpcm_control)<<'\n';
   }
   if(command[0]==0){status(read_sector?0:1);return;}
   if(command[0]==0xff){status(1);return;}
  if(command[0]==0xd8){
   if(!read_audio){status(1);return;}uint32_t start=audio_address();if(start>=leadout){status(1);return;}
   cdda_start=cdda_lba=start;cdda_end=leadout;cdda_index=cdda_phase=0;cdda_cached=UINT32_MAX;cdda_mode=(command[1]&2)?2:3;cdda_state=(command[1]&3)?2:1;
   if(cdda_state==1)interrupts|=0x20;status();return;
  }
  if(command[0]==0xd9){cdda_end=audio_address();cdda_mode=command[1]&3;if(cdda_mode&&(!read_audio||cdda_end<=cdda_lba||cdda_end>leadout)){status(1);return;}cdda_state=cdda_mode?2:0;status();return;}
  if(command[0]==0xda){if(!cdda_state){status(1);return;}cdda_state=1;status();return;}
  if(command[0]==0xdd){
   if(toc.empty()){status(1);return;}unsigned track=0;while(track+1<toc.size()&&toc[track+1].start<=cdda_lba)++track;
   payload={uint8_t(cdda_state==2?0:cdda_state==1?2:3),uint8_t(toc[track].data?0x41:1),bcd(track+1),1};
   uint32_t relative=cdda_lba>=toc[track].start?cdda_lba-toc[track].start:0;payload.push_back(bcd(relative/4500));payload.push_back(bcd((relative/75)%60));payload.push_back(bcd(relative%75));msf(cdda_lba);send_payload();return;
  }
  if(command[0]==8){
   cdda_state=0;cdda_output={0,0};
   uint32_t lba=(uint32_t(command[1]&31)<<16)|(uint32_t(command[2])<<8)|command[3];
   last_lba=lba;
   unsigned count=command[4]?command[4]:256;payload.resize(count*2048);cursor=0;
   for(unsigned i=0;i<count;i++)if(!read_sector||!read_sector(lba+i,payload.data()+i*2048)){payload.clear();status(1);return;}
   sectors+=count;send_payload();return;
  }
  if(command[0]==0xde){
   if(toc.empty()||!read_sector){status(1);return;}payload.clear();
   if(command[1]==0){payload={1,bcd(unsigned(toc.size()))};}
   else if(command[1]==1)msf(leadout);
   else if(command[1]==2){unsigned number=decimal(command[2]);if(command[2]==0xaa){msf(leadout);payload.push_back(4);}else if(number>=1&&number<=toc.size()){msf(toc[number-1].start);payload.push_back(toc[number-1].data?4:0);}else{status(1);return;}}
   else throw std::runtime_error("CD directory mode pending");
   send_payload();return;
  }
  throw std::runtime_error("CD command not implemented: "+std::to_string(command[0]));
 }
 void next(){
   if(phase==Phase::Command){unsigned length=command.empty()?6:command[0]==0xff?1:command[0]>=0xd8?10:6;if(command.size()==length)execute();else request=true;}
  else if(phase==Phase::Data){if(++cursor<payload.size()){data=payload[cursor];request=true;}else{interrupts=uint8_t((interrupts&~0x40)|0x20);status();}}
  else if(phase==Phase::Status){phase=Phase::Message;data=0;request=true;}
  else if(phase==Phase::Message){phase=Phase::Idle;request=false;interrupts&=uint8_t(~0x20);}
 }
  uint8_t read(unsigned reg){
   if(commands>=28&&std::getenv("DE_CD_TRACE"))std::cerr<<"CDR "<<(reg&15)<<" ack="<<int(ack)<<" req="<<int(request)<<" phase="<<int(phase)<<'\n';
   switch(reg&15){
   case 0:return uint8_t((control&7)|(phase==Phase::Idle?0:0x80)|(request?0x40:0)|(phase==Phase::Message?0x20:0)|((phase==Phase::Command||phase==Phase::Status||phase==Phase::Message)?0x10:0)|((phase==Phase::Data||phase==Phase::Status||phase==Phase::Message)?8:0));
   case 1:return data;
   case 2:return mask;
   case 3:{bram_locked=true;uint8_t result=interrupts&0x6e;interrupts^=2;return result;}
   case 4:return reset;
   case 5:case 6:return uint8_t(cdda_output[(interrupts&2)?0:1]>>((reg&15)==6?8:0));
   case 7:return uint8_t((bram_status&127)|(bram_locked?0:128));
   case 8:{uint8_t result=data;if(phase==Phase::Data&&request&&!ack){bytes++;next();}return result;}
   case 10:if(adpcm_read_delay){--adpcm_read_delay;return 0;}return adpcm_ram[adpcm_read++];
   case 11:return adpcm_dma;
   case 12:return uint8_t((adpcm_playing?8:1)|((adpcm_dma&3)&&!dma_started?4:0));
   case 13:return adpcm_control;
   default:throw std::runtime_error("CD/ADPCM register read pending: "+std::to_string(reg&15));
  }
 }
  void write(unsigned reg,uint8_t value){
   if(commands>=28&&std::getenv("DE_CD_TRACE"))std::cerr<<"CDW "<<(reg&15)<<"="<<unsigned(value)<<" ack="<<int(ack)<<" req="<<int(request)<<" phase="<<int(phase)<<'\n';
   switch(reg&15){
   case 0:
    control=value;adpcm_dma&=uint8_t(~3);dma_clock=0;interrupts&=uint8_t(~0x70);
    // SEL only selects an idle target. Software also writes this port to
    // acknowledge IRQs while BSY is asserted; that must preserve the transfer.
    if(phase==Phase::Idle){phase=Phase::Command;request=true;command.clear();}
    return;
   case 1:data=value;return;
   case 2:{bool next_ack=value&128;mask=value;if(next_ack&&!ack&&request){if(phase==Phase::Command)command.push_back(data);request=false;}else if(!next_ack&&ack&&!request)next();ack=next_ack;return;}
   case 4:reset=value;if(value&2){phase=Phase::Idle;request=ack=false;interrupts=0;cdda_state=0;cdda_output={0,0};command.clear();payload.clear();}return;
   case 7:bram_status=value;if(value&128)bram_locked=false;return;
   case 8:adpcm_latch=uint16_t((adpcm_latch&0xff00)|value);return;
   case 9:adpcm_latch=uint16_t((adpcm_latch&255)|(uint16_t(value)<<8));return;
   case 10:if(adpcm_write_delay)--adpcm_write_delay;else adpcm_ram[adpcm_write++]=value;return;
   case 14:adpcm_rate=value&15;return;
   case 11:adpcm_dma=value;dma_clock=0;dma_started=false;return;
   case 13:
    if((adpcm_control&128)&&!(value&128)){adpcm_read=adpcm_write=0;adpcm_read_delay=adpcm_write_delay=0;adpcm_signal=adpcm_index=0;adpcm_phase=0;adpcm_low=false;adpcm_playing=false;}
    interrupts&=uint8_t(~12);
    if((value&64)&&!(adpcm_control&64)){adpcm_start=adpcm_read;adpcm_remaining=(uint32_t(adpcm_length)+1)*2;adpcm_low=false;adpcm_playing=true;}
    else if(!(value&64)){adpcm_playing=false;adpcm_signal=adpcm_index=0;}
    if(value&16)adpcm_length=adpcm_latch;
    if(value&8){adpcm_read=adpcm_latch;adpcm_read_delay=2;}
    if(value&2){adpcm_write=adpcm_latch;adpcm_write_delay=value&1;}
    adpcm_control=value;return;
   case 15:fade(value);return;
  }
  throw std::runtime_error("CD/ADPCM register write pending: "+std::to_string(reg&15)+" value="+std::to_string(value));
 }
};
}
