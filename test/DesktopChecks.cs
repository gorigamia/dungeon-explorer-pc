using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using DungeonExplorer;

class DesktopChecks {
 static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
 static void Main(string[] args) {
  try {
   foreach (var size in new [] { new [] { 1360.0, 768.0 }, new [] { 1920.0, 1080.0 }, new [] { 3840.0, 2160.0 }, new [] { 880.0, 600.0 }, new [] { 3440.0, 1440.0 }, new [] { 1920.0, 1080.0 } }) {
    var layout = LayoutMetrics.Fit(size[0], size[1]);
    Assert(layout.Width >= 1360 - 0.001 && layout.Height >= 768 - 0.001, "A cena corta o conteúdo base");
    Assert(Math.Abs(layout.Width * layout.Scale-size[0]) < 0.001 && Math.Abs(layout.Height * layout.Scale-size[1]) < 0.001, "Escala não preenche a janela");
   }
   Console.WriteLine("PASS: escala em 1360x768, 1080p, 4K, ultrawide e janela compacta.");
   string root = Path.Combine(Path.GetTempPath(), "dungeon-test-" + Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(root);
   try {
    string rom = Path.Combine(root, "fixture.pce"); byte[] bytes = new byte[1500000];
    for (int i = 0; i < bytes.Length; i++) bytes[i] = 123;
    File.WriteAllBytes(rom, bytes);
    var events = new List<MediaEvent>();
    MediaInspector.Inspect(1, rom, "", CancellationToken.None, events.Add);
    string expected; using (var hash = SHA256.Create()) expected = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    Assert(events.Exists(e => e.Message == "SHA-256 " + expected), "Hash HuCard incorreto");
    Assert(events[events.Count-1].Loaded == bytes.Length, "Progresso incompleto");
    long previous = 0;
    foreach (var e in events) { Assert(e.Loaded >= previous && e.Loaded <= e.Total, "Progresso inválido"); previous = e.Loaded; }
    var cancel = new CancellationTokenSource(); cancel.Cancel(); bool canceled = false;
    try { MediaInspector.Inspect(1, rom, "", cancel.Token, events.Add); } catch (OperationCanceledException) { canceled = true; }
    Assert(canceled, "Cancelamento ignorado");
    string cue = Path.Combine(root, "test.cue"); File.WriteAllText(cue, "FILE \"missing.bin\" BINARY\n TRACK 01 MODE1/2352\n");
    bool missing = false;
    try { MediaInspector.Inspect(2, cue, rom, CancellationToken.None, events.Add); } catch (FileNotFoundException) { missing = true; }
    Assert(missing, "Faixa ausente não detectada");
    File.WriteAllText(cue, "FILE \"fixture.pce\" BINARY\n TRACK 01 MODE1/2352\n");
    bool wrongBios=false;try{MediaInspector.Inspect(2,cue,rom,CancellationToken.None,events.Add);}catch(InvalidDataException error){wrongBios=error.Message.Contains("BIOS");}
    Assert(wrongBios,"Arquivo arbitrário aceito como BIOS Super System Card 3.0");
    Console.WriteLine("PASS: hash, progresso, cancelamento e faixa ausente no backend desktop.");
    File.Delete(cue); File.Delete(rom);
   } finally { foreach (string file in Directory.GetFiles(root)) File.Delete(file); Directory.Delete(root); }
   if (args.Length > 0 && args[0] == "--real") {
    string source = @"E:\ROMS\PCE";
    string bios = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local", "bios", "syscard3-usa.pce");
    foreach (string region in new [] { "USA", "Japan" }) {
     string media = Path.Combine(source, "Dungeon Explorer II (" + region + ").chd");
     Console.WriteLine("REAL: " + media);
     MediaInspector.Inspect(2, media, bios, CancellationToken.None, delegate(MediaEvent e) { if (e.Message != null) Console.WriteLine(e.Message); });
    }
   }
   Console.WriteLine("PASS: todas as verificações concluídas.");
  } catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
 }
}
