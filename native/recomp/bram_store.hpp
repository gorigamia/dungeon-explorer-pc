#pragma once
#include "cd_registers.hpp"
#include <filesystem>
#include <fstream>
#include <algorithm>
#ifndef NOMINMAX
#define NOMINMAX
#endif
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>
namespace de {
class BramStore {
 std::filesystem::path path;
public:
 explicit BramStore(const wchar_t* filename):path(filename){if(path.empty())throw std::runtime_error("Backup memory path is empty");}
 void load(CdRegisters& drive){
  if(std::filesystem::exists(path)){
   std::ifstream file(path,std::ios::binary|std::ios::ate);if(!file||file.tellg()!=2048)throw std::runtime_error("Backup memory must contain exactly 2048 bytes");
   file.seekg(0);file.read(reinterpret_cast<char*>(drive.bram.data()),drive.bram.size());if(!file)throw std::runtime_error("Cannot read backup memory");drive.bram_dirty=false;
  }else{
   drive.bram.fill(0);const uint8_t header[]={'H','U','B','M',0,0x88,0x10,0x80};std::copy(header,header+8,drive.bram.begin());drive.bram_dirty=true;flush(drive);
  }
 }
 void flush(CdRegisters& drive){
  if(!drive.bram_dirty)return;
  if(!path.parent_path().empty())std::filesystem::create_directories(path.parent_path());
  auto temporary=path;temporary+=L".pending";
  {std::ofstream file(temporary,std::ios::binary|std::ios::trunc);file.write(reinterpret_cast<const char*>(drive.bram.data()),drive.bram.size());file.flush();if(!file)throw std::runtime_error("Cannot write backup memory checkpoint");}
  if(!MoveFileExW(temporary.c_str(),path.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH))throw std::runtime_error("Cannot commit backup memory checkpoint");
  drive.bram_dirty=false;
 }
};
}
