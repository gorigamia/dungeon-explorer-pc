using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace DungeonExplorer {
 public static class SdlInput {
  [StructLayout(LayoutKind.Sequential)] struct GuidBytes { public ulong First, Second; }
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_InitSubSystem(uint flags);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern void SDL_SetMainReady();
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern void SDL_QuitSubSystem(uint flags);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_SetHint(string name, string value);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern void SDL_PumpEvents();
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_PollEvent([Out] byte[] buffer);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_NumJoysticks();
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickGetDeviceInstanceID(int index);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SDL_JoystickOpen(int index);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern void SDL_JoystickClose(IntPtr joystick);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern void SDL_JoystickUpdate();
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SDL_JoystickName(IntPtr joystick);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SDL_JoystickPath(IntPtr joystick);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern GuidBytes SDL_JoystickGetGUID(IntPtr joystick);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern void SDL_JoystickGetGUIDString(GuidBytes guid, StringBuilder output, int capacity);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickNumButtons(IntPtr joystick);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickNumAxes(IntPtr joystick);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickNumHats(IntPtr joystick);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern byte SDL_JoystickGetButton(IntPtr joystick, int button);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern short SDL_JoystickGetAxis(IntPtr joystick, int axis);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern byte SDL_JoystickGetHat(IntPtr joystick, int hat);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_IsGameController(int index);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SDL_GameControllerOpen(int index);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern void SDL_GameControllerClose(IntPtr controller);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern byte SDL_GameControllerGetButton(IntPtr controller, int button);
  [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern short SDL_GameControllerGetAxis(IntPtr controller, int axis);
  sealed class Device { public IntPtr Handle, GameController; public string Name, Key; public short[] Centers; }
  static readonly Dictionary<int,Device> devices = new Dictionary<int,Device>();
  static readonly byte[] events = new byte[56];
  static bool initialized;
  const uint Flags = 0x200 | 0x2000 | 0x4000;
  public static bool Available { get { return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SDL2.dll")); } }
  static string Utf8(IntPtr pointer) {
   if (pointer == IntPtr.Zero) return "";
   int length = 0; while (Marshal.ReadByte(pointer, length) != 0 && length < 4096) length++;
   var bytes = new byte[length]; Marshal.Copy(pointer, bytes, 0, length); return Encoding.UTF8.GetString(bytes);
  }
  public static List<Platform.Pad> Poll(double deadzone) {
   if (!initialized) {
    SDL_SetMainReady();
    SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "0");
    if (SDL_InitSubSystem(Flags) != 0) throw new InvalidOperationException("Não foi possível iniciar a leitura dos controles SDL2.");
    initialized = true;
   }
   SDL_PumpEvents(); for (int i = 0; i < 256 && SDL_PollEvent(events) != 0; i++) { }
   SDL_JoystickUpdate();
   var active = new HashSet<int>(); var result = new List<Platform.Pad>();
   for (int index = 0; index < SDL_NumJoysticks(); index++) {
    int id = SDL_JoystickGetDeviceInstanceID(index); if (id < 0) continue; active.Add(id);
    Device device;
    if (!devices.TryGetValue(id, out device)) {
     IntPtr handle = SDL_JoystickOpen(index); if (handle == IntPtr.Zero) continue;
     var guid = new StringBuilder(33); SDL_JoystickGetGUIDString(SDL_JoystickGetGUID(handle), guid, 33);
     device = new Device { Handle = handle, Name = Utf8(SDL_JoystickName(handle)), Key = guid + "|" + Utf8(SDL_JoystickPath(handle)), Centers = new short[Math.Max(0, SDL_JoystickNumAxes(handle))] };
     for (int axis = 2; axis < device.Centers.Length; axis++) { short value = SDL_JoystickGetAxis(handle, axis); if (Math.Abs((int)value) > 30000) device.Centers[axis] = value; }
     devices[id] = device;
     if (SDL_IsGameController(index) != 0) device.GameController = SDL_GameControllerOpen(index);
    }
    var pad = new Platform.Pad { Id = (uint)id, Name = device.Name, DeviceKey = device.Key, X = 32768, Y = 32768, Pov = UInt32.MaxValue };
    for (int b = 0; b < Math.Min(64, SDL_JoystickNumButtons(device.Handle)); b++) if (SDL_JoystickGetButton(device.Handle, b) != 0) { pad.Inputs.Add("button:" + b); if (b < 32) pad.Buttons |= 1u << b; }
    for (int axis = 0; axis < Math.Min(16, device.Centers.Length); axis++) {
     int value = SDL_JoystickGetAxis(device.Handle, axis);
     if (axis == 0) pad.X = (uint)(value + 32768); if (axis == 1) pad.Y = (uint)(value + 32768);
     int delta = value - device.Centers[axis];
     if (delta < -32768 * deadzone) pad.Inputs.Add("axis:" + axis + ":-");
     if (delta > 32768 * deadzone) pad.Inputs.Add("axis:" + axis + ":+");
    }
    for (int hat = 0; hat < Math.Min(8, SDL_JoystickNumHats(device.Handle)); hat++) {
     byte value = SDL_JoystickGetHat(device.Handle, hat);
     if ((value & 1) != 0) pad.Inputs.Add("hat:" + hat + ":up"); if ((value & 2) != 0) pad.Inputs.Add("hat:" + hat + ":right");
     if ((value & 4) != 0) pad.Inputs.Add("hat:" + hat + ":down"); if ((value & 8) != 0) pad.Inputs.Add("hat:" + hat + ":left");
     if (hat == 0 && value != 0) pad.Pov = (uint)((value & 1) != 0 ? 0 : (value & 4) != 0 ? 18000 : (value & 8) != 0 ? 27000 : 9000);
    }
    if (device.GameController != IntPtr.Zero) {
     pad.Standardized = true;
     string[] names = { "a", "b", "x", "y", "back", "guide", "start", "leftstick", "rightstick", "leftshoulder", "rightshoulder", "up", "down", "left", "right", "misc", "paddle1", "paddle2", "paddle3", "paddle4", "touchpad" };
     for (int button = 0; button < names.Length; button++) if (SDL_GameControllerGetButton(device.GameController, button) != 0) pad.Inputs.Add("pad:" + names[button]);
     int x = SDL_GameControllerGetAxis(device.GameController, 0), y = SDL_GameControllerGetAxis(device.GameController, 1);
     if (x < -32768 * deadzone) pad.Inputs.Add("pad:left"); if (x > 32768 * deadzone) pad.Inputs.Add("pad:right");
     if (y < -32768 * deadzone) pad.Inputs.Add("pad:up"); if (y > 32768 * deadzone) pad.Inputs.Add("pad:down");
     if (pad.Inputs.Contains("pad:up")) pad.Pov = 0; else if (pad.Inputs.Contains("pad:down")) pad.Pov = 18000; else if (pad.Inputs.Contains("pad:left")) pad.Pov = 27000; else if (pad.Inputs.Contains("pad:right")) pad.Pov = 9000;
    }
    result.Add(pad);
   }
   foreach (int id in devices.Keys.Where(id => !active.Contains(id)).ToArray()) { Release(devices[id]); devices.Remove(id); }
   return result;
  }
  static void Release(Device device) { if (device.GameController != IntPtr.Zero) SDL_GameControllerClose(device.GameController); SDL_JoystickClose(device.Handle); }
  public static void Close() { foreach (var device in devices.Values) Release(device); devices.Clear(); if (initialized) SDL_QuitSubSystem(Flags); initialized = false; }
 }
}
