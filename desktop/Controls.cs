using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DungeonExplorer {
 public sealed partial class App {
  string captureAction, captureColumn, deviceSignature;
  DateTime captureUntil;
  HashSet<string> captureBlocked = new HashSet<string>();
  bool controlsReady, syncingDevices, captureConsumed;
  List<Platform.Pad> latestPads = new List<Platform.Pad>();
  Dictionary<string,Button> keyboardButtons = new Dictionary<string,Button>(), padButtons = new Dictionary<string,Button>();
  Dictionary<string,Border> liveIndicators = new Dictionary<string,Border>();
  static readonly string[] ActionNames = { "↑  Cima", "↓  Baixo", "←  Esquerda", "→  Direita", "I  ·  Magia / confirmar", "II  ·  Arma / cancelar", "Select  ·  Trocar magia", "Run  ·  Iniciar / pausar", "Menu  ·  Segurar 0,7 s" };
  string ProfileKey { get { return "game:" + (Math.Max(0, Get<ComboBox>("ControlGame").SelectedIndex)+1) + "/player:" + (Math.Max(0, Get<ComboBox>("ControlPlayer").SelectedIndex)+1); } }
  InputProfile Profile {
   get {
    if (prefs.Profiles == null) prefs.Profiles = new Dictionary<string,InputProfile>();
    InputProfile profile;
    if (!prefs.Profiles.TryGetValue(ProfileKey, out profile) || profile == null) prefs.Profiles[ProfileKey] = profile = InputProfile.Create();
    if (profile.Keyboard == null) profile.Keyboard = new Dictionary<string,string>();
    if (profile.Gamepad == null) profile.Gamepad = new Dictionary<string,string>();
    profile.Deadzone = Math.Max(0.15, Math.Min(0.85, profile.Deadzone));
    return profile;
   }
  }
  void InitializeControls() {
   Get<ComboBox>("ControlGame").SelectedIndex = 0; Get<ComboBox>("ControlPlayer").SelectedIndex = 0;
   using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("art.controller")) {
    var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = stream; image.EndInit(); image.Freeze();
    var brush = (ImageBrush)window.FindName("ControllerPhoto"); brush.ImageSource = image;
   }
   Get<ComboBox>("ControlGame").SelectionChanged += delegate { if (controlsReady) ChangeProfile(); };
   Get<ComboBox>("ControlPlayer").SelectionChanged += delegate { if (controlsReady) ChangeProfile(); };
   Get<ComboBox>("ControlDevice").SelectionChanged += delegate {
    if (!controlsReady || syncingDevices) return;
    CancelBinding(); var item = Get<ComboBox>("ControlDevice").SelectedItem as ComboBoxItem;
    if (item == null) return;
    Profile.DeviceKey = item.Tag as string ?? ""; Profile.DeviceName = item.Content as string ?? "";
    var pad = latestPads.FirstOrDefault(p => p.DeviceKey == Profile.DeviceKey);
    if (!Profile.HasConfiguredGamepad && pad != null) Profile.SetControllerDefaults(pad.Standardized);
    RefreshBindingLabels(); Save();
    Text("ControlsStatus").Text = "Dispositivo deste perfil salvo. Pressione as entradas para testar.";
   };
   Wire("CancelCapture", delegate { CancelBinding(); });
   Wire("ResetBindings", delegate {
    CancelBinding(); var old = Profile; var replacement = InputProfile.Create(); replacement.DeviceKey = old.DeviceKey; replacement.DeviceName = old.DeviceName;
    var pad = latestPads.FirstOrDefault(p => p.DeviceKey == old.DeviceKey); replacement.SetControllerDefaults(pad != null && pad.Standardized);
    prefs.Profiles[ProfileKey] = replacement; BuildRows(); Save(); Text("ControlsStatus").Text = "Padrões deste jogo e jogador restaurados.";
   });
   controlsReady = true; BuildRows(); SyncDevicePicker(true);
  }
  void ChangeProfile() { CancelBinding(); BuildRows(); SyncDevicePicker(true); }
  void BuildRows() {
   bool secondGame = Get<ComboBox>("ControlGame").SelectedIndex == 1;
   Text("HintSelectText").Text = secondGame ? "SELECT · escolher poção" : "SELECT · trocar magia";
   Text("HintRunText").Text = secondGame ? "RUN · pausa / reviver" : "RUN · iniciar / pausa";
   var rows = Get<StackPanel>("MappingRows"); rows.Children.Clear(); keyboardButtons.Clear(); padButtons.Clear(); liveIndicators.Clear();
   for (int i = 0; i < InputProfile.Actions.Length; i++) {
    string action = InputProfile.Actions[i];
    var grid = new Grid { Margin = new Thickness(0,2,0,2) };
    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.1, GridUnitType.Star) });
    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
    string description = ActionNames[i];
    if (action == "Select" && Get<ComboBox>("ControlGame").SelectedIndex == 1) description = "Select  ·  Escolher poção";
    if (action == "Run" && Get<ComboBox>("ControlGame").SelectedIndex == 1) description = "Run  ·  Pausa / reviver";
    var label = new TextBlock { Text = description, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    grid.Children.Add(label);
    Button keyboard = MappingButton(action, "Keyboard"), pad = MappingButton(action, "Gamepad");
    Grid.SetColumn(keyboard, 1); Grid.SetColumn(pad, 2); grid.Children.Add(keyboard); grid.Children.Add(pad);
    keyboardButtons[action] = keyboard; padButtons[action] = pad;
    var indicator = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = Brush("#38424C"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    Grid.SetColumn(indicator, 3); grid.Children.Add(indicator); liveIndicators[action] = indicator;
    rows.Children.Add(grid);
   }
   RefreshBindingLabels();
  }
  Button MappingButton(string action, string column) {
   var button = new Button { Padding = new Thickness(8,5,8,5), Margin = new Thickness(0,0,8,0), FontSize = 12, HorizontalContentAlignment = HorizontalAlignment.Center };
   System.Windows.Automation.AutomationProperties.SetName(button, action + " · " + (column == "Keyboard" ? "teclado" : "controle"));
   button.Click += delegate { BeginBinding(action, column); };
   return button;
  }
  static SolidColorBrush Brush(string color) { var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(color); brush.Freeze(); return brush; }
  void RefreshBindingLabels() {
   foreach (string action in InputProfile.Actions) {
    string key, pad; Profile.Keyboard.TryGetValue(action, out key); Profile.Gamepad.TryGetValue(action, out pad);
    if (keyboardButtons.ContainsKey(action)) keyboardButtons[action].Content = captureAction == action && captureColumn == "Keyboard" ? "Pressione a tecla…" : InputProfile.Label(key);
    if (padButtons.ContainsKey(action)) padButtons[action].Content = captureAction == action && captureColumn == "Gamepad" ? "Pressione no controle…" : InputProfile.Label(pad);
   }
  }
  void BeginBinding(string action, string column) {
   CancelBinding();
   var pad = latestPads.FirstOrDefault(p => p.DeviceKey == Profile.DeviceKey);
   if (column == "Gamepad" && pad == null) { Text("ControlsStatus").Text = "Escolha um controle conectado na lista acima."; return; }
   captureAction = action; captureColumn = column; captureUntil = DateTime.UtcNow.AddSeconds(15);
   captureBlocked = pad == null ? new HashSet<string>() : new HashSet<string>(pad.Inputs);
   Get<Button>("CancelCapture").Visibility = Visibility.Visible;
   Text("ControlsStatus").Text = column == "Keyboard" ? "Pressione uma tecla. ESC cancela; Delete remove. Prazo: 15 s." : "Solte os botões e pressione a entrada desejada nesse controle. ESC cancela. Prazo: 15 s.";
   RefreshBindingLabels();
  }
  void CancelBinding() {
   if (captureAction == null) return;
   captureAction = null; captureColumn = null; captureBlocked.Clear();
   Get<Button>("CancelCapture").Visibility = Visibility.Collapsed;
   Text("ControlsStatus").Text = "Captura encerrada. Configurações anteriores mantidas.";
   RefreshBindingLabels();
  }
  bool CaptureKey(KeyEventArgs e) {
   if (captureAction == null) return false;
   e.Handled = true;
   if (e.IsRepeat) return true;
   Key key = e.Key == Key.System ? e.SystemKey : e.Key;
   if (key == Key.Escape) { CancelBinding(); return true; }
   if (key == Key.Delete) { CompleteBinding(null); return true; }
   if (captureColumn != "Keyboard") return true;
   if (key == Key.F11) { Text("ControlsStatus").Text = "F11 está reservado para a janela. Escolha outra tecla."; return true; }
   CompleteBinding("key:" + key); return true;
  }
  void CompleteBinding(string token) {
   if (captureAction == null) return;
   string action = captureAction, column = captureColumn;
   string conflict = InputProfile.Assign(column == "Keyboard" ? Profile.Keyboard : Profile.Gamepad, action, token);
   if (column == "Gamepad") Profile.HasConfiguredGamepad = true;
   captureAction = null; captureColumn = null; captureBlocked.Clear(); captureConsumed = true;
   Get<Button>("CancelCapture").Visibility = Visibility.Collapsed; RefreshBindingLabels(); Save();
   Text("ControlsStatus").Text = action + " → " + InputProfile.Label(token) + " salvo." + (conflict == null ? "" : " Trocado com " + conflict + " para evitar conflito.");
  }
  bool IsMenuKey(Key key) { string token; return controlsReady && Profile.Keyboard.TryGetValue("Menu", out token) && token == "key:" + key; }
  void SyncDevicePicker(bool force) {
   string signature = String.Join(";", latestPads.Select(p => p.DeviceKey + p.Name));
   if (!force && signature == deviceSignature) return;
   deviceSignature = signature; syncingDevices = true;
   var combo = Get<ComboBox>("ControlDevice"); combo.Items.Clear();
   combo.Items.Add(new ComboBoxItem { Content = "Somente teclado / escolher controle", Tag = "" });
   int selected = 0;
   for (int i = 0; i < latestPads.Count; i++) { var pad = latestPads[i]; combo.Items.Add(new ComboBoxItem { Content = pad.Name + " · " + (i+1), Tag = pad.DeviceKey }); if (pad.DeviceKey == Profile.DeviceKey) selected = i+1; }
   if (selected == 0 && !String.IsNullOrEmpty(Profile.DeviceKey)) { combo.Items.Add(new ComboBoxItem { Content = "Desconectado · " + Profile.DeviceName, Tag = Profile.DeviceKey }); selected = combo.Items.Count-1; }
   combo.SelectedIndex = selected; syncingDevices = false;
  }
  void UpdateControls(List<Platform.Pad> pads) {
   latestPads = pads; captureConsumed = false; SyncDevicePicker(false);
   var selected = pads.FirstOrDefault(p => p.DeviceKey == Profile.DeviceKey);
   if (captureAction != null) {
    if (!window.IsActive) CancelBinding();
    else if (DateTime.UtcNow >= captureUntil) { CancelBinding(); Text("ControlsStatus").Text = "Tempo encerrado; nenhuma entrada alterada."; }
    else if (captureColumn == "Gamepad") {
     if (selected == null) { CancelBinding(); Text("ControlsStatus").Text = "Controle desconectado; configuração anterior mantida."; }
     else {
      captureBlocked.IntersectWith(selected.Inputs);
      string token = selected.Inputs.Where(input => !captureBlocked.Contains(input)).OrderBy(input => input.StartsWith("pad:") ? 0 : input.StartsWith("button:") ? 1 : 2).ThenBy(input => input).FirstOrDefault();
      if (token != null) CompleteBinding(token);
     }
    }
   }
   if (!MenuVisible || !Get<TabItem>("ControlsTab").IsSelected) return;
   var keys = new HashSet<string>();
   if (window.IsActive) foreach (string token in Profile.Keyboard.Values) {
    Key key; if (token != null && token.StartsWith("key:") && Enum.TryParse<Key>(token.Substring(4), out key) && key != Key.None && Keyboard.IsKeyDown(key)) keys.Add(token);
   }
   var live = Profile.Resolve(keys, selected != null && window.IsActive ? selected.Inputs : new HashSet<string>());
   foreach (string action in InputProfile.Actions) if (liveIndicators.ContainsKey(action)) liveIndicators[action].Background = Brush(live.Contains(action) ? "#DEBB73" : "#38424C");
   foreach (string action in new [] { "I", "II", "Select", "Run" }) {
    var hint = Get<Border>("Hint" + action); hint.BorderThickness = new Thickness(live.Contains(action) ? 2 : 0); hint.BorderBrush = Brush("#F0C878");
   }
   bool dpad = live.Contains("Up") || live.Contains("Down") || live.Contains("Left") || live.Contains("Right");
   Get<Border>("HintDpad").BorderThickness = new Thickness(dpad ? 2 : 0); Get<Border>("HintDpad").BorderBrush = Brush("#F0C878");
  }
 }
}
