using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using MahjongCodex.Desktop.Theme;
using Xunit;

namespace MahjongCodex.Desktop.Tests.Restore.Task210;

public class Task210Tests
{
    private static void OnSta(System.Action run)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { run(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
        if (error != null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    private static IEnumerable<GlyphRunDrawing> Glyphs(DrawingGroup group) =>
        group.Children.OfType<GlyphRunDrawing>().Concat(group.Children.OfType<DrawingGroup>().SelectMany(Glyphs));

    private static DrawingGroup Drawing(TileFace face) =>
        (DrawingGroup)((DrawingImage)((Image)face.FindName("Artwork")).Source).Drawing;

    [Fact]
    public void EveryFaceHasFrozenArtworkAndUniqueAccessibleName() => OnSta(() =>
    {
        var face = new TileFace();
        var names = new HashSet<string>();
        var drawings = new HashSet<DrawingGroup>();
        foreach (var suit in "mpsz")
        foreach (var n in suit == 'z' ? "1234567" : "0123456789")
        {
            face.Tile = new($"{n}{suit}");
            var drawing = Drawing(face);
            Assert.True(drawing.IsFrozen);
            Assert.Equal(new Rect(0, 0, 60, 80), drawing.Bounds);
            Assert.True(drawings.Add(drawing));
            Assert.True(names.Add(AutomationProperties.GetName(face)));
            if (suit is 'm' or 'z')
                Assert.Equal(suit == 'm' ? 2 : 1, Glyphs(drawing).Count());
            else if (face.Tile.Code == "1s")
                Assert.True(drawing.Children.OfType<GeometryDrawing>().Count() >= 6);
            else
            {
                var pips = drawing.Children.OfType<DrawingGroup>().ToArray();
                Assert.Equal(n == '0' ? 5 : n - '0', pips.Length);
                foreach (var pip in pips)
                {
                    var shape = (GeometryDrawing)pip.Children[0];
                    Assert.Equal(suit == 'p' ? typeof(EllipseGeometry) : typeof(RectangleGeometry), shape.Geometry.GetType());
                    if (n == '0') Assert.Equal("#FFC43E30", shape.Brush.ToString());
                    Assert.Equal(n > '7' ? .8 : 1, pip.Transform.Value.M11);
                }
            }
        }
        Assert.Equal(37, names.Count);
    });

    [Fact]
    public void SevenDotsMatchDiagonalAndLowerPairs() => OnSta(() =>
    {
        var face = new TileFace { Tile = new("7p") };
        var pips = Drawing(face).Children.OfType<DrawingGroup>().ToArray();
        Assert.Equal(new Point[] { new(11,12), new(30,19), new(49,26), new(16,43), new(44,43), new(16,66), new(44,66) },
            pips.Select(p => p.Transform.Transform(new Point())));
        Assert.Equal(new[] { "#FFC43E30", "#FFC43E30", "#FFC43E30", "#FF285C90", "#FF285C90", "#FF285C90", "#FF285C90" },
            pips.Select(p => ((GeometryDrawing)p.Children[0]).Brush.ToString()));
    });

    [Fact]
    public void MarksResetInsideUniformViewbox() => OnSta(() =>
    {
        var face = new TileFace { Tile = new("0m"), Mark = TileMark.Primary };
        var box = new Viewbox { Child = face, Stretch = Stretch.Uniform };
        box.Measure(new Size(27, 50));
        Assert.Equal(new Size(27, 38), box.DesiredSize);
        var outline = (Border)face.FindName("Outline");
        var pointer = (FrameworkElement)face.FindName("Pointer");
        var compare = (FrameworkElement)face.FindName("Compare");
        var body = (FrameworkElement)face.FindName("Body");
        Assert.Equal("#FFFFCF70", outline.BorderBrush.ToString());
        Assert.Equal(Visibility.Visible, pointer.Visibility);
        Assert.Equal(-.13 * body.Height, body.RenderTransform.Value.OffsetY);
        face.Mark = TileMark.Candidate;
        Assert.Equal("#FF86DEEC", outline.BorderBrush.ToString());
        Assert.Equal(Visibility.Collapsed, pointer.Visibility);
        Assert.Equal(Visibility.Visible, compare.Visibility);
        Assert.Equal(-.09 * body.Height, body.RenderTransform.Value.OffsetY);
        Assert.Equal("候选 · 赤五万", face.ToolTip);
        face.Tile = null;
        face.Mark = TileMark.None;
        Assert.Null(outline.BorderBrush);
        Assert.Equal(Visibility.Collapsed, compare.Visibility);
        Assert.Equal(0, body.RenderTransform.Value.OffsetY);
        Assert.Equal("未知牌", AutomationProperties.GetName(face));
    });

    [Fact]
    public void ThemeLoadsAndAppliesPanelAndButtonTemplates() => OnSta(() =>
    {
        var resources = (ResourceDictionary)Application.LoadComponent(
            new Uri("/MahjongCodex.Desktop;component/Theme/V31.xaml", UriKind.Relative));
        foreach (var key in "Canvas Card Ink Felt Muted Line Gold Blue Red Font Body Title Heading Caption Panel Button".Split(' '))
            Assert.True(resources.Contains("V31." + key));
        var panel = new Border { Style = (Style)resources["V31.Panel"] };
        Assert.Equal(new Thickness(21, 19, 21, 19), panel.Padding);
        Assert.Equal(new CornerRadius(16), panel.CornerRadius);
        Assert.Equal("#FFFFFFFF", panel.Background.ToString());
        foreach (var key in new[] { "V31.Button", "V31.SecondaryButton" })
        {
            var button = new Button { Style = (Style)resources[key], Content = "返回对局" };
            Assert.True(button.ApplyTemplate());
            Assert.Equal(14, button.FontSize);
            var frame = (Border)button.Template.FindName("Frame", button);
            Assert.Equal(new CornerRadius(9), frame.CornerRadius);
            Assert.Equal(key == "V31.Button" ? "#FF116347" : "#FFFFFFFF", frame.Background.ToString());
        }
    });
}
