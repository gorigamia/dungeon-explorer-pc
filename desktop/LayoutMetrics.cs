using System;
namespace DungeonExplorer {
 public sealed class LayoutMetrics {
  public double Width, Height, Scale;
  public static LayoutMetrics Fit(double width, double height) {
   if (Double.IsNaN(width) || Double.IsNaN(height) || Double.IsInfinity(width) || Double.IsInfinity(height) || width <= 0 || height <= 0) throw new ArgumentOutOfRangeException("width", "Dimensões inválidas.");
   double scale = Math.Min(width / 1360.0, height / 768.0);
   return new LayoutMetrics { Width = width / scale, Height = height / scale, Scale = scale };
  }
 }
}
