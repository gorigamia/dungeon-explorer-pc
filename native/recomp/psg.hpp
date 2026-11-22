#pragma once
#include <array>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <stdexcept>
#include <vector>
namespace de {
// HuC6280 PSG hardware service for the AOT runtime. No guest opcodes are executed here.
struct Psg {
    struct Voice {
        uint16_t frequency=0;uint8_t control=0,balance=0,dda=0,noise=0,index=0;
        std::array<uint8_t,32> wave{};
        double phase=1,noise_phase=1;uint32_t lfsr=1;
    };
    std::array<Voice,8> voices{};
    uint8_t selected=0,balance=0,lfo_frequency=0,lfo_control=0;
    double sample_phase=0;
    uint64_t writes=0;
    std::vector<int16_t> audio;
    void write(uint8_t reg,uint8_t value){
        writes++;auto& ch=voices[selected];
        switch(reg&15){
            case 0:selected=value&7;break;
            case 1:balance=value;break;
            case 2:ch.frequency=uint16_t((ch.frequency&0xf00)|value);break;
            case 3:ch.frequency=uint16_t((ch.frequency&255)|((value&15)<<8));break;
            case 4:
                if((ch.control&64)&&!(value&64))ch.index=0;
                if(!(ch.control&128)&&(value&128))ch.phase=ch.frequency?ch.frequency:4096;
                ch.control=value;break;
            case 5:ch.balance=value;break;
            case 6:if(ch.control&64)ch.dda=value&31;else{ch.wave[ch.index]=value&31;if(!(ch.control&128))ch.index=(ch.index+1)&31;}break;
            case 7:ch.noise=value;break;
            case 8:lfo_frequency=value;break;
            case 9:lfo_control=value;break;
            default:break;
        }
    }
    static int scale(int nibble){static constexpr int levels[]={0,3,5,7,9,11,13,15,16,19,21,23,25,27,29,31};return levels[nibble&15];}
    static double gain(int global,int voice,int channel){int attenuation=std::min(31,93-scale(global)-(voice&31)-scale(channel));return attenuation==31?0:341.0*std::pow(10.0,-1.5*attenuation/20.0);}
    void sample(double elapsed){
        if(lfo_control&3)throw std::runtime_error("PSG LFO modulation needs validation");
        double left=0,right=0;
        for(int i=0;i<6;i++){
            auto& ch=voices[i];if(!(ch.control&128))continue;
            int data=0;
            if(i>=4&&(ch.noise&128)){
                ch.noise_phase-=elapsed;
                int period=std::max(1,int((ch.noise&31)^31)*64);
                while(ch.noise_phase<=0){ch.noise_phase+=period;uint32_t feedback=((ch.lfsr>>0)^(ch.lfsr>>1)^(ch.lfsr>>11)^(ch.lfsr>>12)^(ch.lfsr>>17))&1;ch.lfsr=(ch.lfsr>>1)|(feedback<<17);}
                data=(ch.lfsr&1)?31:0;
            }else if(ch.control&64)data=ch.dda;
            else{
                ch.phase-=elapsed;
                while(ch.phase<=0){ch.phase+=ch.frequency?ch.frequency:4096;ch.index=(ch.index+1)&31;}
                data=ch.wave[ch.index];
            }
            left+=(data-16)*gain(balance>>4,ch.control,ch.balance>>4);
            right+=(data-16)*gain(balance,ch.control,ch.balance);
        }
        audio.push_back(int16_t(std::clamp(left,-32768.0,32767.0)));audio.push_back(int16_t(std::clamp(right,-32768.0,32767.0)));
    }
    void advance(uint64_t cpu_clocks){
        constexpr double clocks_per_sample=7159090.0/48000.0;
        sample_phase+=double(cpu_clocks);
        while(sample_phase>=clocks_per_sample){sample_phase-=clocks_per_sample;sample(clocks_per_sample/2);}
    }
};
}
