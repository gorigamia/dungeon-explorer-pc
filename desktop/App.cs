using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DungeonExplorer {
 public sealed class Preferences {
  public int Version = 1;
  public string Media1 = "", Media2 = "", Bios = "";
  public int AudioDevice = 0, WindowSize = 1;
  public double Volume = 45;
  public bool Sound = true, ReducedMotion = false, Fullscreen = false;
  public uint MenuButton = 64;
  public Dictionary<string,InputProfile> Profiles = new Dictionary<string,InputProfile>();
 }
 public sealed partial class App {
  Window window;
  Preferences prefs = new Preferences();
  readonly string settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local", "user", "settings.json");
  CancellationTokenSource cancellation;
  bool reading, soundBusy, closing;
  int game = 1;
  string preferencesWarning = "";
  DispatcherTimer poll, toastTimer;
  Dictionary<uint, string> known = new Dictionary<uint, string>();
  Dictionary<uint, uint> previous = new Dictionary<uint, uint>();
  Dictionary<uint, DateTime> selectSince = new Dictionary<uint, DateTime>();
  HashSet<uint> menuFired = new HashSet<uint>();
  DateTime nextNav = DateTime.MinValue;
  IInputElement restoreFocus;
  T Get<T>(string name) where T : class { return window.FindName(name) as T; }
  Button Button(string name) { return Get<Button>(name); }
  TextBlock Text(string name) { return Get<TextBlock>(name); }
  void Wire(string name, RoutedEventHandler action) { Button(name).Click += action; }
  bool MenuVisible { get { return Get<Border>("Overlay").Visibility == Visibility.Visible; } }

  [STAThread] public static int Main(string[] args) {
   try {
    if (args.Length > 0 && args[0] == "--inspect") {
     if (args.Length < 3) throw new ArgumentException("--inspect 1|2 mídia [BIOS]");
     MediaInspector.Inspect(Int32.Parse(args[1]), args[2], args.Length > 3 ? args[3] : "", CancellationToken.None, delegate(MediaEvent e) { Console.WriteLine(e.Message ?? (e.Loaded + "/" + e.Total)); });
     return 0;
    }
    var application = new Application(); var shell = new App(); shell.Initialize(); application.Run(shell.window); return 0;
   } catch (Exception e) {
    if (args.Length == 0) MessageBox.Show(e.Message, "Dungeon Explorer · Falha de inicialização", MessageBoxButton.OK, MessageBoxImage.Error);
    else Console.Error.WriteLine(e.ToString());
    return 1;
   }
  }
  void Initialize() {
   if (File.Exists(settingsPath)) {
    try { prefs = new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(settingsPath)); if (prefs == null || prefs.Version != 1) throw new InvalidDataException("Versão de preferências inválida."); }
    catch { prefs = new Preferences(); preferencesWarning = "Preferências inválidas; usando os padrões. O arquivo será substituído ao salvar."; }
   }
   prefs.Volume = Math.Max(0, Math.Min(100, prefs.Volume));
   using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Shell.xaml")) window = (Window)XamlReader.Load(resource);
   WindowChrome.SetWindowChrome(window, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) });
   Get<Border>("TitleBar").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.ClickCount == 2) { if (!prefs.Fullscreen) window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; } else window.DragMove(); };
   Wire("Minimize", delegate { window.WindowState = WindowState.Minimized; });
   Wire("CloseApp", delegate { window.Close(); });
   Wire("ChooseOne", delegate { SelectGame(1); }); Wire("ChooseTwo", delegate { SelectGame(2); });
   Wire("Back", delegate { if (!reading) { Get<StackPanel>("Import").Visibility = Visibility.Collapsed; Get<StackPanel>("Library").Visibility = Visibility.Visible; Button(game == 1 ? "ChooseOne" : "ChooseTwo").Focus(); } });
   Wire("BrowseMedia", delegate { Browse(false); }); Wire("BrowseBios", delegate { Browse(true); });
   Wire("ReadMedia", async delegate { if (reading) { cancellation.Cancel(); return; } await Read(); });
   Wire("SettingsOpen", delegate { OpenMenu(); }); Wire("SettingsClose", delegate { CloseMenu(); });
   Wire("TestSound", async delegate { await Sound(true); });
   window.PreviewKeyDown += delegate(object s, KeyEventArgs e) {
    if (CaptureKey(e)) return;
    if (e.Key == Key.Escape || IsMenuKey(e.Key)) { e.Handled = true; if (!e.IsRepeat) { if (MenuVisible) CloseMenu(); else OpenMenu(); } }
    if (e.Key == Key.F11) { e.Handled = true; prefs.Fullscreen = !prefs.Fullscreen; ApplyFullscreen(); Get<CheckBox>("Fullscreen").IsChecked = prefs.Fullscreen; Save(); }
   };
   window.Closing += delegate { closing = true; if(session!=null)session.Dispose(); if (cancellation != null) cancellation.Cancel(); if (poll != null) poll.Stop(); if (toastTimer != null) toastTimer.Stop(); if (MenuVisible) CaptureSettings(); RememberPaths(); Save(); SdlInput.Close(); };
   LoadPhoto("LibraryHuCard", "hucard"); LoadPhoto("ReadingHuCard", "hucard");
   LoadPhoto("LibraryDisc", "disc"); LoadPhoto("ReadingDisc", "disc"); LoadPhoto("LibraryCase", "case");
   window.SizeChanged += delegate { FitLayout(); };
   window.Loaded += delegate { ApplySize(); window.Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width-window.Width)/2; window.Top = SystemParameters.WorkArea.Top + (SystemParameters.WorkArea.Height-window.Height)/2; ApplyFullscreen(); FitLayout(); Button("ChooseOne").Focus(); if (preferencesWarning.Length > 0) Toast(preferencesWarning); };
   Get<ComboBox>("AudioDevice").ItemsSource = Platform.AudioDevices();
   prefs.AudioDevice = Math.Max(0, Math.Min(Get<ComboBox>("AudioDevice").Items.Count - 1, prefs.AudioDevice));
   Get<ComboBox>("AudioDevice").SelectedIndex = prefs.AudioDevice;
   Get<Slider>("UiVolume").Value = prefs.Volume;
   Get<CheckBox>("NotifySound").IsChecked = prefs.Sound;
   Get<CheckBox>("ReduceMotion").IsChecked = prefs.ReducedMotion;
   Get<CheckBox>("Fullscreen").IsChecked = prefs.Fullscreen;
   Get<ComboBox>("WindowSize").SelectedIndex = Math.Max(0, Math.Min(2, prefs.WindowSize));
   InitializeControls();
   InitializeGameplay();
   poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
   poll.Tick += delegate { PollControllers(); }; poll.Start();
  }
  void SelectGame(int value) {
   game = value;
   Get<ComboBox>("ControlGame").SelectedIndex = value-1;
   Get<StackPanel>("Library").Visibility = Visibility.Collapsed;
   Get<StackPanel>("Import").Visibility = Visibility.Visible;
   Text("GameHeading").Text = value == 1 ? "Dungeon Explorer" : "Dungeon Explorer II";
   Text("MediaHint").Text = value == 1 ? "HuCard · escolha a ROM original em formato .pce · foto da mídia USA" : "Super CD-ROM² · CHD ou CUE + BIOS 3.0 · foto do CD japonês";
   Get<Grid>("BiosRow").Visibility = value == 1 ? Visibility.Collapsed : Visibility.Visible;
   Get<Grid>("Disc").Visibility = value == 1 ? Visibility.Collapsed : Visibility.Visible;
   Get<Grid>("CardAssembly").Visibility = value == 1 ? Visibility.Visible : Visibility.Collapsed;
   string path = value == 1 ? prefs.Media1 : prefs.Media2;
   if (String.IsNullOrEmpty(path)) {
    string candidate = value == 1 ? @"E:\ROMS\PCE\Dungeon Explorer (USA).pce" : @"E:\ROMS\PCE\Dungeon Explorer II (USA).chd";
    if (File.Exists(candidate)) path = candidate;
   }
   Get<TextBox>("MediaPath").Text = path;
   string localBios = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local", "bios", "syscard3-usa.pce");
   Get<TextBox>("BiosPath").Text = String.IsNullOrEmpty(prefs.Bios) && File.Exists(localBios) ? localBios : prefs.Bios;
   Get<TextBox>("Log").Clear(); Get<ProgressBar>("Progress").Value = 0; Text("Percent").Text = "0%";
   Text("ReadStatus").Text = "Pronto para inspecionar";
   Text("ReadDetail").Text = "Leitura local, sem modificar seus arquivos.";
   Button("ReadMedia").Focus();
  }
  void Browse(bool bios) {
   var dialog = new OpenFileDialog { Title = bios ? "Selecionar BIOS PC Engine" : "Selecionar mídia original", CheckFileExists = true, Filter = bios || game == 1 ? "PC Engine (*.pce)|*.pce" : "CD PC Engine (*.chd;*.cue)|*.chd;*.cue" };
   string current = Get<TextBox>(bios ? "BiosPath" : "MediaPath").Text;
   if (File.Exists(current)) dialog.InitialDirectory = Path.GetDirectoryName(current);
   if (dialog.ShowDialog(window) == true) { Get<TextBox>(bios ? "BiosPath" : "MediaPath").Text = dialog.FileName; RememberPaths(); Save(); }
  }
  void RememberPaths() {
   if (Get<StackPanel>("Import").Visibility != Visibility.Visible) return;
   if (game == 1) prefs.Media1 = Get<TextBox>("MediaPath").Text; else prefs.Media2 = Get<TextBox>("MediaPath").Text;
   prefs.Bios = Get<TextBox>("BiosPath").Text;
  }
  async Task Read() {
   string media = Get<TextBox>("MediaPath").Text.Trim(), bios = Get<TextBox>("BiosPath").Text.Trim();
   if (String.IsNullOrWhiteSpace(media)) { Text("ReadStatus").Text = "Escolha o arquivo do jogo."; return; }
   RememberPaths(); Save(); reading = true; cancellation = new CancellationTokenSource();
   var source = cancellation;
   SetReading(true); Get<TextBox>("Log").Clear(); Text("ReadStatus").Text = "Lendo seus arquivos…";
   Text("ReadDetail").Text = "Calculando hashes SHA-256. Aguarde ou cancele a leitura.";
   Get<ProgressBar>("Progress").Value = 0; Text("Percent").Text = "0%";
   Animate(true);
   bool knownRom=false,knownBios=false;Button("Continue").IsEnabled=false;
   try {
    await Task.Run(delegate { MediaInspector.Inspect(game, media, bios, source.Token, delegate(MediaEvent e) {
     if (closing) return;
     window.Dispatcher.Invoke(new Action(delegate {
      double percent = e.Total == 0 ? 0 : e.Loaded * 100.0 / e.Total;
      Get<ProgressBar>("Progress").Value = percent;
      Text("Percent").Text = Math.Floor(percent).ToString("0") + "% · " + (e.Loaded / 1048576.0).ToString("0.0") + " / " + (e.Total / 1048576.0).ToString("0.0") + " MiB";
      if (e.Message != null) { if(e.Message=="SHA-256 "+(game==1?NativeSession.SupportedSha256:NativeSession.SupportedCdSha256))knownRom=true;if(e.Message=="SHA-256 "+NativeSession.SupportedBiosSha256)knownBios=true; Get<TextBox>("Log").AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + e.Message + Environment.NewLine); Get<TextBox>("Log").ScrollToEnd(); }
     }));
    }); });
    Text("ReadStatus").Text = "Leitura concluída";
    Text("ReadDetail").Text = "Arquivos lidos e hashes calculados. O runtime nativo ainda não está disponível.";
    bool available=knownRom&&(game==1?NativeSession.Available:knownBios&&NativeSession.CdAvailable);
    Button("Continue").IsEnabled=available;
    if(available){Text("ReadDetail").Text=game==2?"Dungeon Explorer II USA e Super System Card 3.0 USA reconhecidos. Sessão nativa experimental disponível.":"Dungeon Explorer USA reconhecido. Execução nativa experimental disponível.";Text("RuntimeNote").Text=game==2?"Enter = Run para iniciar pela BIOS e pelo título. ESC abre as configurações.":"Pronto para iniciar. ESC abre o menu durante a partida.";}
    else Text("RuntimeNote").Text=game==2?(NativeSession.CdAvailable?"Esta compilação do II exige o CHD USA analisado e a BIOS Super System Card 3.0 USA.":"O runtime nativo experimental do II precisa ser compilado antes de iniciar."):"Esta versão nativa suporta a revisão USA analisada de Dungeon Explorer.";
   } catch (OperationCanceledException) {
    Text("ReadStatus").Text = "Leitura cancelada"; Text("ReadDetail").Text = "Você pode trocar os arquivos ou tentar novamente.";
   } catch (Exception e) {
    Text("ReadStatus").Text = "Não foi possível concluir"; Text("ReadDetail").Text = e.Message;
    Get<TextBox>("Log").AppendText("ERRO  " + e.Message + Environment.NewLine);
   } finally { reading = false; Animate(false); SetReading(false); cancellation = null; source.Dispose(); }
  }
  void SetReading(bool value) {
   Button("ReadMedia").Content = value ? "Cancelar leitura" : "Inspecionar mídia";
   foreach (string name in new [] { "Back", "BrowseMedia", "BrowseBios" }) Button(name).IsEnabled = !value;
   Get<TextBox>("MediaPath").IsEnabled = !value; Get<TextBox>("BiosPath").IsEnabled = !value;
  }
  void Animate(bool start) {
   var disc = (RotateTransform)Get<Grid>("Disc").RenderTransform;
   var card = (TranslateTransform)Get<Grid>("Card").RenderTransform;
   disc.BeginAnimation(RotateTransform.AngleProperty, null); card.BeginAnimation(TranslateTransform.YProperty, null);
   Get<System.Windows.Shapes.Ellipse>("ReadLed").BeginAnimation(UIElement.OpacityProperty, null);
   card.Y = !start && Get<ProgressBar>("Progress").Value >= 100 ? 14 : 0;
   if (!start || prefs.ReducedMotion) return;
   disc.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(2.3)) { RepeatBehavior = RepeatBehavior.Forever });
   card.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-20, 14, TimeSpan.FromSeconds(0.8)) { FillBehavior = FillBehavior.HoldEnd });
   Get<System.Windows.Shapes.Ellipse>("ReadLed").BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.3, 1, TimeSpan.FromSeconds(0.4)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
  }
  void OpenMenu() {
   if (MenuVisible) return;
   if(session!=null)session.Pause(true);
   restoreFocus = Keyboard.FocusedElement;
   Get<CheckBox>("Fullscreen").IsChecked = prefs.Fullscreen;
   Get<Border>("Overlay").Visibility = Visibility.Visible;
   Get<StackPanel>("Library").IsEnabled = false; Get<StackPanel>("Import").IsEnabled = false;
   Button("SettingsOpen").IsEnabled = false;
   Button("SettingsClose").Focus();
  }
  void CaptureSettings() {
   prefs.AudioDevice = Math.Max(0, Get<ComboBox>("AudioDevice").SelectedIndex);
   prefs.Volume = Get<Slider>("UiVolume").Value;
   prefs.Sound = Get<CheckBox>("NotifySound").IsChecked == true;
   prefs.ReducedMotion = Get<CheckBox>("ReduceMotion").IsChecked == true;
   prefs.Fullscreen = Get<CheckBox>("Fullscreen").IsChecked == true;
   prefs.WindowSize = Get<ComboBox>("WindowSize").SelectedIndex;
  }
  void CloseMenu() {
   CancelBinding(); bool previousFullscreen = prefs.Fullscreen; int previousSize = prefs.WindowSize; CaptureSettings();
   if (previousFullscreen != prefs.Fullscreen) ApplyFullscreen();
   if (previousSize != prefs.WindowSize) ApplySize(); Save();
   Get<Border>("Overlay").Visibility = Visibility.Collapsed;
   Get<StackPanel>("Library").IsEnabled = true; Get<StackPanel>("Import").IsEnabled = true;
   Button("SettingsOpen").IsEnabled = true;
   if (restoreFocus != null) Keyboard.Focus(restoreFocus);
   if (reading) Animate(true);
   if(session!=null)session.Pause(false);
  }
  void ApplySize() {
   if (prefs.Fullscreen) return;
   double[] widths = { 1100, 1280, 1600 }, heights = { 760, 800, 900 };
   int index = Math.Max(0, Math.Min(2, prefs.WindowSize));
   window.Width = Math.Min(widths[index], SystemParameters.WorkArea.Width);
   window.Height = Math.Min(heights[index], SystemParameters.WorkArea.Height);
  }
  void LoadPhoto(string imageName, string resourceName) {
   using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("art." + resourceName)) {
    if (stream == null) throw new FileNotFoundException("Foto da mídia ausente: " + resourceName);
    var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze();
    var image = Get<Image>(imageName); image.Source = bitmap; RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
   }
  }
  void FitLayout() {
   if (window.ActualWidth < 1 || window.ActualHeight < 1) return;
   var metrics = LayoutMetrics.Fit(window.ActualWidth, window.ActualHeight);
   Get<Grid>("Scene").Width = metrics.Width; Get<Grid>("Scene").Height = metrics.Height;
  }
  void ApplyFullscreen() {
   if (prefs.Fullscreen) { window.ResizeMode = ResizeMode.NoResize; window.WindowState = WindowState.Maximized; }
   else { window.WindowState = WindowState.Normal; window.ResizeMode = ResizeMode.CanResize; }
  }
  void Save() {
   try {
    Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
    string temp = settingsPath + ".tmp";
    File.WriteAllText(temp, new JavaScriptSerializer().Serialize(prefs));
    if (File.Exists(settingsPath)) File.Replace(temp, settingsPath, settingsPath + ".bak"); else File.Move(temp, settingsPath);
    Text("SettingsStatus").Text = "Preferências salvas localmente.";
   } catch (Exception e) { Text("SettingsStatus").Text = "Falha ao salvar preferências: " + e.Message; if (!closing) Toast("Preferências não salvas: " + e.Message); }
  }
  void Toast(string message) {
   Text("ToastText").Text = message; Get<Border>("Toast").Visibility = Visibility.Visible;
   if (toastTimer != null) toastTimer.Stop();
   toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
   toastTimer.Tick += delegate { Get<Border>("Toast").Visibility = Visibility.Collapsed; toastTimer.Stop(); }; toastTimer.Start();
  }
  async Task Sound(bool test) {
   if (soundBusy) return;
   soundBusy = true;
   try { await Platform.Chime(MenuVisible ? Get<ComboBox>("AudioDevice").SelectedIndex : prefs.AudioDevice, (MenuVisible ? Get<Slider>("UiVolume").Value : prefs.Volume) / 100); }
   catch (Exception e) { if (!closing) Toast(e.Message); }
   finally { soundBusy = false; }
  }
  async void PollControllers() {
   List<Platform.Pad> pads;
   try { pads = Platform.Controllers(Profile.Deadzone); }
   catch (Exception error) { Text("ControllerList").Text = "Falha de leitura: " + error.Message; return; }
   UpdateControls(pads);
   UpdateGameInput(pads);
   var current = new Dictionary<uint, string>();
   bool connected = false;
   foreach (var pad in pads) {
    current[pad.Id] = pad.Name;
    if (!known.ContainsKey(pad.Id) || known[pad.Id] != pad.Name) { Toast(pad.Name + " conectado"); connected = true; }
    uint old; previous.TryGetValue(pad.Id, out old); uint pressed = pad.Buttons & ~old; previous[pad.Id] = pad.Buttons;
    if (window.IsActive && captureAction == null && !captureConsumed && (String.IsNullOrEmpty(Profile.DeviceKey) ? pads.Count > 0 && pads[0].Id == pad.Id : pad.DeviceKey == Profile.DeviceKey)) {
     string menuToken; bool menuDown = Profile.Gamepad.TryGetValue("Menu", out menuToken) && pad.Inputs.Contains(menuToken);
     if (menuDown) {
      if (!selectSince.ContainsKey(pad.Id)) selectSince[pad.Id] = DateTime.UtcNow;
      if ((DateTime.UtcNow - selectSince[pad.Id]).TotalMilliseconds >= 700 && !menuFired.Contains(pad.Id)) { menuFired.Add(pad.Id); if (MenuVisible) CloseMenu(); else OpenMenu(); }
     } else { selectSince.Remove(pad.Id); menuFired.Remove(pad.Id); }
     if ((session==null||MenuVisible)&&(pressed & 1) != 0 && menuToken != "button:0") ActivateFocused();
     if ((session==null||MenuVisible)&&DateTime.UtcNow >= nextNav) {
      int direction = pad.Pov == 0 || pad.Y < 16000 ? 0 : pad.Pov == 18000 || pad.Y > 49000 ? 1 : pad.Pov == 27000 || pad.X < 16000 ? 2 : pad.Pov == 9000 || pad.X > 49000 ? 3 : -1;
      if (direction >= 0) { Navigate(direction); nextNav = DateTime.UtcNow.AddMilliseconds(220); }
     }
    }
   }
   foreach (var item in known) if (!current.ContainsKey(item.Key)) { Toast(item.Value + " desconectado"); previous.Remove(item.Key); selectSince.Remove(item.Key); menuFired.Remove(item.Key); }
   known = current;
   Text("ControllerList").Text = pads.Count == 0 ? "Nenhum controle detectado." : String.Join(Environment.NewLine, pads.Select(p => p.Name));
   if (connected && prefs.Sound) await Sound(false);
  }
  void ActivateFocused() {
   var button = Keyboard.FocusedElement as Button;
   if (button != null && button.IsEnabled) { button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); return; }
   var check = Keyboard.FocusedElement as CheckBox; if (check != null) check.IsChecked = check.IsChecked != true;
  }
  void Navigate(int direction) {
   var element = Keyboard.FocusedElement as UIElement;
   var slider = element as Slider;
   if (slider != null && direction >= 2) { slider.Value = Math.Max(slider.Minimum, Math.Min(slider.Maximum, slider.Value + (direction == 2 ? -5 : 5))); return; }
   var combo = element as ComboBox;
   if (combo != null && direction >= 2) { combo.SelectedIndex = Math.Max(0, Math.Min(combo.Items.Count - 1, combo.SelectedIndex + (direction == 2 ? -1 : 1))); return; }
   if (element != null) element.MoveFocus(new TraversalRequest(direction == 0 ? FocusNavigationDirection.Previous : direction == 1 ? FocusNavigationDirection.Next : direction == 2 ? FocusNavigationDirection.Left : FocusNavigationDirection.Right));
  }
 }
}
