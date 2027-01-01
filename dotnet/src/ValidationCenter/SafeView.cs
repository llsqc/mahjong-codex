using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MahjongCodex.Domain.Validation;

namespace MahjongCodex.ValidationCenter;

// No access to pixels, window titles or account details. Reconstruct only validated symbols.
internal static class SafeView
{
    private static readonly Typeface Face = new("Microsoft YaHei UI");
    private static string Label(string key) => key switch
    {
        "hand" => "手牌", "draw" => "摸牌", "dora" => "宝牌", "timer" => "计时",
        "center" => "局况", "buttons" => "操作",
        _ when key.Length == 7 && key[^1] is >= '0' and <= '3' && key[..6] == "river_" => "牌河" + key[^1],
        _ when key.Length == 7 && key[^1] is >= '0' and <= '3' && key[..6] == "score_" => "点数" + key[^1],
        _ when key.Length == 6 && key[^1] is >= '0' and <= '3' && key[..5] == "meld_" => "副露" + key[^1],
        _ => throw new InvalidDataException()
    };
    private static string Symbol(string value)
    {
        if (value.Length == 2 && value[1] is >= '0' and <= '9')
        {
            var rank = value[1] == '0' ? "赤5" : value[1].ToString();
            switch (value[0])
            {
                case 'm': return rank + "万";
                case 's': return rank + "索";
                case 'p': return rank + "筒";
                case 'z' when value[1] is >= '1' and <= '7': return "东南西北白发中"[value[1] - '1'].ToString();
            }
        }
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 100000
            ? n.ToString(CultureInfo.InvariantCulture) : throw new InvalidDataException();
    }

    internal static byte[]? Render(Observation observation, int width, int height, HandRow? row = null)
    {
        if (!observation.Table || observation.Readings.Length == 0) return null;
        double scale = Math.Min(1, 960d / Math.Max(width, height));
        int w = (int)Math.Round(width * scale), h = (int)Math.Round(height * scale);
        var canvas = new DrawingVisual();
        using (var dc = canvas.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(8, 48, 46)), null, new Rect(0, 0, w, h));
            var fill = new SolidColorBrush(Color.FromRgb(21, 76, 69));
            var border = new Pen(new SolidColorBrush(Color.FromRgb(65, 137, 119)), 1);
            foreach (var r in observation.Readings)
            {
                var b = r.Bounds;
                if (b.Width <= 0 || b.Height <= 0 || b.X < 0 || b.Y < 0 ||
                    (long)b.X + b.Width > width || (long)b.Y + b.Height > height) throw new InvalidDataException();
                var area = new Rect(b.X * scale, b.Y * scale, b.Width * scale, b.Height * scale);
                dc.DrawRoundedRectangle(fill, border, area, 4, 4);
                dc.PushClip(new RectangleGeometry(area));
                var label = Label(r.Region);
                // Fit each numeric value into its actual small region. Scale the text ourselves
                // so a downscaled 5-digit score never wraps below its clipping rectangle.
                void Fit(string text, Rect cell, double size, Brush brush)
                {
                    var glyphs = new FormattedText(text, CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight, Face, size, brush, 1);
                    var factor = Math.Min(1, Math.Min(cell.Width / glyphs.Width, cell.Height / glyphs.Height));
                    double x = cell.X + (cell.Width - glyphs.Width * factor) / 2;
                    double y = cell.Y + (cell.Height - glyphs.Height * factor) / 2;
                    dc.PushTransform(new TranslateTransform(x, y));
                    dc.PushTransform(new ScaleTransform(factor, factor));
                    dc.DrawText(glyphs, new Point());
                    dc.Pop();
                    dc.Pop();
                }
                if (r.Region == "center" || r.Region.StartsWith("score_", StringComparison.Ordinal)
                    || r.Region is "buttons" or "timer")
                {
                    var prefix = r.Region == "center" ? "余" : r.Region.StartsWith("score_", StringComparison.Ordinal)
                        ? "自下对上"[r.Region[^1] - '0'].ToString() : label;
                    Fit(prefix + " " + (r.Values.Length == 0 ? "?" : string.Join(" ", r.Values.Select(Symbol))),
                        area, 14, Brushes.Ivory);
                }
                else
                {
                    var headerHeight = Math.Min(18, area.Height * .4);
                    Fit(label, new Rect(area.X, area.Y, area.Width, headerHeight), 12, Brushes.PaleTurquoise);
                    int columns = r.Region.StartsWith("river_", StringComparison.Ordinal) ? 6 :
                        Math.Max(1, r.Values.Length);
                    double pitch = Math.Min(42, area.Width / columns);
                    double line = Math.Min(32, (area.Height - headerHeight) /
                        Math.Max(1, (r.Values.Length + columns - 1) / columns));
                    for (int i = 0; i < r.Values.Length; i++)
                    {
                        string value = r.Values[i];
                        var cell = new Rect(area.X + i % columns * pitch + 1,
                            area.Y + headerHeight + i / columns * line,
                            Math.Max(.1, pitch - 2), Math.Max(.1, line - 2));
                        dc.DrawRoundedRectangle(Brushes.Ivory, null, cell, 2, 2);
                        Fit(Symbol(value), cell, 17, value.EndsWith('0') ? Brushes.Firebrick : Brushes.DarkSlateGray);
                    }
                }
                dc.Pop();
            }
            if (row != null)
            {
                Brush[] palette = [Brushes.Ivory, Brushes.Firebrick, Brushes.SeaGreen, Brushes.SteelBlue, Brushes.DarkSlateGray];
                for (int t = 0; t < row.Tiles.Length; t++)
                {
                    var b = row.Tiles[t];
                    dc.DrawRoundedRectangle(Brushes.Ivory, null,
                        new Rect(b.X * scale, b.Y * scale, b.Width * scale, b.Height * scale), 3, 3);
                    for (int k = 0; k < 20; k++)
                    {
                        double dx = b.Width * scale / 6, dy = b.Height * scale / 7;
                        dc.DrawRectangle(palette[row.Marks[t][k]], null, new Rect(
                            b.X * scale + dx * (1 + k % 4), b.Y * scale + dy * (1 + k / 4), dx, dy));
                    }
                }
            }
        }
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(canvas);
        return Encode(new FormatConvertedBitmap(bmp, PixelFormats.Rgb24, null, 0));
    }

    internal static byte[] Encode(BitmapSource source)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var raw = new MemoryStream();
        encoder.Save(raw);
        // Allow only the image's structural chunks, never ancillary metadata.
        var bytes = raw.GetBuffer().AsSpan(0, checked((int)raw.Length));
        using var clean = new MemoryStream();
        clean.Write(bytes[..8]);
        for (int offset = 8; offset < bytes.Length;)
        {
            int count = checked(BinaryPrimitives.ReadInt32BigEndian(bytes[offset..]) + 12);
            var type = bytes.Slice(offset + 4, 4);
            if (type.SequenceEqual("IHDR"u8) || type.SequenceEqual("IDAT"u8) || type.SequenceEqual("IEND"u8))
                clean.Write(bytes.Slice(offset, count));
            offset += count;
        }
        return clean.ToArray();
    }
}
