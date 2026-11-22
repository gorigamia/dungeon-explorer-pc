#include "machine.hpp"
#include <fstream>
#include <iostream>
#include <iterator>
#include <unordered_map>
#ifdef DE_CHD
#include <filesystem>
#include <memory>
#include "disc_image.hpp"
#endif
namespace image {
#include "translated.hpp"
}
#ifdef DE_DE1
#include "de1_ram.hpp"
#endif
#ifdef DE_CD_CODE
namespace cd_image {
#include "cd-translated.hpp"
}
#endif
#ifdef DE_BOOT_RAM
#include "bios_ram.hpp"
namespace ram_image {
#include "ram-translated.hpp"
}
#endif
#ifdef DE_IPL
namespace bios {
#include "bios.hpp"
}
#include "ipl-layout.hpp"
#endif

int main(int argc,char** argv) {
    if(argc<2){std::cerr<<"usage: boot_runner ROM [--cd] [--japan]\n";return 2;}
    de::Machine machine; de::Cpu cpu;
    std::ifstream input(argv[1],std::ios::binary);
    if(!input){std::cerr<<"cannot open source media\n";return 2;}
    std::vector<uint8_t> source(std::istreambuf_iterator<char>(input),{});
    if(source.size()!=image::expected_size||de::fingerprint(source)!=image::expected_fingerprint){std::cerr<<"media differs from the AOT build input\n";return 2;}
#ifdef DE_IPL
    if(argc<3){std::cerr<<"IPL diagnostic also requires BIOS path\n";return 2;}
    std::ifstream bios_file(argv[2],std::ios::binary);machine.rom.assign(std::istreambuf_iterator<char>(bios_file),{});
    if(machine.rom.size()!=bios::expected_size||de::fingerprint(machine.rom)!=bios::expected_fingerprint){std::cerr<<"BIOS differs from AOT input\n";return 2;}
    machine.cd=true;cpu.pc=ipl_entry;
    for(int i=0;i<8;i++)cpu.mpr[i]=ipl_mpr[i];
    for(size_t i=0;i<source.size();i++)machine.ram[(ipl_load&8191)+i]=source[i];
#else
    machine.rom=std::move(source);
    cpu.pc=uint16_t(machine.rom[8190]|uint16_t(machine.rom[8191])<<8);
#endif
    for(int i=2;i<argc;i++){if(std::string(argv[i])=="--cd")machine.cd=true;if(std::string(argv[i])=="--japan")machine.japan=true;}
    for(int i=2;i<argc;i++)if(std::string(argv[i])=="--fresh-bram"){
        const uint8_t header[]={'H','U','B','M',0,0x88,0x10,0x80};std::copy(header,header+8,machine.drive.bram.begin());
    }
    std::ifstream track;uint32_t track_lba=3365;
    for(int i=2;i+1<argc;i++)if(std::string(argv[i])=="--toc"){
        std::ifstream toc(argv[i+1]);std::string magic;unsigned count;toc>>magic>>machine.drive.leadout>>count;
        if(!toc||magic!="DECDTOC1"||count<1||count>99){std::cerr<<"invalid disc layout\n";return 2;}
        for(unsigned n=0;n<count;n++){uint32_t start;unsigned type;toc>>start>>type;if(!toc||type>1||start>=machine.drive.leadout||(!machine.drive.toc.empty()&&start<=machine.drive.toc.back().start)){std::cerr<<"invalid track\n";return 2;}machine.drive.toc.push_back({start,type!=0});}
    }
    for(int i=2;i+1<argc;i++)if(std::string(argv[i])=="--track-lba")track_lba=uint32_t(std::stoul(argv[i+1]));
    for(int i=2;i+1<argc;i++)if(std::string(argv[i])=="--data-track"){
        track.open(argv[i+1],std::ios::binary);if(!track){std::cerr<<"cannot open extracted data track\n";return 2;}
        machine.drive.read_sector=[&track,track_lba](uint32_t lba,uint8_t* output){if(lba<track_lba)return false;track.clear();track.seekg(uint64_t(lba-track_lba)*2048);track.read(reinterpret_cast<char*>(output),2048);return track.gcount()==2048;};
    }
#ifdef DE_CHD
    std::unique_ptr<de::DiscImage> disc;
    for(int i=2;i+1<argc;i++)if(std::string(argv[i])=="--chd"){
        if(track.is_open()){std::cerr<<"choose CHD or extracted track, not both\n";return 2;}
        try{disc=std::make_unique<de::DiscImage>(std::filesystem::path(argv[i+1]).c_str());}catch(const std::exception& e){std::cerr<<e.what()<<'\n';return 2;}
        machine.drive.toc=disc->toc;machine.drive.leadout=disc->leadout;machine.drive.read_sector=[&disc](uint32_t lba,uint8_t* output){return disc->read_sector(lba,output);};
        machine.drive.read_audio=[&disc](uint32_t lba,int16_t* output){return disc->read_audio(lba,output);};
    }
#endif
    uint64_t budget=5000000;
    bool scripted=false;
    bool profiling=false;uint64_t profile_after=0;std::unordered_map<uint32_t,uint64_t> pc_counts;
    struct InputEvent{uint64_t first,last;uint8_t mask;};std::vector<InputEvent> events;
    for(int i=2;i+1<argc;i++)if(std::string(argv[i])=="--max-instructions")budget=std::stoull(argv[i+1]);
    for(int i=2;i<argc;i++)if(std::string(argv[i])=="--scripted-input")scripted=true;
    for(int i=2;i+1<argc;i++)if(std::string(argv[i])=="--profile-after"){profiling=true;profile_after=std::stoull(argv[i+1]);}
    for(int i=2;i+1<argc;i++)if(std::string(argv[i])=="--input-script"){
        std::ifstream script(argv[i+1]);uint64_t first,last;unsigned mask;
        if(!script){std::cerr<<"cannot open input script\n";return 2;}
        while(script>>first>>last>>mask){if(first>=last||mask>255){std::cerr<<"invalid input interval\n";return 2;}events.push_back({first,last,uint8_t(mask)});}
        if(!script.eof()){std::cerr<<"invalid input script\n";return 2;}
    }
    std::string reason="instruction_budget",message="diagnostic instruction budget reached";uint32_t address=0;
    std::array<uint16_t,2> watched={65535,65535};unsigned watched_events=0,ram_events=0;bool trace_ram=false;
    for(int i=2;i<argc;i++)if(std::string(argv[i])=="--trace-vram"){trace_ram=true;machine.video.on_vram_write=[&](uint16_t target,uint16_t value){
        if(machine.video.frames<900||watched_events>=80||(target!=0&&target!=640))return;
        unsigned index=target==0?0:1;if(watched[index]==value)return;watched[index]=value;watched_events++;
        std::cerr<<"VRAM frame="<<machine.video.frames<<" address="<<std::hex<<target<<" value="<<value<<" PC="<<cpu.physical(cpu.last_pc)<<std::dec<<'\n';
    };}
    try { while(cpu.instructions<budget){cpu.last_pc=cpu.pc;
        uint8_t previous_high=machine.ram[14];
        if(profiling&&machine.video.frames>=profile_after)pc_counts[machine.code_address(cpu)]++;
        if(scripted){uint64_t frame=machine.video.frames;uint8_t buttons=(frame>=360&&frame<365)?8:(frame>=400&&frame<405)?1:(frame>=450&&frame<455)?8:(frame>=500&&frame<505)?1:(frame>=600&&frame<720)?32:0;machine.input.players.fill(0);machine.input.players[0]=buttons;}
        if(!events.empty()){uint8_t buttons=0;for(const auto& event:events)if(machine.video.frames>=event.first&&machine.video.frames<event.last)buttons|=event.mask;machine.input.players.fill(0);machine.input.players[0]=buttons;}
#ifdef DE_CD_CODE
        if(machine.cd&&cpu.physical(cpu.pc)>=0x0d0000&&cpu.physical(cpu.pc)<0x110000)cd_image::translated_step(cpu,machine);else
#endif
#ifdef DE_IPL
        if(cpu.physical(cpu.pc)>=0x1f0000&&cpu.physical(cpu.pc)<0x1f2000){
#ifdef DE_BOOT_RAM
            if(!de::bios_ram_step(cpu,machine))ram_image::translated_step(cpu,machine);
#else
            image::translated_step(cpu,machine);
#endif
        }else bios::translated_step(cpu,machine);
#else
#ifdef DE_BOOT_RAM
        if(cpu.physical(cpu.pc)>=0x1f0000&&cpu.physical(cpu.pc)<0x1f2000){if(!de::bios_ram_step(cpu,machine))ram_image::translated_step(cpu,machine);}else
#endif
#ifdef DE_DE1
        if(cpu.physical(cpu.pc)>=0x1f0000&&cpu.physical(cpu.pc)<0x1f8000)de1_ram_step(cpu,machine);else
#endif
        image::translated_step(cpu,machine);
#endif
        if(trace_ram&&machine.video.frames>=900&&machine.video.frames<=1013&&machine.ram[14]!=previous_high&&ram_events++<160)std::cerr<<"ZP0E frame="<<machine.video.frames<<" value="<<std::hex<<unsigned(machine.ram[14])<<" PC="<<cpu.physical(cpu.last_pc)<<std::dec<<'\n';
        machine.advance(cpu);
    } }
    catch(const de::Stop& stop){reason=stop.category;message=stop.what();address=stop.address;}
    for(int i=2;i+1<argc;i++)if(std::string(argv[i])=="--dump-prefix"){
        std::string prefix=argv[i+1];
        std::ofstream ram(prefix+"-wram.bin",std::ios::binary);ram.write(reinterpret_cast<const char*>(machine.ram.data()),machine.ram.size());
        if(machine.cd){std::ofstream cd_ram(prefix+"-cdram.bin",std::ios::binary);cd_ram.write(reinterpret_cast<const char*>(machine.cd_ram.data()),machine.cd_ram.size());}
        std::ofstream vram(prefix+"-vram.bin",std::ios::binary);vram.write(reinterpret_cast<const char*>(machine.video.vram.data()),machine.video.vram.size()*2);
        std::ofstream palette(prefix+"-palette.bin",std::ios::binary);palette.write(reinterpret_cast<const char*>(machine.video.palette.data()),machine.video.palette.size()*2);
        std::ofstream registers(prefix+"-vdc.bin",std::ios::binary);registers.write(reinterpret_cast<const char*>(machine.video.registers.data()),machine.video.registers.size()*2);
        if(machine.video.frames){std::ofstream frame(prefix+"-frame.ppm",std::ios::binary);frame<<"P6\n"<<machine.video.width<<' '<<machine.video.height<<"\n255\n";for(unsigned y=0;y<machine.video.height;y++)for(unsigned x=0;x<machine.video.width;x++){uint32_t pixel=machine.video.pixels[y*512+x];char rgb[3]={char(pixel>>16),char(pixel>>8),char(pixel)};frame.write(rgb,3);}}
    }
    std::cout<<"{\"reason\":\""<<reason<<"\",\"message\":\""<<message<<"\",\"address\":"<<address<<",\"lastPc\":"<<cpu.last_pc<<",\"pc\":"<<cpu.pc<<",\"instructions\":"<<cpu.instructions<<",\"estimatedTicks\":"<<cpu.cycles<<",\"reads\":"<<machine.reads<<",\"writes\":"<<machine.writes<<",\"a\":"<<int(cpu.a)<<",\"x\":"<<int(cpu.x)<<",\"y\":"<<int(cpu.y)<<",\"p\":"<<int(cpu.p)<<",\"s\":"<<int(cpu.s)<<",\"mpr\":[";
    for(int i=0;i<8;i++){if(i)std::cout<<',';std::cout<<int(cpu.mpr[i]);}
    std::cout<<"],\"vramWrites\":"<<machine.video.vram_writes<<",\"paletteWrites\":"<<machine.video.palette_writes<<",\"psgWrites\":"<<machine.psg.writes<<",\"timerExpirations\":"<<machine.timer.expirations<<",\"interrupts\":"<<machine.interrupts<<",\"audioSamples\":"<<machine.psg.audio.size()/2<<",\"frames\":"<<machine.video.frames<<",\"gamePlayable\":false}\n";
    if(machine.cd){std::cerr<<"CD commands="<<machine.drive.commands<<" sectors="<<machine.drive.sectors<<" bytes="<<machine.drive.bytes<<" phase="<<int(machine.drive.phase)<<" command=";for(auto b:machine.drive.command)std::cerr<<std::hex<<int(b)<<' ';std::cerr<<std::dec<<'\n';}
    if(profiling){std::vector<std::pair<uint32_t,uint64_t>> counts(pc_counts.begin(),pc_counts.end());std::sort(counts.begin(),counts.end(),[](const auto& a,const auto& b){return a.second>b.second;});for(size_t i=0;i<std::min<size_t>(20,counts.size());i++)std::cerr<<"PC $"<<std::hex<<counts[i].first<<std::dec<<" count="<<counts[i].second<<'\n';}
    return reason=="hardware_pending"||reason=="translation_pending"||reason=="cpu_feature_pending"||reason=="instruction_budget"?0:1;
}
