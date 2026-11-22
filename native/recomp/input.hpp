#pragma once
#include <array>
#include <cstdint>
namespace de {
struct InputPort {
    // Bits: I, II, Select, Run, Up, Right, Down, Left; pressed = 1.
    std::array<uint8_t,5> players{};
    bool select=false,clear=false;
    unsigned player=0;
    uint8_t read(bool cd,bool japan)const{
        uint8_t state=player<5?players[player]:0;
        uint8_t nibble=clear?0:uint8_t(~(select?(state>>4):state))&15;
        return uint8_t(nibble|0x30|(cd?0:0x80)|(japan?0x40:0));
    }
    void write(uint8_t value){
        bool next_select=value&1,next_clear=value&2;
        if(next_clear)player=0;
        else if(next_select&&!select)player=(player+1)&7;
        select=next_select;clear=next_clear;
    }
};
}
