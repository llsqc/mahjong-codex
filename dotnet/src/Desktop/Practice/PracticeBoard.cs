using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MahjongCodex.Desktop.Practice;

public sealed record BoardFrame(bool Review, string Status, string Round, string Score, string[] Tiles,
    int DrawIndex, int PlayedIndex, int SuggestedIndex, string Action, string Detail, string[] Dora);

public sealed class PracticeBoard : UserControl
{
    private readonly Table table = new();

    public PracticeBoard()
    {
        Background = Ink.Felt;
        Content = new Viewbox { Stretch = Stretch.Uniform, Child = table };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Present(new(false, "等待匹配", "", "", [], -1, -1, -1, "等待匹配", "", []));
    }

    public void Present(BoardFrame frame)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(frame);
        table.Show(frame);
        AutomationProperties.SetName(this, $"{frame.Status} {frame.Round} {frame.Score} {frame.Action} {frame.Detail}");
    }

    private sealed class Table : FrameworkElement
    {
        private BoardFrame current = null!;
        private readonly TileArt art = new();
        private static readonly Brush Gold = Ink.Paint("#FFCF66"), Coral = Ink.Paint("#FF8D7C"),
            Mint = Ink.Paint("#8AE6CE"), White = Ink.Paint("#FFFCF2"), Muted = Ink.Paint("#BCD4D0"),
            Shade = Ink.Paint("#0A2124"), Rule = Ink.Paint("#365457");
        private readonly Brush BackgroundWash = new LinearGradientBrush(
            Color.FromRgb(26, 67, 67), Color.FromRgb(16, 45, 48), 25);

        public Table() { Width = 840; Height = 360; }

        public void Show(BoardFrame frame)
        {
            // Take ownership of a single complete snapshot, including its two mutable arrays.
            current = frame with { Tiles = [.. frame.Tiles.Take(14)], Dora = [.. frame.Dora.Take(5)] };
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            var f = current;
            dc.DrawRectangle(Ink.Felt, null, new Rect(0, 0, Width, Height));
            dc.DrawRectangle(BackgroundWash, null, new Rect(0, 0, Width, 180));
            dc.DrawRectangle(Rule, null, new Rect(0, 179, 840, 1));
            dc.DrawRoundedRectangle(Shade, null, new Rect(28, 18, 88, 32), 16, 16);
            dc.DrawEllipse(Mint, null, new Point(45, 34), 4, 4);
            Label(dc, f.Review ? "复盘" : "练习", 57, 34, 50, 17, Mint, true);
            Label(dc, f.Status, 130, 34, 305, 18, Muted);
            Label(dc, f.Round, 455, 34, 197, 19, White, true, 1);
            dc.DrawRectangle(Rule, null, new Rect(669, 23, 1, 22));
            Label(dc, f.Score, 684, 34, 127, 20, White, true, 1);
            dc.DrawRectangle(Rule, null, new Rect(28, 63, 784, 1));

            bool suggested = (uint)f.SuggestedIndex < (uint)f.Tiles.Length;
            Label(dc, f.Action, 28, 104, 492, 45, suggested ? Gold : White, true);
            Label(dc, f.Detail, 30, 151, 492, 19, Muted);
            Label(dc, "宝牌指示", 553, 91, 120, 17, Muted, true);
            for (int i = 0; i < 5; i++)
            {
                double x = 553 + i * 54;
                if (i < f.Dora.Length) art.Draw(dc, f.Dora[i], x, 110, .8);
                else
                {
                    dc.DrawRoundedRectangle(Shade, new Pen(Rule, 1), new Rect(x, 110, 40, 55), 5, 5);
                    dc.DrawEllipse(Rule, null, new Point(x + 20, 137), 2.5, 2.5);
                }
            }

            if (f.Tiles.Length == 0)
            {
                Label(dc, "暂无手牌", 30, 265, 780, 23, Muted, false, .5);
                return;
            }

            bool draw = f.DrawIndex >= 0 && f.DrawIndex < f.Tiles.Length;
            double left = (840 - (f.Tiles.Length * 54 - 4 + (draw ? 24 : 0))) / 2d;
            for (int i = 0; i < f.Tiles.Length; i++)
            {
                double x = left + i * 54;
                if (draw && i == f.DrawIndex)
                {
                    double middle = x + 10;
                    foreach (int top in new[] { 231, 288 })
                        dc.DrawRectangle(Rule, null, new Rect(middle, top, 1, 16));
                    Label(dc, "摸", middle - 10, 258, 20, 15, Mint, true, .5);
                    Label(dc, "入", middle - 10, 276, 20, 15, Mint, true, .5);
                }
                if (draw && i >= f.DrawIndex) x += 24;
                bool pick = i == f.SuggestedIndex, actual = i == f.PlayedIndex;
                double y = pick ? 228 : 235;
                if (pick || actual)
                {
                    dc.DrawRoundedRectangle(pick ? Gold : Coral, null, new Rect(x - 2, y - 3, 54, 77), 7, 7);
                    if (pick && actual)
                        dc.DrawRoundedRectangle(Coral, null, new Rect(x - 2, y + 59, 54, 15), 6, 6);
                }
                art.Draw(dc, f.Tiles[i], x, y, 1);
                if (pick) Flag(dc, "推荐", Gold, x, 192, true);
                if (actual) Flag(dc, "实际", Coral, x, 319, false);
            }
        }

        private void Flag(DrawingContext dc, string text, Brush color, double x, int y, bool up)
        {
            dc.DrawRoundedRectangle(color, null, new Rect(x, y, 50, 25), 6, 6);
            dc.PushTransform(new TranslateTransform(x + 25, up ? y + 24 : y + 1));
            dc.DrawGeometry(color, null, up ? DownArrow : UpArrow);
            dc.Pop();
            Label(dc, text, x, y + 12, 50, 16, Shade, true, .5);
        }

        private readonly Geometry DownArrow = Geometry.Parse("M-6,0 L0,6 6,0Z"),
            UpArrow = Geometry.Parse("M-6,0 L0,-6 6,0Z");

        private void Label(DrawingContext dc, string value, double x, double cy, double width,
            double size, Brush color, bool bold = false, double alignment = 0)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var text = new FormattedText(value.ReplaceLineEndings(" "), CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, new Typeface(new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
                size, color, VisualTreeHelper.GetDpi(this).PixelsPerDip)
                { MaxTextWidth = width, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            dc.DrawText(text, new Point(x + (width - text.Width) * alignment, cy - text.Height * .5));
        }
    }
}

internal static class Ink
{
    public static readonly Brush Felt = Paint("#102D30");
    public static Brush Paint(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
