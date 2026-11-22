#pragma once
#include <cstdint>
namespace de {
struct Timer {
    int64_t remaining=128*1024;
    uint32_t reload=128*1024;
    bool enabled=false, pending=false;
    uint64_t expirations=0;
    void write(uint8_t port,uint8_t value) {
        if(!(port&1)){reload=((value&127)+1)*1024;return;}
        if((value&1)&&!enabled)remaining=reload;
        enabled=value&1;
    }
    void advance(uint64_t clocks) {
        if(!enabled)return;
        remaining-=int64_t(clocks);
        while(remaining<=0){remaining+=reload;pending=true;expirations++;}
    }
    uint8_t read(uint8_t open_bus)const{return uint8_t(((remaining>>10)&127)|(open_bus&128));}
    void acknowledge(){pending=false;}
};
}
