using System;
using System.Runtime.InteropServices;
namespace DungeonExplorer {
 public sealed class GameAudio : IDisposable {
  [StructLayout(LayoutKind.Sequential)] struct Spec { public int Frequency; public ushort Format; public byte Channels,Silence;public ushort Samples,Padding;public uint Size;public IntPtr Callback,User; }
  [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)] static extern int SDL_InitSubSystem(uint flags);
  [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)] static extern uint SDL_OpenAudioDevice(IntPtr device,int capture,ref Spec desired,out Spec obtained,int changes);
  [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)] static extern void SDL_PauseAudioDevice(uint device,int pause);
  [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)] static extern int SDL_QueueAudio(uint device,short[] samples,uint bytes);
  [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)] static extern uint SDL_GetQueuedAudioSize(uint device);
  [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)] static extern void SDL_ClearQueuedAudio(uint device);
  [DllImport("SDL2.dll",CallingConvention=CallingConvention.Cdecl)] static extern void SDL_CloseAudioDevice(uint device);
  uint device;
  public GameAudio(){
   if(SDL_InitSubSystem(0x10)!=0)throw new InvalidOperationException("Não foi possível iniciar o áudio do jogo.");
   var desired=new Spec{Frequency=48000,Format=0x8010,Channels=2,Samples=1024};Spec obtained;
   device=SDL_OpenAudioDevice(IntPtr.Zero,0,ref desired,out obtained,0);
   if(device==0)throw new InvalidOperationException("Não foi possível abrir a saída de áudio padrão.");
   SDL_PauseAudioDevice(device,0);
  }
  public void Queue(short[] samples,int count){if(device==0||count<=0)return;if(SDL_GetQueuedAudioSize(device)>38400)SDL_ClearQueuedAudio(device);if(SDL_QueueAudio(device,samples,(uint)count*2)!=0)throw new InvalidOperationException("Falha na saída de áudio do jogo.");}
  public void Pause(bool pause){if(device==0)return;SDL_PauseAudioDevice(device,pause?1:0);if(pause)SDL_ClearQueuedAudio(device);}
  public void Dispose(){if(device!=0){SDL_CloseAudioDevice(device);device=0;}}
 }
}
