#pragma once
// Identified self-modifying transfer thunk in the supplied Dungeon Explorer USA.
// Only this validated opcode layout is accepted. Operands are live data, not opcodes.
inline void de1_ram_step(de::Cpu& c,de::Machine& m){
    const uint32_t address=0x1f0000|(c.physical(c.pc)&8191);
    if(address==0x1f023f||address==0x1f0237){
        const unsigned offset=address&8191;
        if(m.ram[offset]!=0xe3||m.ram[offset+7]!=0x60)throw de::Stop("code_changed","DE1 transfer thunk opcode layout changed",address);
        const auto source=m.word(c,uint16_t(c.pc+1));const auto destination=m.word(c,uint16_t(c.pc+3));const auto length=m.word(c,uint16_t(c.pc+5));
        c.pc=uint16_t(c.pc+7);m.transfer(c,source,destination,length,3);return;
    }
    if(address==0x1f0246||address==0x1f023e){if(m.ram[address&8191]!=0x60)throw de::Stop("code_changed","DE1 transfer thunk return changed",address);c.pc++;c.clear_t();m.rts(c);c.tick(7);return;}
    throw de::Stop("translation_pending","untranslated RAM code",address);
}
