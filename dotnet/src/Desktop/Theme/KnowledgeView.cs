using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Text.RegularExpressions;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop.Theme;

// Static content only. The reader owns navigation, lookup and focus.
public static class KnowledgeView
{
    private static readonly Brush Felt = TileArtwork.Brush("#11483E");
    private static readonly Brush Gold = TileArtwork.Brush("#FFCF70");
    private static readonly Brush Ink = TileArtwork.Brush("#183B32");
    private static readonly Brush Tint = TileArtwork.Brush("#ECF4EF");

    public static FrameworkElement Groups(string[] labels, string[][] codes, int[][] marks)
    {
        if (labels.Length != codes.Length || codes.Length != marks.Length)
            throw new ArgumentException("Each group requires a label, tiles and highlight indices.");
        var panel = new WrapPanel();
        for (int i = 0; i < labels.Length; i++)
        {
            var label = labels[i];
            var tiles = codes[i];
            var selected = marks[i];
            if (selected.Any(index => index < 0 || index >= tiles.Length))
                throw new ArgumentOutOfRangeException(nameof(marks));
            var group = new StackPanel { Margin = new Thickness(8, 6, 8, 6) };
            var caption = new TextBlock
            {
                Text = label, Foreground = selected.Length > 0 ? Gold : Brushes.White,
                FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
                MaxWidth = tiles.Length == 0 ? double.PositiveInfinity : Math.Max(116, tiles.Length * 44)
            };
            group.Children.Add(caption);
            if (tiles.Length > 0)
            {
                var strip = new StackPanel { Orientation = Orientation.Horizontal };
                for (int j = 0; j < tiles.Length; j++)
                {
                    var tile = new Tile(tiles[j]);
                    var marked = selected.Contains(j);
                    var face = new TileFace { Tile = tile };
                    var name = $"{label}，{TileLabel.Describe(tile).Name}" + (marked ? "，关键牌" : "");
                    AutomationProperties.SetName(face, name);
                    face.ToolTip = name;
                    var frame = new Border
                    {
                        CornerRadius = new CornerRadius(6), Padding = new Thickness(1),
                        BorderBrush = marked ? Gold : Brushes.Transparent, BorderThickness = new Thickness(2),
                        Child = new Viewbox { Child = face, Width = 37, Height = 53 }
                    };
                    strip.Children.Add(frame);
                }
                // Keep the role and the entire meld together even at a line break.
                group.Children.Add(new Viewbox
                {
                    Child = strip, StretchDirection = StretchDirection.DownOnly,
                    HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 5, 0, 0)
                });
            }
            panel.Children.Add(group);
        }
        return new Border
        {
            Background = Felt, CornerRadius = new CornerRadius(12), Padding = new Thickness(8),
            Child = panel, Visibility = labels.Length == 0 ? Visibility.Collapsed : Visibility.Visible
        };
    }

    public static FrameworkElement Table(string[] headers, string[][] rows)
    {
        if (headers.Length == 0 || rows.Any(row => row.Length != headers.Length))
            throw new ArgumentException("Each value requires a column header.");
        return new PaymentTable(headers, rows);
    }

    private sealed class PaymentTable : Grid
    {
        private readonly int columns;
        private readonly int records;
        private readonly string[] labels;
        private bool? stacked;

        public PaymentTable(string[] headers, string[][] rows)
        {
            columns = headers.Length;
            labels = [.. headers];
            records = rows.Length;
            for (int i = 0; i <= records; i++)
            for (int j = 0; j < columns; j++)
            {
                var title = i == 0;
                var value = title ? headers[j] : rows[i-1][j];
                var body = new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap, FontSize = 15, LineHeight = 24,
                    Foreground = title ? Brushes.White : Ink,
                    FontWeight = title || j == 0 ? FontWeights.SemiBold : FontWeights.Normal
                };
                var prefix = new Run { FontWeight = FontWeights.SemiBold };
                body.Inlines.Add(prefix);
                // An amount moves to the next line with its sign, thousands separators and unit.
                var parts = Regex.Split(value, @"([+−-]?\d[\d,]*(?:\.\d+)?(?:点|番|符|本|人|%))");
                for (int k = 0; k < parts.Length; k++)
                {
                    var part = parts[k];
                    if (part.Length == 0) continue;
                    if (k % 2 == 1)
                        body.Inlines.Add(new InlineUIContainer(new TextBlock
                        {
                            Text = part, Foreground = body.Foreground, FontSize = body.FontSize,
                            FontWeight = body.FontWeight, TextWrapping = TextWrapping.Wrap
                        }) { BaselineAlignment = BaselineAlignment.Center });
                    else body.Inlines.Add(new Run(part));
                }
                AutomationProperties.SetName(body, title ? value : $"{headers[j]}，{value}");
                Children.Add(new Border
                {
                    Background = title ? Felt : i % 2 == 1 ? Tint : Brushes.White,
                    Child = body
                });
            }
        }

        protected override Size MeasureOverride(Size available)
        {
            var narrow = available.Width < columns * 142;
            if (stacked != narrow)
            {
                stacked = narrow;
                ColumnDefinitions.Clear();
                RowDefinitions.Clear();
                for (int j = 0; j < (narrow ? 1 : columns); j++) ColumnDefinitions.Add(new());
                for (int i = 0; i <= (narrow ? records * columns : records); i++)
                    RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int index = 0; index < Children.Count; index++)
                {
                    var cell = (Border)Children[index];
                    int row = index / columns, col = index % columns;
                    cell.Visibility = narrow && row == 0 ? Visibility.Collapsed : Visibility.Visible;
                    SetRow(cell, narrow ? Math.Max(0, index - columns + 1) : row);
                    SetColumn(cell, narrow ? 0 : col);
                    cell.Padding = narrow ? new Thickness(12, col == 0 ? 9 : 1, 12, col == columns-1 ? 9 : 1)
                        : new Thickness(10, 9, 10, 9);
                    var text = (TextBlock)cell.Child;
                    if (row > 0)
                    {
                        var prefix = (Run)text.Inlines.FirstInline!;
                        prefix.Text = narrow ? labels[col] + "　" : "";
                    }
                }
            }
            return base.MeasureOverride(available);
        }
    }
}
