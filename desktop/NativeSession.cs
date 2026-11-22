using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
namespace DungeonExplorer {
 public sealed class NativeSession : IDisposable {
  [StructLayout(LayoutKind.Sequential)] struct Info { public uint Width,Height; public ulong Frames,Clocks,Instructions;public uint AudioCount; }
  [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern IntPtr de_runtime_open(string path);
  [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl)] static extern void de_runtime_close(IntPtr session);
  [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr de_runtime_error(IntPtr session);
  [DllImport("de_runtime_de1.dll",CallingConvention=CallingConvention.Cdecl)] static extern int de_runtime_frame(IntPtr session,byte[] inputs,[Out] byte[] pixels,uint pixelCapacity,[Out] short[] audio,uint audioCapacity,out Info info);
  [DllImport("de_runtime_de2.dll",EntryPoint="de_runtime_open",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern IntPtr cd_open(string media,string bios,string backup);
  [DllImport("de_runtime_de2.dll",EntryPoint="de_runtime_close",CallingConvention=CallingConvention.Cdecl)] static extern void cd_close(IntPtr session);
  [DllImport("de_runtime_de2.dll",EntryPoint="de_runtime_error",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr cd_error(IntPtr session);
  [DllImport("de_runtime_de2.dll",EntryPoint="de_runtime_frame",CallingConvention=CallingConvention.Cdecl)] static extern int cd_frame(IntPtr session,byte[] inputs,[Out] byte[] pixels,uint pixelCapacity,[Out] short[] audio,uint audioCapacity,out Info info);
  public static bool Available {get{return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"de_runtime_de1.dll"));}}
  public static string SupportedSha256="b6cceb5226c5be1e5339c95cdceef6ea4d31ecef428f24012953d8a38f44ecb8";
  public static string SupportedCdSha256="eddb9658a42ce8b5d8bbf76665bb181482bfe1e3371a4eea69879f3a8fc5a45c";
  public static string SupportedBiosSha256="cadac2725711b3c442bcf237b02f5a5210c96f17625c35fa58f009e0ed39e4db";
  public static bool CdAvailable {get{return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"de_runtime_de2.dll"))&&ChdReader.Available;}}
  readonly bool cd;
  readonly IntPtr handle;readonly Dispatcher dispatcher;readonly Action<byte[],int,int> present;readonly Action<string> stopped;
  volatile bool disposed,paused;byte[] inputs=new byte[5];int pending;
  public NativeSession(int game,string path,string bios,Dispatcher dispatcher,Action<byte[],int,int> present,Action<string> stopped){
   this.dispatcher=dispatcher;this.present=present;this.stopped=stopped;cd=game==2;
   handle=cd?cd_open(path,bios,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"local/user/saves/dungeon-explorer-ii-usa.bram")):de_runtime_open(path);
   if(handle==IntPtr.Zero)throw new InvalidOperationException(Marshal.PtrToStringAnsi(cd?cd_error(IntPtr.Zero):de_runtime_error(IntPtr.Zero)));
  }
  public void Start(){var thread=new Thread(Run){IsBackground=true,Name="Dungeon Explorer native session"};thread.Start();}
  public void SetInput(byte[] state){Interlocked.Exchange(ref inputs,state);}
  public void Pause(bool value){paused=value;}
  void Run(){
   GameAudio sound=null;
   try{
    sound=new GameAudio();var pixels=new byte[512*512*4];var audio=new short[32768];var clock=Stopwatch.StartNew();double offset=0;bool wasPaused=false;
    while(!disposed){
     if(paused){if(!wasPaused){sound.Pause(true);wasPaused=true;}Thread.Sleep(10);continue;}
     if(wasPaused){sound.Pause(false);clock.Restart();offset=-1;wasPaused=false;}
     Info info;int result=cd?cd_frame(handle,inputs,pixels,(uint)pixels.Length/4,audio,(uint)audio.Length,out info):de_runtime_frame(handle,inputs,pixels,(uint)pixels.Length/4,audio,(uint)audio.Length,out info);
     if(result!=0)throw new InvalidOperationException(Marshal.PtrToStringAnsi(cd?cd_error(handle):de_runtime_error(handle)));
     if(offset<0)offset=info.Clocks/7159090.0;
     sound.Queue(audio,(int)info.AudioCount);
     if(Interlocked.CompareExchange(ref pending,1,0)==0){
      var copy=new byte[info.Width*info.Height*4];Buffer.BlockCopy(pixels,0,copy,0,copy.Length);int width=(int)info.Width,height=(int)info.Height;
      dispatcher.BeginInvoke(new Action(delegate{try{if(!disposed)present(copy,width,height);}finally{Interlocked.Exchange(ref pending,0);}}));
     }
     double deadline=info.Clocks/7159090.0-offset;
     while(!disposed&&!paused&&clock.Elapsed.TotalSeconds<deadline)Thread.Sleep(1);
    }
   }catch(Exception error){if(!disposed)dispatcher.BeginInvoke(new Action(delegate{if(!disposed)stopped(error.Message);}));}
   finally{if(sound!=null)sound.Dispose();if(cd)cd_close(handle);else de_runtime_close(handle);}
  }
  public void Dispose(){disposed=true;}
 }
}
