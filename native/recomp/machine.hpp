#pragma once
#include <array>
#include <cstdint>
#include <stdexcept>
#include <string>
#include <vector>
#include "video_registers.hpp"
#include "timer.hpp"
#include "psg.hpp"
#include "input.hpp"
#include "cd_registers.hpp"

namespace de {
struct Stop : std::runtime_error {
    std::string category; uint32_t address;
    Stop(const std::string& kind, const std::string& message, uint32_t addr = 0)
        : std::runtime_error(message), category(kind), address(addr) {}
};
struct Cpu {
    uint8_t a=0, x=0, y=0, p=0x14, s=0xff;
    uint16_t pc=0, last_pc=0;
    std::array<uint8_t,8> mpr{};
    uint64_t instructions=0, cycles=0;
    bool fast=false;
    uint8_t irq_delay=0;
    uint32_t physical(uint16_t logical) const { return (uint32_t(mpr[logical >> 13]) << 13) | (logical & 8191); }
    void nz(uint8_t value) { p = uint8_t((p & ~0xa2) | (value & 0x80) | (value == 0 ? 2 : 0)); }
    void clear_t() { p &= ~0x20; }
    void tick(uint64_t count) { cycles += count * (fast ? 1 : 4); instructions++; }
    void compare(uint8_t left, uint8_t right) { p = uint8_t((p & ~1) | (left >= right)); nz(uint8_t(left-right)); }
};
struct Machine {
    std::vector<uint8_t> rom;
    std::array<uint8_t,8192> ram{};
    std::array<uint8_t,262144> cd_ram{};
    std::array<uint8_t,4> irq{};
    VideoRegisters video;
    Timer timer;Psg psg;
    InputPort input;
    CdRegisters drive;
    uint8_t io_buffer=0;
    uint64_t last_clock=0,interrupts=0;
    bool cd=false, japan=false;
    uint64_t reads=0, writes=0;
    uint32_t rom_offset(uint32_t address) const {
        if(address>=0x100000||rom.empty())return UINT32_MAX;
        if(cd&&address>=0x080000)return UINT32_MAX;
        if(rom.size()==393216){const uint32_t segment=address>>17;return ((segment<4?(segment&1):2)<<17)|(address&0x1ffff);}
        if((rom.size()&(rom.size()-1))==0)return address&uint32_t(rom.size()-1);
        return address<rom.size()?address:UINT32_MAX;
    }
    uint32_t code_address(const Cpu& cpu)const {auto address=cpu.physical(cpu.pc);auto offset=rom_offset(address);return offset==UINT32_MAX?address:offset;}
    uint8_t read(Cpu& cpu, uint16_t logical) {
        const auto address = cpu.physical(logical); reads++;
        const auto offset=rom_offset(address);if(offset!=UINT32_MAX)return rom[offset];
        if (address >= 0x1f0000 && address < 0x1f8000) return ram[address & 8191];
        if (cd && address >= 0x0d0000 && address < 0x110000) return cd_ram[address-0x0d0000];
        if(cd&&address>=0x1ee000&&address<0x1ee800)return drive.bram_locked?255:drive.bram[address&2047];
        if(cd&&address>=0x1ff800&&address<0x1ffc00){
            if((address&0xc8)==0xc0){switch(address&15){case 1:return 0xaa;case 2:return 0x55;case 3:return 0;case 5:return japan?0xaa:0x55;case 6:return japan?0x55:0xaa;case 7:return 3;default:return 0;}}
            try{return drive.read(address&15);}catch(const std::runtime_error& e){throw Stop("hardware_pending",e.what(),address);}
        }
        if(address>=0x1fe000&&address<0x1fe400)return video.vdc_read(address&3);
        if(address>=0x1fe400&&address<0x1fe800)return video.vce_read(address&7);
        if ((address & 0x1ffc00) == 0x1ff000) return input.read(cd,japan);
        if (address >= 0x1fec00 && address < 0x1ff000) return timer.read(io_buffer);
        if (address >= 0x1fe800 && address < 0x1fec00) return io_buffer;
        if (address >= 0x1ff400 && address < 0x1ff800) return uint8_t((address&3)==2?(irq[2]&7)|(io_buffer&248):(address&3)==3?(timer.pending?4:0)|(video.irq_pending()?2:0)|((cd&&drive.irq_pending())?1:0)|(io_buffer&248):io_buffer);
        throw Stop("hardware_pending", "read from unimplemented memory/device", address);
    }
    void write(Cpu& cpu, uint16_t logical, uint8_t value) {
        const auto address = cpu.physical(logical); writes++;
        if (address >= 0x1f0000 && address < 0x1f8000) { ram[address & 8191] = value; return; }
        if (cd && address >= 0x0d0000 && address < 0x110000) { cd_ram[address-0x0d0000] = value; return; }
        if(cd&&address>=0x1ee000&&address<0x1ee800){if(!drive.bram_locked&&drive.bram[address&2047]!=value){drive.bram[address&2047]=value;drive.bram_dirty=true;}return;}
        if(cd&&address>=0x1ff800&&address<0x1ffc00){try{drive.write(address&15,value);}catch(const std::runtime_error& e){throw Stop("hardware_pending",e.what(),address);}return;}
        if (address >= 0x1ff400 && address < 0x1ff800) { io_buffer=value;if((address&3)==2)irq[2]=value&7;if((address&3)==3)timer.acknowledge();return; }
        if (address >= 0x1fec00 && address < 0x1ff000) {io_buffer=value;timer.write(address&1,value);return;}
        if (address >= 0x1fe800 && address < 0x1fec00) {io_buffer=value;psg.write(address&15,value);return;}
        if (address>=0x1ff000&&address<0x1ff400){input.write(value);return;}
        if (address >= 0x1fe000 && address < 0x1fe400) {
            try { video.vdc_write(address&3,value); } catch(const std::runtime_error& error) { throw Stop("hardware_pending",error.what(),address); }
            return;
        }
        if (address >= 0x1fe400 && address < 0x1fe800) { video.vce_write(address&7,value); return; }
        throw Stop("hardware_pending", "write to unimplemented memory/device", address);
    }
    uint16_t word(Cpu& cpu, uint16_t logical) { auto low=read(cpu,logical); return uint16_t(low | (uint16_t(read(cpu,uint16_t(logical+1))) << 8)); }
    uint16_t zpword(Cpu& cpu,uint8_t zp) { auto low=read(cpu,uint16_t(0x2000|zp));return uint16_t(low|(uint16_t(read(cpu,uint16_t(0x2000|uint8_t(zp+1))))<<8)); }
    uint8_t shift(Cpu& cpu,uint8_t value,int mode) {
        const bool carry=cpu.p&1;const uint8_t next=(mode<2)?uint8_t(value>>7):uint8_t(value&1);
        if(mode==0)value=uint8_t(value<<1);else if(mode==1)value=uint8_t((value<<1)|carry);
        else if(mode==2)value=uint8_t(value>>1);else value=uint8_t((value>>1)|(carry?128:0));
        cpu.p=uint8_t((cpu.p&~1)|next);cpu.nz(value);return value;
    }
    void vdc_direct(uint8_t port,uint8_t value) {
        try {video.vdc_write(port,value);}catch(const std::runtime_error& e){throw Stop("hardware_pending",e.what(),0x1fe000+port);}
    }
    void push(Cpu& cpu, uint8_t value) { write(cpu, uint16_t(0x2100 | cpu.s), value); cpu.s--; }
    uint8_t pop(Cpu& cpu) { cpu.s++; return read(cpu, uint16_t(0x2100 | cpu.s)); }
    void call(Cpu& cpu, uint16_t destination) { uint16_t ret=uint16_t(cpu.pc-1); push(cpu,uint8_t(ret>>8)); push(cpu,uint8_t(ret)); cpu.pc=destination; }
    void rts(Cpu& cpu) { auto low=pop(cpu); auto high=pop(cpu); cpu.pc=uint16_t((uint16_t(high)<<8 | low)+1); }
    void advance(Cpu& cpu){
        auto delta=cpu.cycles-last_clock;last_clock=cpu.cycles;timer.advance(delta);video.advance(delta);
        try{auto begin=psg.audio.size();psg.advance(delta);if(cd){drive.advance(delta);for(auto i=begin;i+1<psg.audio.size();i+=2){auto cd_audio=drive.cdda_sample();int sample=int(drive.adpcm_sample()*drive.adpcm_gain.value);psg.audio[i]=int16_t(std::clamp(int(psg.audio[i])+sample+int(cd_audio[0]*drive.cdda_gain.value/2),-32768,32767));psg.audio[i+1]=int16_t(std::clamp(int(psg.audio[i+1])+sample+int(cd_audio[1]*drive.cdda_gain.value/2),-32768,32767));}}}catch(const std::runtime_error& error){throw Stop("hardware_pending",error.what(),0x1fe809);}
        if(cpu.irq_delay&&--cpu.irq_delay)return;
        const bool timer_irq=timer.pending&&!(irq[2]&4),video_irq=video.irq_pending()&&!(irq[2]&2),cd_irq=cd&&drive.irq_pending()&&!(irq[2]&1);
        if(!(cpu.p&4)&&(timer_irq||video_irq||cd_irq)){
            push(cpu,uint8_t(cpu.pc>>8));push(cpu,uint8_t(cpu.pc));push(cpu,uint8_t(cpu.p&~16));
            cpu.p=uint8_t((cpu.p&~8)|4);cpu.pc=word(cpu,timer_irq?0xfffa:video_irq?0xfff8:0xfff6);cpu.cycles+=7*(cpu.fast?1:4);interrupts++;
        }
    }
    void binary(Cpu& cpu, uint8_t value, bool subtract) {
        if(cpu.p&32){uint8_t accumulator=cpu.a;cpu.clear_t();cpu.a=read(cpu,uint16_t(0x2000|cpu.x));binary(cpu,value,subtract);write(cpu,uint16_t(0x2000|cpu.x),cpu.a);cpu.a=accumulator;cpu.cycles+=cpu.fast?3:12;return;}
        if(cpu.p&8){
            int low,high;bool carry;
            if(subtract){int borrow=(cpu.p&1)?0:1;low=(cpu.a&15)-(value&15)-borrow;high=(cpu.a&240)-(value&240);carry=int(cpu.a)-value-borrow>=0;if(low<0){low-=6;high-=16;}if(high<0)high-=96;}
            else{low=(cpu.a&15)+(value&15)+(cpu.p&1);high=(cpu.a&240)+(value&240);if(low>9){low+=6;high+=16;}if(high>0x90)high+=0x60;carry=high>255;}
            cpu.a=uint8_t((low&15)|(high&240));cpu.p=uint8_t((cpu.p&~1)|(carry?1:0));cpu.nz(cpu.a);cpu.cycles+=cpu.fast?1:4;return;
        }
        const uint8_t operand = subtract ? uint8_t(~value) : value;
        const uint16_t sum = uint16_t(cpu.a) + operand + (cpu.p & 1);
        const uint8_t result = uint8_t(sum);
        const uint8_t overflow = uint8_t((~(cpu.a ^ operand) & (cpu.a ^ result) & 0x80) >> 1);
        cpu.p=uint8_t((cpu.p & ~0x41) | (sum > 255 ? 1 : 0) | overflow); cpu.a=result; cpu.nz(result);
    }
    void logical(Cpu& cpu,uint8_t value,int operation){
        bool memory=cpu.p&32;uint8_t left=memory?read(cpu,uint16_t(0x2000|cpu.x)):cpu.a;
        uint8_t result=operation==0?uint8_t(left|value):operation==1?uint8_t(left&value):uint8_t(left^value);
        if(memory){write(cpu,uint16_t(0x2000|cpu.x),result);cpu.cycles+=cpu.fast?3:12;}else cpu.a=result;
        cpu.nz(result);
    }
    void transfer(Cpu& cpu, uint16_t source, uint16_t destination, uint16_t length, int mode=0) {
        const uint32_t count=length ? length : 65536;
        cpu.clear_t();
        for (uint32_t i=0; i<count; i++) {
            const uint16_t from=uint16_t(mode==1?source-i:mode==4?source+(i&1):source+i);
            const uint16_t to=uint16_t(mode==1?destination-i:mode==2?destination:mode==3?destination+(i&1):destination+i);
            write(cpu,to,read(cpu,from));
        }
        cpu.tick(17+6*count);
    }
};
inline uint64_t fingerprint(const std::vector<uint8_t>& bytes) {
    uint64_t result=14695981039346656037ull;
    for (auto byte : bytes) { result ^= byte; result *= 1099511628211ull; }
    return result;
}
}
