using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace DungeonExplorer {
 public sealed class ChdReader : IDisposable {
  IntPtr handle;
  [DllImport("de_media.dll", CallingConvention=CallingConvention.Cdecl, CharSet=CharSet.Unicode)] static extern int de_open(string path, out IntPtr handle);
  [DllImport("de_media.dll", CallingConvention=CallingConvention.Cdecl)] static extern void de_close(IntPtr handle);
  [DllImport("de_media.dll", CallingConvention=CallingConvention.Cdecl)] static extern ulong de_logical_bytes(IntPtr handle);
  [DllImport("de_media.dll", CallingConvention=CallingConvention.Cdecl)] static extern uint de_hunk_bytes(IntPtr handle);
  [DllImport("de_media.dll", CallingConvention=CallingConvention.Cdecl)] static extern uint de_unit_bytes(IntPtr handle);
  [DllImport("de_media.dll", CallingConvention=CallingConvention.Cdecl)] static extern void de_raw_sha1(IntPtr handle, [Out] byte[] output);
  [DllImport("de_media.dll", CallingConvention=CallingConvention.Cdecl)] static extern int de_read(IntPtr handle, uint index, [Out] byte[] output, uint capacity);
  [DllImport("de_media.dll", CallingConvention=CallingConvention.Cdecl)] static extern int de_metadata(IntPtr handle, uint index, StringBuilder output, uint capacity);
  [DllImport("de_media.dll", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr de_error(int code);
  public long LogicalBytes { get; private set; }
  public static bool Available { get { return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "de_media.dll")); } }
  public ChdReader(string path) {
   int code = de_open(path, out handle);
   if (code != 0) throw new InvalidDataException("CHD: " + Marshal.PtrToStringAnsi(de_error(code)));
   try {
    ulong length = de_logical_bytes(handle);
    if (length > Int64.MaxValue || length == 0 || de_hunk_bytes(handle) == 0 || de_hunk_bytes(handle) > 524288 || de_unit_bytes(handle) != 2448) throw new InvalidDataException("Layout CHD de CD não suportado.");
    LogicalBytes = (long)length;
   } catch { Dispose(); throw; }
  }
  public void Verify(CancellationToken token, long loadedBefore, long total, Action<MediaEvent> report) {
   for (uint index = 0; index < 1000; index++) {
    var metadata = new StringBuilder(4096);
    int code = de_metadata(handle, index, metadata, 4096);
    if (code != 0) break;
    report(new MediaEvent("CD · " + metadata.ToString(), loadedBefore, total));
   }
   uint hunk = de_hunk_bytes(handle); byte[] buffer = new byte[hunk], expected = new byte[20];
   de_raw_sha1(handle, expected); long decoded = 0; DateTime next = DateTime.MinValue;
   report(new MediaEvent("Descomprimindo faixas e verificando SHA-1 dos dados do CD…", loadedBefore, total));
   using (var hash = SHA1.Create()) {
    for (uint index = 0; decoded < LogicalBytes; index++) {
     token.ThrowIfCancellationRequested();
     int code = de_read(handle, index, buffer, hunk);
     if (code != 0) throw new InvalidDataException("Falha ao decodificar bloco " + index + ": " + Marshal.PtrToStringAnsi(de_error(code)));
     int count = (int)Math.Min((long)hunk, LogicalBytes - decoded);
     hash.TransformBlock(buffer, 0, count, buffer, 0); decoded += count;
     if (DateTime.UtcNow >= next) { report(new MediaEvent(null, loadedBefore + decoded, total)); next = DateTime.UtcNow.AddMilliseconds(40); }
    }
    hash.TransformFinalBlock(new byte[0], 0, 0);
    string actual = BitConverter.ToString(hash.Hash).Replace("-", "").ToLowerInvariant();
    if (!CryptographicEquals(hash.Hash, expected)) throw new InvalidDataException("SHA-1 dos dados descomprimidos diverge do cabeçalho CHD: " + actual);
    report(new MediaEvent("CD íntegro em relação ao SHA-1 declarado: " + actual + " · identidade do título ainda não verificada.", loadedBefore + decoded, total));
   }
  }
  static bool CryptographicEquals(byte[] a, byte[] b) { int difference = a.Length ^ b.Length; for (int i = 0; i < Math.Min(a.Length, b.Length); i++) difference |= a[i] ^ b[i]; return difference == 0; }
  public void Dispose() { if (handle != IntPtr.Zero) { de_close(handle); handle = IntPtr.Zero; } }
 }
}
