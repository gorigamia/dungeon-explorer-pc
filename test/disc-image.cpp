#include "../native/recomp/disc_image.hpp"
#include <filesystem>
#include <fstream>
#include <iostream>
int wmain(int argc,wchar_t** argv){
 try{
  if(argc!=3)throw std::runtime_error("Expected CHD and extracted track 2");
  de::DiscImage disc(argv[1]);
  if(disc.toc.size()!=34||disc.toc[1].start!=3590||!disc.toc[1].data||disc.leadout!=316011)throw std::runtime_error("Unexpected USA disc layout");
  std::ifstream track(std::filesystem::path(argv[2]),std::ios::binary);if(!track)throw std::runtime_error("Cannot open reference data track");
  std::array<uint8_t,2048> actual{},expected{};
  for(unsigned sector:{225u,226u,227u,259u,4096u}){
   track.seekg(uint64_t(sector)*2048);track.read(reinterpret_cast<char*>(expected.data()),expected.size());
   if(track.gcount()!=2048||!disc.read_sector(3365+sector,actual.data())||actual!=expected)throw std::runtime_error("CHD logical sector differs from extracted reference");
  }
  if(disc.read_sector(0,actual.data())||disc.read_sector(disc.leadout,actual.data()))throw std::runtime_error("Audio/out-of-range sector accepted as data");
  std::array<int16_t,1176> pcm{};if(!disc.read_audio(1000,pcm.data())||disc.read_audio(3590,pcm.data())||disc.read_audio(disc.leadout,pcm.data()))throw std::runtime_error("Invalid CD audio sector classification");
  void* raw=nullptr;if(de_open(argv[1],&raw))throw std::runtime_error("Cannot open raw CHD audio reference");
  unsigned hunk=de_hunk_bytes(raw);std::vector<uint8_t> reference(hunk);uint64_t position=uint64_t(1000)*2448;
  if(de_read(raw,uint32_t(position/hunk),reference.data(),hunk)){de_close(raw);throw std::runtime_error("Cannot read raw CHD audio reference");}de_close(raw);
  unsigned within=unsigned(position%hunk);for(unsigned i=0;i<pcm.size();i++)if(pcm[i]!=int16_t((uint16_t(reference[within+i*2])<<8)|reference[within+i*2+1]))throw std::runtime_error("CD audio PCM byte order differs");
  std::cout<<"PASS: CHD direct reads, 34-track TOC, stored pregap, multiple hunks and invalid data LBAs.\n";return 0;
 }catch(const std::exception& e){std::cerr<<e.what()<<'\n';return 1;}
}
