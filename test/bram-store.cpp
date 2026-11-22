#include "../native/recomp/bram_store.hpp"
#include <iostream>
static void check(bool pass,const char* message){if(!pass)throw std::runtime_error(message);}
int wmain(int argc,wchar_t** argv){
 try{
  if(argc!=2)return 2;std::filesystem::path directory(argv[1]);std::filesystem::create_directories(directory);auto path=directory/L"backup.bram";
  de::CdRegisters first;de::BramStore store(path.c_str());store.load(first);
  check(std::filesystem::file_size(path)==2048&&first.bram[0]=='H'&&first.bram[7]==0x80,"Fresh backup profile is invalid");
  first.bram[100]=55;first.bram_dirty=true;store.flush(first);de::CdRegisters second;store.load(second);check(second.bram[100]==55&&!second.bram_dirty,"Backup did not survive reopen");
  auto pending=path;pending+=L".pending";std::filesystem::create_directory(pending);first.bram[100]=7;first.bram_dirty=true;
  bool failed=false;try{store.flush(first);}catch(const std::exception&){failed=true;}check(failed&&first.bram_dirty,"Write failure was hidden");store.load(second);check(second.bram[100]==55,"Failed checkpoint damaged the previous save");
  std::filesystem::remove(pending);store.flush(first);store.load(second);check(second.bram[100]==7,"Retry did not commit the new save");
  auto invalid=directory/L"invalid.bram";{std::ofstream file(invalid,std::ios::binary);file<<"bad";}
  failed=false;try{de::BramStore broken(invalid.c_str());broken.load(second);}catch(const std::exception&){failed=true;}
  check(failed&&std::filesystem::file_size(invalid)==3,"Malformed backup was overwritten");
  std::cout<<"PASS: formatted BRAM, reopen, atomic replacement, failed-write recovery and malformed-file preservation.\n";return 0;
 }catch(const std::exception& e){std::cerr<<e.what()<<'\n';return 1;}
}
