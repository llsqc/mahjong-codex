using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop.Theme;

// The prototype uses a 60 × 80 SVG viewport. Freeze each distinct face for reuse across views.
internal static class TileArtwork
{
    private static readonly ConcurrentDictionary<string, DrawingImage> Faces = new();
    private static readonly Brush Ink = Brush("#18323C");
    private static readonly Brush Red = Brush("#C43E30");
    private static readonly Brush Green = Brush("#15805B");
    private static readonly Brush Blue = Brush("#285C90");
    private static readonly Brush Ivory = Brush("#FAF6EA");
    private static readonly Typeface Script = new(new FontFamily("KaiTi, STKaiti, SimSun, Microsoft YaHei"),
        FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    internal static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    internal static DrawingImage For(Tile? tile) => Faces.GetOrAdd(tile?.Code ?? "", Draw);

    private static DrawingImage Draw(string code)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 60, 80));
            switch (code)
            {
                case "":
                    Glyph(dc, "？", 58, 49, Brush("#707D76"));
                    break;
                case [var z, 'z']:
                    Glyph(dc, "東南西北白發中"[z - '1'].ToString(), 58, 49,
                        z == '7' ? Red : z == '6' ? Green : Ink);
                    break;
                case [var m, 'm']:
                    Glyph(dc, "五一二三四五六七八九"[m - '0'].ToString(), 36, 37, m == '0' ? Red : Ink);
                    Glyph(dc, "萬", 73, 37, Red);
                    break;
                case "1s":
                    Bird(dc);
                    break;
                default:
                    Pips(dc, code[0] == '0' ? 5 : code[0] - '0', code[1] == 's', code[0] == '0');
                    break;
            }
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static void Glyph(DrawingContext dc, string text, int baseline, int size, Brush color)
    {
        var glyph = new FormattedText(text, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
            Script, size, color, 1);
        dc.DrawText(glyph, new Point(30 - glyph.Width / 2, baseline - glyph.Baseline));
    }

    private static readonly Point[][] Positions =
    [
        [],
        [new(30,40)],
        [new(30,22), new(30,58)],
        [new(16,16), new(30,40), new(44,64)],
        [new(17,23), new(43,23), new(17,57), new(43,57)],
        [new(16,15), new(44,15), new(30,40), new(16,65), new(44,65)],
        [new(16,15), new(44,15), new(16,40), new(44,40), new(16,65), new(44,65)],
        [new(11,12), new(30,19), new(49,26), new(16,43), new(44,43), new(16,66), new(44,66)],
        [new(16,10), new(44,10), new(16,30), new(44,30), new(16,50), new(44,50), new(16,70), new(44,70)],
        [new(11,16), new(11,40), new(11,64), new(30,16), new(30,40), new(30,64), new(49,16), new(49,40), new(49,64)]
    ];

    private static void Pips(DrawingContext dc, int n, bool bamboo, bool aka)
    {
        for (int i = 0; i < n; i++)
        {
            var center = Positions[n][i];
            var scale = n > 7 ? .8 : 1;
            var red = aka || (n, i) is (3, 1) or (5, 2) or (7, < 3);
            var color = red ? Red : bamboo || i < 2 ? Green : Blue;
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, center.X, center.Y));
            if (bamboo)
            {
                dc.DrawRoundedRectangle(color, null, new Rect(-5, -10, 10, 20), 3, 3);
                dc.DrawRoundedRectangle(color, null, new Rect(-7, -2, 14, 4), 2, 2);
                dc.DrawLine(new Pen(Brush("#99FFFFFF"), 1.4), new Point(-2, -7), new Point(-2, 7));
            }
            else
            {
                dc.DrawEllipse(color, null, new Point(), 11, 11);
                dc.DrawEllipse(null, new Pen(Ivory, 1.5), new Point(), 7.5, 7.5);
                dc.DrawEllipse(Ivory, null, new Point(), 3, 3);
            }
            dc.Pop();
        }
    }

    private static void Bird(DrawingContext dc)
    {
        dc.DrawGeometry(null, new Pen(Red, 3), Geometry.Parse("M22,49 L20,65 H12 M29,50 L33,65 H25"));
        dc.DrawGeometry(Red, null, Geometry.Parse("M13,22 L3,26 L14,29 Z M14,18 Q8,4 19,12 Q26,1 25,17 Z"));
        dc.DrawGeometry(Green, null, Geometry.Parse(
            "M12,27 C7,13 24,10 27,22 Q30,32 37,30 L55,14 Q54,32 43,39 C39,60 9,59 13,37 Z"));
        dc.DrawGeometry(Blue, new Pen(Ivory, 1.6), Geometry.Parse("M19,36 Q27,26 44,34 Q26,55 19,36 Z"));
        dc.DrawEllipse(Ivory, null, new Point(17, 22), 3.4, 3.4);
        dc.DrawEllipse(Ink, null, new Point(17, 22), 1.8, 1.8);
    }
}
