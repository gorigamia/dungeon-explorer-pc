using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DungeonExplorer;

class ControlCaptureChecks {
 sealed class TestSource : PresentationSource {
  Visual root = new DrawingVisual();
  public override Visual RootVisual { get { return root; } set { root = value; } }
  public override bool IsDisposed { get { return false; } }
  protected override CompositionTarget GetCompositionTargetCore() { return null; }
 }
 static object Call(App app, string method, params object[] args) { return typeof(App).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app, args); }
 static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
 [STAThread] static int Main() {
  // Component test only: create the WPF tree without showing a window or sending OS input.
  // This harness is compiled in its own directory, so preferences never touch the user's profile.
  try {
   var app = new App(); Call(app, "Initialize");
   var window = (Window)typeof(App).GetField("window", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
   var profile = (InputProfile)typeof(App).GetProperty("Profile", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app, null);
   Call(app, "BeginBinding", "I", "Keyboard");
   var source = new TestSource();
   var key = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.C) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
   Check((bool)Call(app, "CaptureKey", key) && key.Handled, "A captura não consumiu a tecla");
   Check(profile.Keyboard["I"] == "key:C", "A tecla capturada não foi atribuída");
   Check(File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local/user/settings.json")), "Configuração não persistida");
   Call(app, "BeginBinding", "I", "Keyboard");
   Call(app, "CaptureKey", new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
   Check(profile.Keyboard["I"] == "key:C", "ESC alterou o binding durante cancelamento");
   Call(app, "BeginBinding", "I", "Keyboard");
   Call(app, "CaptureKey", new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Delete) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
   Check(!profile.Keyboard.ContainsKey("I"), "Delete não removeu a entrada");
   ((ComboBox)window.FindName("ControlPlayer")).SelectedIndex = 4;
   var other = (InputProfile)typeof(App).GetProperty("Profile", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app, null);
   Check(other.Keyboard["I"] == "key:X", "Um jogador alterou o perfil de outro");
   window.Close();
   Console.WriteLine("PASS: árvore WPF real — captura de tecla, ESC, Delete, persistência e isolamento por jogador, sem enviar entrada ao Windows.");
   return 0;
  } catch (Exception e) { Console.Error.WriteLine(e); return 1; }
 }
}
