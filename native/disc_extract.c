#include <libchdr/chd.h>
#include <stdio.h>
#include <stdlib.h>
#include <stdint.h>
#include <string.h>
#include "de_portable.h"

// Read-only extraction for reverse engineering. Tracks remain local user data.
#if DE_WINDOWS
int wmain(int argc,wchar_t **argv) {
#else
int main(int argc,char **argv) {
#endif
 if(argc!=3){fprintf(stderr,"usage: disc_extract input.chd existing-output-directory\n");return 2;}
#if DE_WINDOWS
 FILE *input=_wfopen(argv[1],L"rb");
#else
 FILE *input=fopen(argv[1],"rb");
#endif
 if(!input){perror("input");return 2;}
 chd_file *disc=NULL;chd_error error=chd_open_file(input,CHD_OPEN_READ,NULL,&disc);
 if(error){fprintf(stderr,"%s\n",chd_error_string(error));fclose(input);return 2;}
 const chd_header *header=chd_get_header(disc);
 if(header->unitbytes!=2448||header->hunkbytes%2448){fprintf(stderr,"unsupported CD layout\n");chd_close(disc);fclose(input);return 2;}
 uint8_t *hunk=malloc(header->hunkbytes);if(!hunk){chd_close(disc);fclose(input);return 2;}
 uint64_t start_frame=0;uint32_t cached=UINT32_MAX;int result=0;
 for(uint32_t index=0;index<1000;index++) {
  char metadata[4096];uint32_t length,tag;
  error=chd_get_metadata(disc,0,index,metadata,sizeof(metadata)-1,&length,&tag,NULL);
  if(error==CHDERR_METADATA_NOT_FOUND)break;
  if(error||length>=sizeof(metadata)){result=2;break;}metadata[length]=0;
  unsigned number,frames;char type[32],subtype[32];
  if(sscanf(metadata,"TRACK:%u TYPE:%31s SUBTYPE:%31s FRAMES:%u",&number,type,subtype,&frames)!=4)continue;
  printf("{\"track\":%u,\"type\":\"%s\",\"frames\":%u,\"containerStartFrame\":%llu}\n",number,type,frames,(unsigned long long)start_frame);
  if(!strcmp(type,"MODE1_RAW")) {
#if DE_WINDOWS
   wchar_t destination[32768];if(swprintf(destination,32768,L"%ls\\track%02u-mode1.bin",argv[2],number)<0){result=2;break;}
   FILE *out=_wfopen(destination,L"wbx");
#else
   char destination[32768];if(snprintf(destination,sizeof(destination),"%s/track%02u-mode1.bin",argv[2],number)<0){result=2;break;}
   FILE *out=fopen(destination,"wbx");
#endif
   if(!out){fprintf(stderr,"cannot create new track output\n");result=2;break;}
   unsigned valid=0,blank=0;
   for(unsigned frame=0;frame<frames;frame++) {
    uint64_t position=(start_frame+frame)*2448;uint32_t block=(uint32_t)(position/header->hunkbytes),within=(uint32_t)(position%header->hunkbytes);
    if(position+2448>header->logicalbytes){result=2;break;}
    if(cached!=block){error=chd_read(disc,block,hunk);if(error){fprintf(stderr,"%s\n",chd_error_string(error));result=2;break;}cached=block;}
    uint8_t *sector=hunk+within;int sync=sector[0]==0&&sector[11]==0&&sector[15]==1;
    for(int i=1;i<=10;i++)sync=sync&&sector[i]==255;
    if(sync)valid++;else {int zero=1;for(int i=0;i<2352;i++)if(sector[i]){zero=0;break;}if(zero)blank++;else {fprintf(stderr,"unexpected non-MODE1 sector at track %u frame %u\n",number,frame);result=2;break;}}
    if(fwrite(sector+16,1,2048,out)!=2048){result=2;break;}
   }
   if(fclose(out)!=0)result=2;
   printf("{\"extractedTrack\":%u,\"validMode1Sectors\":%u,\"blankSectors\":%u,\"complete\":%s}\n",number,valid,blank,result?"false":"true");
   if(result)break;
  }
  start_frame+=(frames+3u)&~3u;
 }
 free(hunk);chd_close(disc);fclose(input);return result;
}
