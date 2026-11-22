#pragma once
#include <array>
#include <cstdint>
#include <stdexcept>
#include <algorithm>
#include <vector>
#include <functional>

namespace de {
// Initial scanline hardware implementation; timing still needs comparison traces.
struct VideoRegisters {
    std::array<uint16_t,32768> vram{};
    std::array<uint16_t,32> registers{};
    std::array<uint16_t,512> palette{};
    uint8_t selected=0, write_low=0, palette_control=0;
    uint16_t palette_index=0;
    uint64_t vram_writes=0, palette_writes=0;
    std::array<uint16_t,256> sat{};
    std::vector<uint32_t> pixels=std::vector<uint32_t>(512*512,0xff000000);
    std::vector<uint32_t> drawing=std::vector<uint32_t>(512*512,0xff000000);
    uint16_t read_buffer=0;
    uint8_t status=0;
    uint64_t master_clocks=0,frames=0;
    unsigned line=0,width=256,height=240;
    uint16_t background_y=0;
    bool sat_requested=false;
    unsigned sat_countdown=0;
    std::function<void(uint16_t,uint16_t)> on_vram_write;
    uint16_t increment()const{static constexpr uint16_t steps[]={1,32,64,128};return steps[(registers[5]>>11)&3];}
    bool irq_pending()const{
        return ((status&1)&&(registers[5]&1))||((status&2)&&(registers[5]&2))||((status&4)&&(registers[5]&4))||((status&32)&&(registers[5]&8))||((status&8)&&(registers[15]&1))||((status&16)&&(registers[15]&2));
    }
    uint8_t vdc_read(uint32_t port){
        switch(port&3){case 0:{uint8_t result=status;status=0;return result;}case 2:return uint8_t(read_buffer);case 3:{uint8_t result=uint8_t(read_buffer>>8);if(selected==2){registers[1]=uint16_t(registers[1]+increment());read_buffer=registers[1]<vram.size()?vram[registers[1]]:0;}return result;}default:return 0;}
    }
    void vdc_write(uint32_t port,uint8_t value) {
        port &= 3;
        if(port==0){selected=value&31;return;}
        if(port==1)return; // unused data port
        if(port==2){registers[selected]=uint16_t((registers[selected]&0xff00)|value);if(selected==2)write_low=value;if(selected==1)read_buffer=registers[1]<vram.size()?vram[registers[1]]:0;if(selected==8)background_y=registers[8]&511;return;}
        registers[selected]=uint16_t((registers[selected]&255)|(uint16_t(value)<<8));
        if(selected==8)background_y=registers[8]&511;
        if(selected==1)read_buffer=registers[1]<vram.size()?vram[registers[1]]:0;
        if(selected==19)sat_requested=true;
        if(selected==18){
            const uint32_t count=uint32_t(registers[18])+1;
            for(uint32_t i=0;i<count;i++){
                if(registers[17]<vram.size()){vram[registers[17]]=registers[16]<vram.size()?vram[registers[16]]:0;if(on_vram_write)on_vram_write(registers[17],vram[registers[17]]);}
                registers[16]=uint16_t(registers[16]+((registers[15]&4)?-1:1));
                registers[17]=uint16_t(registers[17]+((registers[15]&8)?-1:1));
            }
            registers[18]=65535;if(registers[15]&2)status|=16;
        }
        if(selected==2){
            if(registers[0]<vram.size()){vram[registers[0]]=uint16_t(write_low|(uint16_t(value)<<8));if(on_vram_write)on_vram_write(registers[0],vram[registers[0]]);}
            registers[0]=uint16_t(registers[0]+increment());vram_writes++;
        }
    }
    void vce_write(uint32_t port,uint8_t value) {
        switch(port&7){
            case 0:palette_control=value;break;
            case 2:palette_index=uint16_t((palette_index&256)|value);break;
            case 3:palette_index=uint16_t((palette_index&255)|((value&1)<<8));break;
            case 4:palette[palette_index]=uint16_t((palette[palette_index]&256)|value);break;
            case 5:palette[palette_index]=uint16_t((palette[palette_index]&255)|((value&1)<<8));palette_index=(palette_index+1)&511;palette_writes++;break;
            default:break;
        }
    }
    uint8_t vce_read(uint32_t port){if((port&7)==4)return uint8_t(palette[palette_index]);if((port&7)==5){auto result=uint8_t(0xfe|(palette[palette_index]>>8));palette_index=(palette_index+1)&511;return result;}return 255;}
    uint32_t rgb(unsigned index)const{unsigned color=palette[index&511];unsigned r=(color>>3)&7,g=(color>>6)&7,b=color&7;return 0xff000000|((r*255/7)<<16)|((g*255/7)<<8)|(b*255/7);}
    void render_line(unsigned y){
        static constexpr unsigned map_widths[]={32,64,128,128};
        const unsigned map_width=map_widths[(registers[9]>>4)&3],map_height=(registers[9]&64)?64:32;
        std::array<uint8_t,512> bg{};std::array<int,512> occupied;occupied.fill(-1);
        for(unsigned x=0;x<width;x++){
            unsigned index=0;
            if(registers[5]&128){
                unsigned px=(x+registers[7])%(map_width*8),py=background_y%(map_height*8);
                uint16_t bat=vram[((py/8)*map_width+(px/8))&32767];unsigned tile=(bat&4095)*16+(py&7),bit=7-(px&7);
                uint16_t first=vram[tile&32767],second=vram[(tile+8)&32767];
                unsigned color=((first>>bit)&1)|(((first>>(bit+8))&1)<<1)|(((second>>bit)&1)<<2)|(((second>>(bit+8))&1)<<3);
                bg[x]=uint8_t(color);index=color?((bat>>12)*16+color):0;
            }
            drawing[y*512+x]=rgb(index);
        }
        if(!(registers[5]&64))return;
        unsigned on_line=0;
        for(int sprite=0;sprite<64;sprite++){
            const uint16_t attr=sat[sprite*4+3];const unsigned sw=(attr&256)?32:16;static constexpr unsigned heights[]={16,32,64,64};const unsigned sh=heights[(attr>>12)&3];
            int sy=int(sat[sprite*4]&1023)-64,sx=int(sat[sprite*4+1]&1023)-32;
            if(int(y)<sy||int(y)>=sy+int(sh))continue;
            on_line+=sw/16;if(on_line>16){if(registers[5]&2)status|=2;break;}
            unsigned row=unsigned(int(y)-sy);if(attr&32768)row=sh-1-row;
            unsigned pattern=sat[sprite*4+2]>>1;
            if(sh==32)pattern&=~2u;else if(sh==64)pattern&=~6u;if(sw==32)pattern&=~1u;
            for(unsigned dx=0;dx<sw;dx++){
                int target=sx+int(dx);if(target<0||target>=int(width))continue;
                unsigned px=(attr&2048)?sw-1-dx:dx,address=((pattern+(row/16)*2+px/16)*64)+(row&15),bit=15-(px&15);
                unsigned color=0;for(unsigned plane=0;plane<4;plane++)color|=((vram[(address+plane*16)&32767]>>bit)&1)<<plane;
                if(!color)continue;
                if(occupied[target]>=0){if(occupied[target]==0&&(registers[5]&1))status|=1;continue;}
                occupied[target]=sprite;
                if(!bg[target]||(attr&128))drawing[y*512+target]=rgb(256+(attr&15)*16+color);
            }
        }
    }
    void advance(uint64_t cpu_clocks){
        master_clocks+=cpu_clocks*3;
        while(master_clocks>=1365){
            master_clocks-=1365;line++;
            if(sat_countdown&&--sat_countdown==0)status|=8;
            unsigned total=(palette_control&4)?263:262;
            if(line>=total){line=0;frames++;pixels.swap(drawing);std::fill(drawing.begin(),drawing.end(),0xff000000);}
            unsigned start=(registers[12]&31)+((registers[12]>>8)&255)+2;
            height=std::clamp(unsigned((registers[13]&511)+1),1u,512u);width=std::clamp(unsigned(((registers[11]&127)+1)*8),8u,512u);
            if(line>=start&&line<start+height){unsigned y=line-start;if(y==0)background_y=registers[8]&511;if((registers[5]&4)&&y+64==(registers[6]&1023))status|=4;render_line(y);background_y=(background_y+1)&511;}
            if(line==start+height){
                if(registers[5]&8)status|=32;
                if(sat_requested||(registers[15]&16)){for(unsigned i=0;i<256;i++)sat[i]=vram[(registers[19]+i)&32767];sat_requested=false;if(registers[15]&1)sat_countdown=4;}
            }
        }
    }
};
}
