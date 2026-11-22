using System;
using System.Collections.Generic;

namespace DungeonExplorer {
 public sealed class InputProfile {
  public string DeviceKey = "", DeviceName = "";
  public Dictionary<string,string> Keyboard = new Dictionary<string,string>();
  public Dictionary<string,string> Gamepad = new Dictionary<string,string>();
  public double Deadzone = 0.3;
  public bool HasConfiguredGamepad = false;
  public static readonly string[] Actions = { "Up", "Down", "Left", "Right", "I", "II", "Select", "Run", "Menu" };
  public static InputProfile Create() {
   var p = new InputProfile();
   string[] keys = { "Up", "Down", "Left", "Right", "X", "Z", "RightShift", "Return", "Escape" };
   string[] pad = { "hat:0:up", "hat:0:down", "hat:0:left", "hat:0:right", "button:1", "button:0", "button:6", "button:7", "button:6" };
   for (int i = 0; i < Actions.Length; i++) { p.Keyboard[Actions[i]] = "key:" + keys[i]; p.Gamepad[Actions[i]] = pad[i]; }
   return p;
  }
  public void SetControllerDefaults(bool standardized) {
   Gamepad = Create().Gamepad;
   if (standardized) {
    string[] values = { "pad:up", "pad:down", "pad:left", "pad:right", "pad:b", "pad:a", "pad:back", "pad:start", "pad:back" };
    for (int i = 0; i < Actions.Length; i++) Gamepad[Actions[i]] = values[i];
   }
  }
  // Reusing a binding swaps the previous action, so no input silently invokes two actions.
  public static string Assign(Dictionary<string,string> map, string action, string token) {
   if (Array.IndexOf(Actions, action) < 0) throw new ArgumentException("Ação inválida.");
   string conflict = null, previous; map.TryGetValue(action, out previous);
   foreach (var item in map) if (item.Key != action && item.Value == token && !String.IsNullOrEmpty(token) && !((action == "Menu" && item.Key == "Select") || (action == "Select" && item.Key == "Menu"))) { conflict = item.Key; break; }
   if (conflict != null) { if (String.IsNullOrEmpty(previous)) map.Remove(conflict); else map[conflict] = previous; }
   if (String.IsNullOrEmpty(token)) map.Remove(action); else map[action] = token;
   return conflict;
  }
  public HashSet<string> Resolve(ISet<string> keys, ISet<string> pad) {
   var result = new HashSet<string>();
   foreach (string action in Actions) {
    string token;
    if ((Keyboard.TryGetValue(action, out token) && keys.Contains(token)) || (Gamepad.TryGetValue(action, out token) && pad.Contains(token))) result.Add(action);
   }
   // Opposing directions cancel instead of sending an impossible pair to the console.
   if (result.Contains("Up") && result.Contains("Down")) { result.Remove("Up"); result.Remove("Down"); }
   if (result.Contains("Left") && result.Contains("Right")) { result.Remove("Left"); result.Remove("Right"); }
   return result;
  }
  public static string Label(string token) {
   if (String.IsNullOrEmpty(token)) return "Não definido";
   if (token.StartsWith("pad:")) {
    switch (token.Substring(4)) { case "a": return "A / ✕"; case "b": return "B / ○"; case "x": return "X / □"; case "y": return "Y / △"; case "back": return "Select / Back"; case "start": return "Run / Start"; case "up": return "Direcional ↑"; case "down": return "Direcional ↓"; case "left": return "Direcional ←"; case "right": return "Direcional →"; default: return token.Substring(4); }
   }
   if (token.StartsWith("key:")) {
    string key = token.Substring(4);
    switch (key) { case "Up": return "↑"; case "Down": return "↓"; case "Left": return "←"; case "Right": return "→"; case "Return": return "Enter"; case "RightShift": return "Shift direito"; case "LeftShift": return "Shift esquerdo"; case "Escape": return "ESC"; case "Space": return "Espaço"; }
    return key;
   }
   string[] parts = token.Split(':'); int number;
   if (parts.Length > 1 && Int32.TryParse(parts[1], out number)) {
    if (parts[0] == "button") return "Botão " + (number + 1);
    if (parts[0] == "axis" && parts.Length == 3) return "Eixo " + (number+1) + " " + parts[2];
    if (parts[0] == "hat" && parts.Length == 3) return "Direcional " + (parts[2] == "up" ? "↑" : parts[2] == "down" ? "↓" : parts[2] == "left" ? "←" : "→");
   }
   return token;
  }
 }
}
