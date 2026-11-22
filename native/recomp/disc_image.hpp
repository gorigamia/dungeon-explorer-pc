#pragma once
#include "cd_registers.hpp"
#include <vector>
#include <string>
#include <cstring>
#include <cstdio>
#include <stdexcept>
extern "C" {
__declspec(dllimport) int de_open(const wchar_t*,void**);
__declspec(dllimport) void de_close(void*);
__declspec(dllimport) uint32_t de_hunk_bytes(void*);
__declspec(dllimport) uint32_t de_unit_bytes(void*);
__declspec(dllimport) uint64_t de_logical_bytes(void*);
__declspec(dllimport) int de_metadata(void*,uint32_t,char*,uint32_t);
__declspec(dllimport) int de_read(void*,uint32_t,uint8_t*,uint32_t);
__declspec(dllimport) void de_raw_sha1(void*,uint8_t*);
}
namespace de {
class DiscImage {
 struct Track {uint32_t logical,container,frames;bool data,raw;};
 void* handle=nullptr;std::vector<Track> tracks;std::vector<uint8_t> buffer;uint32_t cached=UINT32_MAX;
public:
 std::vector<CdRegisters::Track> toc;uint32_t leadout=0;std::array<uint8_t,20> sha1{};
 explicit DiscImage(const wchar_t* path){
  if(de_open(path,&handle)!=0)throw std::runtime_error("Cannot open CHD disc");
  try{
   unsigned hunk=de_hunk_bytes(handle);if(de_unit_bytes(handle)!=2448||!hunk||hunk>524288||hunk%2448)throw std::runtime_error("Unsupported CHD CD geometry");buffer.resize(hunk);de_raw_sha1(handle,sha1.data());
   uint32_t logical=0,container=0;
   for(unsigned i=0;i<100;i++){
    char text[4096],type[32],sub[32],pgtype[32],pgsub[32];unsigned number,frames,pregap,postgap;
    if(de_metadata(handle,i,text,sizeof(text))!=0)break;
    if(std::sscanf(text,"TRACK:%u TYPE:%31s SUBTYPE:%31s FRAMES:%u PREGAP:%u PGTYPE:%31s PGSUB:%31s POSTGAP:%u",&number,type,sub,&frames,&pregap,pgtype,pgsub,&postgap)!=8)throw std::runtime_error("Unsupported CHD track metadata");
    if(number!=tracks.size()+1||frames<=pregap||uint64_t(container+frames)*2448>de_logical_bytes(handle))throw std::runtime_error("Invalid CHD track extent");
    bool stored=pgtype[0]=='V',data=std::strcmp(type,"AUDIO")!=0;
    if(data&&std::strcmp(type,"MODE1_RAW")&&std::strcmp(type,"MODE1"))throw std::runtime_error("Unsupported CD data encoding");
    if(!stored)logical+=pregap;
    tracks.push_back({logical,container,frames,data,std::strcmp(type,"MODE1_RAW")==0});toc.push_back({logical+(stored?pregap:0),data});
    logical+=frames+postgap;container+=(frames+3u)&~3u;
   }
   if(tracks.empty()||tracks.size()>99)throw std::runtime_error("Invalid CHD table of contents");leadout=logical;
  }catch(...){de_close(handle);handle=nullptr;throw;}
 }
 ~DiscImage(){if(handle)de_close(handle);}
 DiscImage(const DiscImage&)=delete;DiscImage& operator=(const DiscImage&)=delete;
 bool read_audio(uint32_t lba,int16_t* output){
  for(const auto& track:tracks)if(lba>=track.logical&&lba-track.logical<track.frames){
   if(track.data)return false;
   uint64_t position=uint64_t(track.container+lba-track.logical)*2448;uint32_t block=uint32_t(position/buffer.size()),within=uint32_t(position%buffer.size());
   if(block!=cached){if(de_read(handle,block,buffer.data(),uint32_t(buffer.size()))!=0)throw std::runtime_error("CHD audio decompression failed");cached=block;}
   const auto* data=buffer.data()+within;for(unsigned i=0;i<1176;i++)output[i]=int16_t((uint16_t(data[i*2])<<8)|data[i*2+1]);return true;
  }return false;
 }
 bool read_sector(uint32_t lba,uint8_t* output){
  for(const auto& track:tracks)if(lba>=track.logical&&lba-track.logical<track.frames){
   if(!track.data)return false;
   uint64_t position=uint64_t(track.container+lba-track.logical)*2448;uint32_t block=uint32_t(position/buffer.size()),within=uint32_t(position%buffer.size());
   if(block!=cached){if(de_read(handle,block,buffer.data(),uint32_t(buffer.size()))!=0)throw std::runtime_error("CHD sector decompression failed");cached=block;}
   const uint8_t* sector=buffer.data()+within;
   if(track.raw){if(sector[0]!=0||sector[11]!=0||sector[15]!=1)return false;for(unsigned i=1;i<11;i++)if(sector[i]!=255)return false;sector+=16;}
   std::memcpy(output,sector,2048);return true;
  }
  return false;
 }
};
}
