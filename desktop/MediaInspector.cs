using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DungeonExplorer {
 public sealed class MediaEvent {
  public string Message; public long Loaded; public long Total;
  public MediaEvent(string message, long loaded, long total) { Message = message; Loaded = loaded; Total = total; }
 }
 public static class MediaInspector {
  static uint U32(byte[] b, int n) { return ((uint)b[n] << 24) | ((uint)b[n+1] << 16) | ((uint)b[n+2] << 8) | b[n+3]; }
  public static void Inspect(int game, string media, string bios, CancellationToken token, Action<MediaEvent> report) {
   var files = new List<string>();
   string full = Path.GetFullPath(media);
   string ext = Path.GetExtension(full).ToLowerInvariant();
   if (game == 1 && ext != ".pce") throw new InvalidDataException("Escolha uma HuCard .pce para Dungeon Explorer I.");
   if (game == 2 && ext != ".chd" && ext != ".cue") throw new InvalidDataException("Escolha um arquivo CHD ou CUE para Dungeon Explorer II.");
   files.Add(full);
   if (game == 2 && ext == ".cue") {
    if (new FileInfo(full).Length > 1048576) throw new InvalidDataException("CUE maior que o limite de 1 MiB.");
    string cue = File.ReadAllText(full);
    var matches = Regex.Matches(cue, "^\\s*FILE\\s+(?:\"([^\"\\r\\n]+)\"|([^\\s]+))\\s+(\\S+)\\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
    if (matches.Count == 0) throw new InvalidDataException("O CUE não contém faixas reconhecidas.");
    foreach (Match match in matches) {
     string type = match.Groups[3].Value.ToUpperInvariant();
     if (type != "BINARY" && type != "WAVE") throw new InvalidDataException("Tipo de faixa não suportado: " + type);
     files.Add(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(full), match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value)));
    }
   }
   if (game == 2) {
    if (String.IsNullOrWhiteSpace(bios) || Path.GetExtension(bios).ToLowerInvariant() != ".pce") throw new InvalidDataException("Selecione a BIOS descompactada em formato .pce.");
    files.Add(Path.GetFullPath(bios));
   }
   var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var sizes = new List<long>();
   var paths = new List<string>(); long total = 0;
   foreach (string file in files) {
    token.ThrowIfCancellationRequested();
    if (!unique.Add(file)) continue;
    var info = new FileInfo(file);
    if (!info.Exists) throw new FileNotFoundException("Arquivo não encontrado: " + file);
    if (info.Length == 0) throw new InvalidDataException("Arquivo vazio: " + info.Name);
    total = checked(total + info.Length); sizes.Add(info.Length); paths.Add(file);
   }
   long decodedTotal = 0;
   if (game == 2 && ext == ".chd" && ChdReader.Available) {
    using (var disc = new ChdReader(full)) decodedTotal = disc.LogicalBytes;
    total = checked(total + decodedTotal);
   }
   long loaded = 0;
   report(new MediaEvent("Leitura + decodificação · " + paths.Count + " arquivo(s) · " + total.ToString("N0") + " bytes de trabalho", loaded, total));
   byte[] buffer = new byte[1024 * 1024];
   for (int i = 0; i < paths.Count; i++) {
    token.ThrowIfCancellationRequested();
    report(new MediaEvent("Lendo " + Path.GetFileName(paths[i]), loaded, total));
    using (var stream = new FileStream(paths[i], FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length, FileOptions.SequentialScan)) {
     if (i == 0 && ext == ".chd") {
      byte[] header = new byte[124]; int got = stream.Read(header, 0, header.Length);
      if (got != 124 || Encoding.ASCII.GetString(header, 0, 8) != "MComprHD" || U32(header, 8) != 124 || U32(header, 12) != 5) throw new InvalidDataException("CHD inválido ou versão ainda não suportada; esperado CHD v5.");
      bool parent = false; for (int p = 104; p < 124; p++) parent |= header[p] != 0;
      if (parent) throw new InvalidDataException("Este CHD depende de uma imagem pai, ainda não suportada.");
      report(new MediaEvent(decodedTotal > 0 ? "CHD v5 · leitor nativo disponível; as faixas serão descomprimidas após o hash do contêiner." : "CHD v5 · somente cabeçalho; leitor nativo ausente.", loaded, total));
      stream.Position = 0;
     }
     using (var hash = SHA256.Create()) {
      int count; long bytes = 0; DateTime next = DateTime.MinValue;
      while ((count = stream.Read(buffer, 0, buffer.Length)) > 0) {
       token.ThrowIfCancellationRequested();
       hash.TransformBlock(buffer, 0, count, buffer, 0); loaded += count; bytes += count;
       if (bytes > sizes[i]) throw new IOException("Arquivo alterado durante a leitura.");
       if (DateTime.UtcNow >= next) { report(new MediaEvent(null, loaded, total)); next = DateTime.UtcNow.AddMilliseconds(40); }
      }
      hash.TransformFinalBlock(new byte[0], 0, 0);
      if (bytes != sizes[i]) throw new IOException("Arquivo alterado durante a leitura.");
      string digest = BitConverter.ToString(hash.Hash).Replace("-", "").ToLowerInvariant();
      report(new MediaEvent("SHA-256 " + digest, loaded, total));
      if(game == 2 && String.Equals(paths[i], Path.GetFullPath(bios), StringComparison.OrdinalIgnoreCase)) {
       string region = digest == "cadac2725711b3c442bcf237b02f5a5210c96f17625c35fa58f009e0ed39e4db" ? "USA" : digest == "e11527b3b96ce112a037138988ca72fd117a6b0779c2480d9e03eaebece3d9ce" ? "Japão" : null;
       if(bytes != 262144 || region == null) throw new InvalidDataException("BIOS não reconhecida. Selecione uma Super System Card 3.0 original, USA ou Japão, em formato .pce.");
       report(new MediaEvent("BIOS identificada: Super System Card 3.0 · " + region + " · hash de referência conferido.", loaded, total));
      }
     }
    }
   }
   if (decodedTotal > 0) {
    using (var disc = new ChdReader(full)) {
     if (disc.LogicalBytes != decodedTotal) throw new IOException("O CHD mudou durante a inspeção.");
     disc.Verify(token, loaded, total, report);
    }
    loaded += decodedTotal;
   }
   token.ThrowIfCancellationRequested();
   report(new MediaEvent("Leitura concluída. Identidade de referência, compatibilidade e runtime ainda não validados.", loaded, total));
  }
 }
}
