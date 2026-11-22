using System;
using System.IO;
using System.Runtime.InteropServices;
// Headless session driver: step <frames> <player1 mask>, capture <ppm path>, quit.
class SessionProbe {
 [StructLayout(LayoutKind.Sequential)] struct Info { public uint Width,Height;public ulong Frames,Clocks,Instructions;public uint AudioCount; }
 [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern IntPtr de_runtime_open(string path);
 [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl)] static extern void de_runtime_close(IntPtr session);
 [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr de_runtime_error(IntPtr session);
 [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl)] static extern int de_runtime_frame(IntPtr session,byte[] input,[Out] byte[] pixels,uint capacity,[Out] short[] audio,uint audioCapacity,out Info info);
 [DllImport("de_runtime_de2.dll",EntryPoint="de_runtime_open",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern IntPtr cd_open(string disc,string bios,string backup);
 [DllImport("de_runtime_de2.dll",EntryPoint="de_runtime_close",CallingConvention=CallingConvention.Cdecl)] static extern void cd_close(IntPtr session);
 [DllImport("de_runtime_de2.dll",EntryPoint="de_runtime_error",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr cd_error(IntPtr session);
 [DllImport("de_runtime_de2.dll",EntryPoint="de_runtime_dump",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern int cd_dump(IntPtr session,string prefix);
 [DllImport("de_runtime_de2.dll",EntryPoint="de_runtime_frame",CallingConvention=CallingConvention.Cdecl)] static extern int cd_frame(IntPtr session,byte[] input,[Out] byte[] pixels,uint capacity,[Out] short[] audio,uint audioCapacity,out Info info);
 static bool cd;
 static IntPtr Error(IntPtr session){return cd?cd_error(session):de_runtime_error(session);}
 static int Main(string[] args) {
  if(args.Length==0)return 2;cd=args[0]=="--cd";if(cd&&args.Length<4)return 2;
  IntPtr session=cd?cd_open(args[1],args[2],args[3]):de_runtime_open(args[0]);if(session==IntPtr.Zero){Console.Error.WriteLine(Marshal.PtrToStringAnsi(Error(session)));return 1;}
  try {
   byte[] input=new byte[5],pixels=new byte[512*512*4];short[] audio=new short[32768];Info info=new Info();string line;
   Console.WriteLine("READY");
   int scriptIndex=cd?4:1;TextReader commands=args.Length>scriptIndex?File.OpenText(args[scriptIndex]):Console.In;
   while(true){
    line=commands.ReadLine();
    if(line==null){if(commands==Console.In)break;commands.Dispose();commands=Console.In;continue;}
    if(string.IsNullOrWhiteSpace(line)||line.StartsWith("#"))continue;
    string[] command=line.Split(new[]{' '},3);
    if(command[0]=="quit")break;
    if(command[0]=="step"){
     int frames=int.Parse(command[1]);input[0]=byte.Parse(command[2]);double energy=0;long samples=0;
     for(int n=0;n<frames;n++){
      int result=cd?cd_frame(session,input,pixels,(uint)pixels.Length/4,audio,(uint)audio.Length,out info):de_runtime_frame(session,input,pixels,(uint)pixels.Length/4,audio,(uint)audio.Length,out info);
      if(result!=0){string prefix=Environment.GetEnvironmentVariable("DE_DUMP_PREFIX");if(cd&&!string.IsNullOrWhiteSpace(prefix)){Console.Error.WriteLine("SNAPSHOT "+prefix+" result="+cd_dump(session,prefix)+" frame="+info.Frames);if(info.Width>0&&info.Width*info.Height<=512*512)SaveFrame(prefix+"-frame.ppm",info,pixels);}throw new Exception(Marshal.PtrToStringAnsi(Error(session)));}
      for(int i=0;i<info.AudioCount;i++){energy+=(double)audio[i]*audio[i];samples++;}
     }
     Console.WriteLine("FRAME "+info.Frames+" instructions="+info.Instructions+" audioRms="+(samples==0?0:Math.Sqrt(energy/samples)).ToString("F2"));
    }else if(command[0]=="dump"){
     if(!cd||cd_dump(session,line.Substring(5))!=0)throw new Exception("Cannot dump native CD session");
    }else if(command[0]=="capture"){
     SaveFrame(line.Substring(8),info,pixels);
     Console.WriteLine("SAVED "+info.Frames);
    }else throw new Exception("Unknown command");
   }
   return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}finally{if(cd)cd_close(session);else de_runtime_close(session);}
 }
 static void SaveFrame(string path,Info info,byte[] pixels){using(var file=File.Create(path)){byte[] header=System.Text.Encoding.ASCII.GetBytes("P6\n"+info.Width+" "+info.Height+"\n255\n");file.Write(header,0,header.Length);for(int i=0;i<info.Width*info.Height;i++){file.WriteByte(pixels[i*4+2]);file.WriteByte(pixels[i*4+1]);file.WriteByte(pixels[i*4]);}}}
}
