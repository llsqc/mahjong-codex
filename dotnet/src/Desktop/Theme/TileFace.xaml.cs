using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop.Theme;

public enum TileMark { None, Primary, Candidate }

public sealed record TileLabel(string Rank, string Suit, string Badge, string Name, string Ink)
{
    public static TileLabel Describe(Tile? tile, TileMark mark = TileMark.None)
    {
        var badge = mark switch { TileMark.Primary => "首选", TileMark.Candidate => "候选", _ => "" };
        var code = tile?.Code;
        var (rank, suit, ink) = code switch
        {
            null => ("？", "未知", "Muted"),
            [var n, 'z'] => ("东南西北白发中"[n - '1'].ToString(), "字",
                n == '7' ? "Red" : n == '6' ? "Felt" : "Ink"),
            _ => (code[0] == '0' ? "赤五" : "〇一二三四五六七八九"[code[0] - '0'].ToString(),
                code[1] switch { 'm' => "万", 'p' => "筒", _ => "索" },
                code[0] == '0' ? "Red" : code[1] switch { 'p' => "Blue", 's' => "Felt", _ => "Ink" })
        };
        var name = code == null ? "未知牌" : code[1] == 'z' ? rank : rank + suit;
        return new(rank, suit, badge, badge.Length == 0 ? name : $"{badge} · {name}", "V31." + ink);
    }
}

public partial class TileFace : UserControl
{
    public static readonly DependencyProperty TileProperty = DependencyProperty.Register(
        nameof(Tile), typeof(Tile), typeof(TileFace), new PropertyMetadata(null, Changed));
    public static readonly DependencyProperty MarkProperty = DependencyProperty.Register(
        nameof(Mark), typeof(TileMark), typeof(TileFace), new PropertyMetadata(TileMark.None, Changed));

    public Tile? Tile { get => (Tile?)GetValue(TileProperty); set => SetValue(TileProperty, value); }
    public TileMark Mark { get => (TileMark)GetValue(MarkProperty); set => SetValue(MarkProperty, value); }

    public TileFace()
    {
        InitializeComponent();
        Refresh();
    }

    private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((TileFace)sender).Refresh();

    private void Refresh()
    {
        var label = TileLabel.Describe(Tile, Mark);
        Artwork.Source = TileArtwork.For(Tile);
        var primary = Mark == TileMark.Primary;
        var candidate = Mark == TileMark.Candidate;
        Body.RenderTransform = new TranslateTransform(0, -Body.Height * (primary ? .13 : candidate ? .09 : 0));
        Pointer.Visibility = primary ? Visibility.Visible : Visibility.Collapsed;
        Compare.Visibility = candidate ? Visibility.Visible : Visibility.Collapsed;
        Outline.BorderBrush = primary ? Pointer.Fill : candidate ? TileArtwork.Brush("#86DEEC") : null;
        Edge.Visibility = primary ? Visibility.Collapsed : Visibility.Visible;
        Base.Background = TileArtwork.Brush(primary ? "#BC9851" : "#A7A891");
        Base.Effect = primary
            ? new DropShadowEffect { Color = Color.FromRgb(255, 206, 104), ShadowDepth = 0, BlurRadius = 19, Opacity = .35 }
            : new DropShadowEffect { Color = Color.FromRgb(9, 38, 29), Direction = 270, ShadowDepth = 2.5, BlurRadius = 7, Opacity = .35 };
        AutomationProperties.SetName(this, label.Name);
        ToolTip = label.Name;
    }
}
