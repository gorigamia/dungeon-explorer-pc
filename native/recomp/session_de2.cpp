#include "machine.hpp"
#include "../de_portable.h"
#include "bios_ram.hpp"
#include "disc_image.hpp"
#include "bram_store.hpp"
#include <iterator>
#include <memory>
#include <cstring>
namespace bios {
#include "translated.hpp"
}
namespace ram_code {
#include "ram-translated.hpp"
}
namespace cd_code {
#include "cd-translated.hpp"
}
#define API extern "C" DE_EXPORT
struct FrameInfo {uint32_t width,height;uint64_t frames,clocks,instructions;uint32_t audio_count;};
struct Session {std::unique_ptr<de::DiscImage> disc;std::unique_ptr<de::BramStore> backup;de::Machine machine;de::Cpu cpu;std::string error;bool stopped=false;};
static thread_local std::string create_error;
API Session* de_runtime_open(const de_path_char* disc_path,const de_path_char* bios_path,const de_path_char* backup_path){
 try{
  auto session=std::make_unique<Session>();auto& m=session->machine;
  std::ifstream input(de_path_of(bios_path),std::ios::binary);if(!input)throw std::runtime_error("Cannot open System Card BIOS");
  m.rom.assign(std::istreambuf_iterator<char>(input),{});
  if(m.rom.size()!=bios::expected_size||de::fingerprint(m.rom)!=bios::expected_fingerprint)throw std::runtime_error("This native build requires Super System Card 3.0 USA");
  session->disc=std::make_unique<de::DiscImage>(disc_path);
  const std::array<uint8_t,20> expected={0x8b,0xde,0x93,0x14,0x6f,0xea,0x3f,0x45,0x4d,0x6d,0xd1,0x4d,0x99,0x84,0x34,0x82,0x56,0x60,0x3a,0x15};
  if(session->disc->sha1!=expected)throw std::runtime_error("This native build requires the analyzed Dungeon Explorer II USA disc");
  m.cd=true;m.drive.toc=session->disc->toc;m.drive.leadout=session->disc->leadout;
  Session* owner=session.get();m.drive.read_sector=[owner](uint32_t lba,uint8_t* out){return owner->disc->read_sector(lba,out);};
  m.drive.read_audio=[owner](uint32_t lba,int16_t* out){return owner->disc->read_audio(lba,out);};
  session->backup=std::make_unique<de::BramStore>(backup_path);session->backup->load(m.drive);
  session->cpu.pc=uint16_t(m.rom[8190]|uint16_t(m.rom[8191])<<8);return session.release();
 }catch(const std::exception& e){create_error=e.what();return nullptr;}
}
API const char* de_runtime_error(Session* session){return session?session->error.c_str():create_error.c_str();}
API int de_runtime_dump(Session* session,const de_path_char* prefix){
 if(!session||!prefix)return -1;
  try{std::filesystem::path path(prefix);auto write=[&](const de_path_char* suffix,const auto& bytes){auto output=path;output+=suffix;std::ofstream stream(output,std::ios::binary);stream.write(reinterpret_cast<const char*>(bytes.data()),bytes.size()*sizeof(*bytes.data()));if(!stream)throw std::runtime_error("Cannot write diagnostic snapshot");};auto& m=session->machine;write(DE_LITERAL("-wram.bin"),m.ram);write(DE_LITERAL("-cdram.bin"),m.cd_ram);write(DE_LITERAL("-vram.bin"),m.video.vram);write(DE_LITERAL("-palette.bin"),m.video.palette);auto state_path=path;state_path+=DE_LITERAL("-state.txt");std::ofstream state(state_path);state<<"pc="<<session->cpu.pc<<" last_pc="<<session->cpu.last_pc<<" instructions="<<session->cpu.instructions<<" frames="<<m.video.frames<<"\n";state<<"vram_writes="<<m.video.vram_writes<<" palette_writes="<<m.video.palette_writes<<"\n";return 0;}catch(...){return -1;}
}
API void de_runtime_close(Session* session){if(session){try{session->backup->flush(session->machine.drive);}catch(...){}delete session;}}
API int de_runtime_frame(Session* session,const uint8_t* input,uint32_t* pixels,uint32_t capacity,int16_t* audio,uint32_t audio_capacity,FrameInfo* info){
 if(!session||!input||!pixels||!audio||!info||session->stopped)return -1;
 try{
  auto& m=session->machine;auto& c=session->cpu;std::copy(input,input+5,m.input.players.begin());uint64_t target=m.video.frames+1,budget=c.instructions+2000000;
  while(m.video.frames<target){
   if(c.instructions>=budget)throw std::runtime_error("Native II runtime did not reach the next frame");c.last_pc=c.pc;uint32_t address=c.physical(c.pc);
   if(address>=0x0d0000&&address<0x110000)cd_code::translated_step(c,m);
   else if(address>=0x1f0000&&address<0x1f2000){if(!de::bios_ram_step(c,m))ram_code::translated_step(c,m);}
   else bios::translated_step(c,m);
   m.advance(c);
  }
  session->backup->flush(m.drive);
  unsigned width=m.video.width,height=m.video.height;if(width*height>capacity||m.psg.audio.size()>audio_capacity)throw std::runtime_error("Native II output buffer is too small");
  for(unsigned y=0;y<height;y++)std::memcpy(pixels+y*width,m.video.pixels.data()+y*512,width*4);
  std::copy(m.psg.audio.begin(),m.psg.audio.end(),audio);*info={width,height,m.video.frames,c.cycles,c.instructions,uint32_t(m.psg.audio.size())};m.psg.audio.clear();return 0;
 }catch(const de::Stop& e){session->error=e.category+": "+e.what()+"; address="+std::to_string(e.address)+"; PC="+std::to_string(session->cpu.last_pc);}
 catch(const std::exception& e){session->error=e.what();}session->stopped=true;return -1;
}
