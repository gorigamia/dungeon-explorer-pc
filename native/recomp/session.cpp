#include "machine.hpp"
#include "../de_portable.h"
#include <filesystem>
#include <fstream>
#include <iterator>
#include <memory>
#include <cstring>
namespace image {
#include "translated.hpp"
}
#include "de1_ram.hpp"
#define API extern "C" DE_EXPORT
struct FrameInfo {uint32_t width,height;uint64_t frames,clocks,instructions;uint32_t audio_count;};
struct Session {de::Machine machine;de::Cpu cpu;std::string error;bool stopped=false;};
static thread_local std::string create_error;
API Session* de_runtime_open(const de_path_char* path){
    try{
        auto session=std::make_unique<Session>();std::ifstream input(de_path_of(path),std::ios::binary);
        if(!input)throw std::runtime_error("Cannot open game media.");
        session->machine.rom.assign(std::istreambuf_iterator<char>(input),{});
        if(session->machine.rom.size()!=image::expected_size||de::fingerprint(session->machine.rom)!=image::expected_fingerprint)throw std::runtime_error("This native build requires the analyzed Dungeon Explorer USA revision.");
        session->cpu.pc=uint16_t(session->machine.rom[8190]|uint16_t(session->machine.rom[8191])<<8);
        return session.release();
    }catch(const std::exception& e){create_error=e.what();return nullptr;}
}
API void de_runtime_close(Session* session){delete session;}
API const char* de_runtime_error(Session* session){return session?session->error.c_str():create_error.c_str();}
API int de_runtime_frame(Session* session,const uint8_t* input,uint32_t* pixels,uint32_t pixel_capacity,int16_t* audio,uint32_t audio_capacity,FrameInfo* info){
    if(!session||!input||!pixels||!audio||!info||session->stopped)return -1;
    try{
        auto& c=session->cpu;auto& m=session->machine;std::copy(input,input+5,m.input.players.begin());
        const uint64_t target=m.video.frames+1,budget=c.instructions+2000000;
        while(m.video.frames<target){
            if(c.instructions>=budget)throw std::runtime_error("Native runtime did not reach the next frame.");
            c.last_pc=c.pc;
            if(c.physical(c.pc)>=0x1f0000&&c.physical(c.pc)<0x1f8000)de1_ram_step(c,m);else image::translated_step(c,m);
            m.advance(c);
        }
        const unsigned width=m.video.width,height=m.video.height;
        if(width*height>pixel_capacity||m.psg.audio.size()>audio_capacity)throw std::runtime_error("Native frame output buffer is too small.");
        for(unsigned y=0;y<height;y++)std::memcpy(pixels+y*width,m.video.pixels.data()+y*512,width*4);
        std::copy(m.psg.audio.begin(),m.psg.audio.end(),audio);
        *info={width,height,m.video.frames,c.cycles,c.instructions,uint32_t(m.psg.audio.size())};m.psg.audio.clear();return 0;
    }catch(const de::Stop& e){session->error=e.category+": "+e.what()+"; address="+std::to_string(e.address)+"; PC="+std::to_string(session->cpu.last_pc);}
    catch(const std::exception& e){session->error=e.what();}
    session->stopped=true;return -1;
}
