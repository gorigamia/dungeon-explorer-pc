using System;
using System.Runtime.InteropServices;
class SessionChecks {
 static long audioSamples,clipped;static int peak;
 [StructLayout(LayoutKind.Sequential)]struct Info{public uint Width,Height;public ulong Frames,Clocks,Instructions;public uint AudioCount;}
 [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)]static extern IntPtr de_runtime_open(string path);
 [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl)]static extern void de_runtime_close(IntPtr session);
 [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr de_runtime_error(IntPtr session);
 [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl)]static extern int de_runtime_frame(IntPtr session,byte[] input,[Out] byte[] pixels,uint capacity,[Out] short[] audio,uint audioCapacity,out Info info);
 static ulong Exercise(string path,bool move){
  audioSamples=clipped=0;peak=0;
  IntPtr session=de_runtime_open(path);if(session==IntPtr.Zero)throw new Exception(Marshal.PtrToStringAnsi(de_runtime_error(session)));
  try{
   var input=new byte[5];var pixels=new byte[512*512*4];var audio=new short[32768];Info info=new Info();bool audible=false;
   while(info.Frames<1725){
    ulong frame=info.Frames;
    // Complete the actual registration/Member/Fighter menus before moving.
    input[0]=(byte)((frame>=360&&frame<365)?8:(frame>=400&&frame<405)?1:(frame>=450&&frame<455)?8:(frame>=500&&frame<505)?1:(frame>=900&&frame<905)?1:(frame>=1025&&frame<1085)?8:(frame>=1205&&frame<1210)?1:(frame>=1270&&frame<1275)?1:(move&&frame>=1395&&frame<1605)?64:0);
    int code=de_runtime_frame(session,input,pixels,(uint)pixels.Length/4,audio,(uint)audio.Length,out info);
    if(code!=0)throw new Exception(Marshal.PtrToStringAnsi(de_runtime_error(session)));
    Observe(info,audio);
    for(int i=0;i<info.AudioCount;i++)if(audio[i]!=0){audible=true;break;}
   }
   if(!audible)throw new Exception("A sessão não produziu amostras audíveis.");
   ulong hash=14695981039346656037UL;for(int i=0;i<info.Width*info.Height*4;i++){hash^=pixels[i];hash*=1099511628211UL;}
   Console.WriteLine("Session: frames="+info.Frames+" instructions="+info.Instructions+" audible="+audible+" movement="+move+" framebuffer="+hash);
   if(move){
    foreach(byte direction in new byte[]{128,16,32,64}){
     ulong before=WorldHash(pixels,info);Step(session,input,pixels,audio,24,direction,out info);
     if(before==WorldHash(pixels,info))throw new Exception("A direção "+direction+" não alterou a cena externa.");
    }
    Step(session,input,pixels,audio,12,2,out info);
    Step(session,input,pixels,audio,5,8,out info);Step(session,input,pixels,audio,30,0,out info);
    ulong paused=WorldHash(pixels,info);Step(session,input,pixels,audio,60,32,out info);
    if(paused!=WorldHash(pixels,info))throw new Exception("O mundo mudou com movimento durante a pausa Run.");
    // II closes the game's status submenu; Run opens it.
    Step(session,input,pixels,audio,5,2,out info);Step(session,input,pixels,audio,30,0,out info);
    ulong resumed=WorldHash(pixels,info);Step(session,input,pixels,audio,24,128,out info);
    if(resumed==WorldHash(pixels,info))throw new Exception("II não fechou o menu/restaurou o movimento.");
    Step(session,input,pixels,audio,3600,0,out info);
    if(clipped!=0)throw new Exception("Clipping detectado na saída PCM.");
    Console.WriteLine("PASS: four directions outdoors, status submenu pause/return and extended session; frames="+info.Frames+" instructions="+info.Instructions);
    Console.WriteLine("AUDIO stereoSamples="+audioSamples+" peak="+peak+" clipped="+clipped);
   }
   return hash;
  }finally{de_runtime_close(session);}
 }
 static ulong WorldHash(byte[] pixels,Info info){ulong hash=14695981039346656037UL;for(int i=0;i<info.Width*Math.Min(176,info.Height)*4;i++){hash^=pixels[i];hash*=1099511628211UL;}return hash;}
 static void Observe(Info info,short[] audio){
  if(info.Width<8||info.Width>512||info.Height<1||info.Height>512||info.AudioCount>audio.Length||info.AudioCount%2!=0)throw new Exception("Geometria inválida de vídeo/áudio.");
  audioSamples+=info.AudioCount/2;
  if(Math.Abs(audioSamples-info.Clocks*48000.0/7159090.0)>4)throw new Exception("PCM fora de sincronismo com o relógio nativo.");
  for(int i=0;i<info.AudioCount;i++){int value=audio[i];peak=Math.Max(peak,Math.Abs(value));if(value==32767||value==-32768)clipped++;}
 }
 static void Step(IntPtr session,byte[] input,byte[] pixels,short[] audio,int frames,byte buttons,out Info info){info=new Info();input[0]=buttons;for(int n=0;n<frames;n++){if(de_runtime_frame(session,input,pixels,(uint)pixels.Length/4,audio,(uint)audio.Length,out info)!=0)throw new Exception(Marshal.PtrToStringAnsi(de_runtime_error(session)));Observe(info,audio);}}
 static int Main(string[] args){try{ulong stationary=Exercise(args[0],false),moving=Exercise(args[0],true);if(stationary==moving)throw new Exception("A entrada de movimento não alterou o quadro da partida.");Console.WriteLine("PASS: native DLL/C# ABI, title/registration/Fighter sequence, audible PCM and tavern exit affecting the scene.");return 0;}catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}
