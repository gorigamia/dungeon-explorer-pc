using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace DungeonExplorer {
 public static class Platform {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct JoyCaps {
   public ushort Mid, Pid; [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Name;
   public uint Xmin, Xmax, Ymin, Ymax, Zmin, Zmax, Buttons, PeriodMin, PeriodMax, Rmin, Rmax, Umin, Umax, Vmin, Vmax, Caps, MaxAxes, NumAxes, MaxButtons;
   [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string RegKey;
   [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] public string Oem;
  }
  [StructLayout(LayoutKind.Sequential)] public struct JoyState {
   public uint Size, Flags, X, Y, Z, R, U, V, Buttons, ButtonNumber, Pov, Reserved1, Reserved2;
  }
  [DllImport("winmm.dll", EntryPoint="joyGetDevCapsW", CharSet=CharSet.Unicode)] static extern uint JoyCapsNative(UIntPtr id, out JoyCaps caps, uint size);
  [DllImport("winmm.dll", EntryPoint="joyGetPosEx")] static extern uint JoyRead(uint id, ref JoyState state);
  public sealed class Pad { public uint Id; public string Name, DeviceKey; public bool Standardized; public uint Buttons, X, Y, Pov; public HashSet<string> Inputs = new HashSet<string>(); }
  public static List<Pad> Controllers() { return Controllers(0.3); }
  public static List<Pad> Controllers(double deadzone) {
   if (SdlInput.Available) return SdlInput.Poll(deadzone);
   var pads = new List<Pad>();
   for (uint id = 0; id < 16; id++) {
    var state = new JoyState { Size = (uint)Marshal.SizeOf(typeof(JoyState)), Flags = 255 };
    if (JoyRead(id, ref state) != 0) continue;
    JoyCaps caps; string name = "Controle Windows " + (id+1);
    if (JoyCapsNative((UIntPtr)id, out caps, (uint)Marshal.SizeOf(typeof(JoyCaps))) == 0 && !String.IsNullOrWhiteSpace(caps.Name)) name = ControllerName(caps, id);
    var pad = new Pad { Id = id, Name = name, DeviceKey = "winmm:" + name + ":" + id, Buttons = state.Buttons, X = state.X, Y = state.Y, Pov = state.Pov };
    for (int b = 0; b < 32; b++) if ((state.Buttons & (1u << b)) != 0) pad.Inputs.Add("button:" + b);
    if (state.X < 32768 * (1-deadzone)) pad.Inputs.Add("axis:0:-"); if (state.X > 32768 * (1+deadzone)) pad.Inputs.Add("axis:0:+");
    if (state.Y < 32768 * (1-deadzone)) pad.Inputs.Add("axis:1:-"); if (state.Y > 32768 * (1+deadzone)) pad.Inputs.Add("axis:1:+");
    if (state.Pov <= 4500 || state.Pov >= 31500 && state.Pov <= 36000) pad.Inputs.Add("hat:0:up");
    if (state.Pov >= 4500 && state.Pov <= 13500) pad.Inputs.Add("hat:0:right");
    if (state.Pov >= 13500 && state.Pov <= 22500) pad.Inputs.Add("hat:0:down");
    if (state.Pov >= 22500 && state.Pov <= 31500) pad.Inputs.Add("hat:0:left");
    pads.Add(pad);
   }
   return pads;
  }
  static string ControllerName(JoyCaps caps, uint id) {
   const string root = @"System\CurrentControlSet\Control\MediaProperties\PrivateProperties\Joystick\";
   try {
    using (var settings = Registry.CurrentUser.OpenSubKey(root + caps.RegKey + @"\CurrentJoystickSettings")) {
     string oem = settings == null ? null : settings.GetValue("Joystick" + (id+1) + "OEMName") as string;
     if (!String.IsNullOrEmpty(oem)) {
      foreach (var hive in new [] { Registry.CurrentUser, Registry.LocalMachine }) {
       using (var product = hive.OpenSubKey(root + @"OEM\" + oem)) {
        string productName = product == null ? null : product.GetValue("OEMName") as string;
        if (!String.IsNullOrWhiteSpace(productName)) return productName;
       }
      }
     }
    }
   } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { }
   return caps.Name;
  }
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct WaveCaps {
   public ushort Mid, Pid; public uint Driver;
   [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Name;
   public uint Formats; public ushort Channels, Reserved; public uint Support;
  }
  [StructLayout(LayoutKind.Sequential, Pack=2)] struct WaveFormat { public ushort Tag, Channels; public uint SamplesPerSec, AvgBytesPerSec; public ushort BlockAlign, BitsPerSample, Extra; }
  [StructLayout(LayoutKind.Sequential)] struct WaveHeader { public IntPtr Data; public uint Length, Recorded; public UIntPtr User; public uint Flags, Loops; public IntPtr Next; public UIntPtr Reserved; }
  [DllImport("winmm.dll")] static extern uint waveOutGetNumDevs();
  [DllImport("winmm.dll", CharSet=CharSet.Unicode)] static extern uint waveOutGetDevCapsW(UIntPtr id, out WaveCaps caps, uint size);
  [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr handle, uint device, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
  [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr handle, IntPtr header, uint size);
  [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr handle, IntPtr header, uint size);
  [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr handle, IntPtr header, uint size);
  [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr handle);
  [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr handle);
  public static List<string> AudioDevices() {
   var result = new List<string> { "Padrão do Windows" };
   for (uint id = 0; id < waveOutGetNumDevs(); id++) { WaveCaps caps; result.Add(waveOutGetDevCapsW((UIntPtr)id, out caps, (uint)Marshal.SizeOf(typeof(WaveCaps))) == 0 ? caps.Name : "Saída " + id); }
   return result;
  }
  public static Task Chime(int deviceIndex, double volume) {
   return Task.Run(delegate {
    if (volume <= 0) return;
    const int rate = 22050; int samples = rate / 4;
    var data = new byte[samples * 2];
    for (int i = 0; i < samples; i++) {
     double t = (double)i / rate, envelope = Math.Min(1, t * 100) * Math.Exp(-t * 18);
     short value = (short)(Math.Sin(2 * Math.PI * (t < 0.09 ? 660 : 880) * t) * envelope * 10000 * Math.Max(0, Math.Min(1, volume)));
     data[i*2] = (byte)value; data[i*2+1] = (byte)(value >> 8);
    }
    var format = new WaveFormat { Tag = 1, Channels = 1, SamplesPerSec = rate, AvgBytesPerSec = rate * 2, BlockAlign = 2, BitsPerSample = 16 };
    IntPtr output;
    if (waveOutOpen(out output, deviceIndex <= 0 ? UInt32.MaxValue : (uint)(deviceIndex-1), ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0) throw new InvalidOperationException("Dispositivo de áudio indisponível. Selecione outra saída.");
    IntPtr pcm = IntPtr.Zero, header = IntPtr.Zero; bool prepared = false;
    uint headerSize = (uint)Marshal.SizeOf(typeof(WaveHeader));
    try {
     pcm = Marshal.AllocHGlobal(data.Length); Marshal.Copy(data, 0, pcm, data.Length);
     header = Marshal.AllocHGlobal((int)headerSize);
     Marshal.StructureToPtr(new WaveHeader { Data = pcm, Length = (uint)data.Length }, header, false);
     if (waveOutPrepareHeader(output, header, headerSize) != 0) throw new InvalidOperationException("Falha ao preparar som.");
     prepared = true;
     if (waveOutWrite(output, header, headerSize) != 0) throw new InvalidOperationException("Falha ao reproduzir som.");
     for (int wait = 0; wait < 100; wait++) { if ((((WaveHeader)Marshal.PtrToStructure(header, typeof(WaveHeader))).Flags & 1) != 0) break; Thread.Sleep(10); }
    } finally {
     waveOutReset(output);
     if (prepared) waveOutUnprepareHeader(output, header, headerSize);
     waveOutClose(output);
     if (header != IntPtr.Zero) Marshal.FreeHGlobal(header);
     if (pcm != IntPtr.Zero) Marshal.FreeHGlobal(pcm);
    }
   });
  }
 }
}
