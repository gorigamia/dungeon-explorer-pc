using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using DungeonExplorer;

class InputChecks {
 [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickAttachVirtual(int type, int axes, int buttons, int hats);
 [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickDetachVirtual(int index);
 [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SDL_JoystickOpen(int index);
 [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern void SDL_JoystickClose(IntPtr joystick);
 [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickSetVirtualButton(IntPtr joystick, int index, byte value);
 [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickSetVirtualAxis(IntPtr joystick, int index, short value);
 [DllImport("SDL2.dll", CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickSetVirtualHat(IntPtr joystick, int index, byte value);
 static void Check(bool value, string message) { if (!value) throw new Exception(message); }
 static int Main() {
  try {
   var profile = InputProfile.Create();
   string oldI = profile.Keyboard["I"], oldII = profile.Keyboard["II"];
   Check(InputProfile.Assign(profile.Keyboard, "I", oldII) == "II", "Conflito não informado");
   Check(profile.Keyboard["II"] == oldI, "Binding anterior não foi trocado");
   InputProfile.Assign(profile.Keyboard, "I", null); Check(!profile.Keyboard.ContainsKey("I"), "Remoção falhou");
   InputProfile.Assign(profile.Gamepad, "Menu", profile.Gamepad["Select"]);
   Check(profile.Gamepad["Select"] == profile.Gamepad["Menu"], "Select e menu longo devem poder compartilhar entrada");
   var resolved = profile.Resolve(new HashSet<string> { "key:Up", "key:Down", profile.Keyboard["II"] }, new HashSet<string>());
   Check(!resolved.Contains("Up") && !resolved.Contains("Down") && resolved.Contains("II"), "Resolução de ações incorreta");
   var json = new JavaScriptSerializer(); var saved = json.Deserialize<InputProfile>(json.Serialize(profile));
   Check(saved.Keyboard["II"] == oldI && saved.Gamepad["Menu"] == profile.Gamepad["Menu"], "Persistência do perfil falhou");
   Console.WriteLine("PASS: remapeamento, troca de conflitos, remoção, Select/menu longo, direções opostas e persistência.");
   SdlInput.Poll(0.3);
   int index = SDL_JoystickAttachVirtual(0, 2, 12, 1); Check(index >= 0, "Falha ao criar controle virtual de teste");
   IntPtr handle = SDL_JoystickOpen(index);
   try {
    var before = SdlInput.Poll(0.3); var pad = before.First(p => p.Name.Contains("Virtual")); string key = pad.DeviceKey;
    Check(SDL_JoystickSetVirtualButton(handle, 4, 1) == 0, "Injeção de botão falhou");
    Check(SDL_JoystickSetVirtualAxis(handle, 0, 20000) == 0, "Injeção de eixo falhou");
    Check(SDL_JoystickSetVirtualHat(handle, 0, 4) == 0, "Injeção de direcional falhou");
    pad = SdlInput.Poll(0.3).First(p => p.DeviceKey == key);
    Check(pad.Inputs.Contains("button:4") && pad.Inputs.Contains("axis:0:+") && pad.Inputs.Contains("hat:0:down"), "Entradas SDL2 não recebidas");
    profile.Gamepad["II"] = "button:4";
    Check(profile.Resolve(new HashSet<string>(), pad.Inputs).Contains("II"), "Botão real SDL2 não resolveu ação remapeada");
    SDL_JoystickSetVirtualButton(handle, 4, 0); SDL_JoystickSetVirtualAxis(handle, 0, 1000); SDL_JoystickSetVirtualHat(handle, 0, 0);
    pad = SdlInput.Poll(0.3).First(p => p.DeviceKey == key);
    Check(!pad.Inputs.Contains("button:4") && !pad.Inputs.Contains("axis:0:+") && !pad.Inputs.Contains("hat:0:down"), "Soltura/deadzone falhou");
    Console.WriteLine("PASS: SDL2 virtual — conexão, nome, botão, analógico, direcional, soltura e resolução de ação.");
   } finally { SDL_JoystickClose(handle); SDL_JoystickDetachVirtual(index); SdlInput.Poll(0.3); SdlInput.Close(); }
   return 0;
  } catch (Exception e) { Console.Error.WriteLine(e); SdlInput.Close(); return 1; }
 }
}
