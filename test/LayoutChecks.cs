using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using DungeonExplorer;

class LayoutChecks {
 [STAThread] static int Main(string[] args) {
  try {
   Window window; using (var stream = File.OpenRead(args[0])) window = (Window)XamlReader.Load(stream);
   var scene = (Grid)window.FindName("Scene");
   var body = (Grid)window.FindName("Body");
   var library = (StackPanel)window.FindName("Library");
   var import = (StackPanel)window.FindName("Import");
   var viewbox = (Viewbox)window.Content;
   var scroll = (ScrollViewer)scene.Children[1];
   foreach (var size in new [] { new Size(1360,768), new Size(1920,1080), new Size(3840,2160), new Size(880,600), new Size(3440,1440) }) {
    var fit = LayoutMetrics.Fit(size.Width, size.Height); scene.Width = fit.Width; scene.Height = fit.Height;
    foreach (bool cd in new [] { false, true }) {
     library.Visibility = cd ? Visibility.Collapsed : Visibility.Visible;
     import.Visibility = cd ? Visibility.Visible : Visibility.Collapsed;
     viewbox.Measure(size); viewbox.Arrange(new Rect(new Point(), size)); viewbox.UpdateLayout();
     if (scroll.ExtentHeight > scroll.ViewportHeight + 1) throw new Exception((cd ? "CD" : "Biblioteca") + " exige rolagem vertical em " + size + ": " + scroll.ExtentHeight + " > " + scroll.ViewportHeight);
     Console.WriteLine("PASS: layout WPF " + (cd ? "CD" : "biblioteca") + " em " + size + ".");
    }
   }
   return 0;
  } catch (Exception error) { Console.Error.WriteLine(error); return 1; }
 }
}
