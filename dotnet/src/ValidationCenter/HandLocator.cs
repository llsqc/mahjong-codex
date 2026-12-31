using MahjongCodex.Domain.Validation;

namespace MahjongCodex.ValidationCenter;

// Conservative cold start. Infer a row from repeated, separately bounded light tile faces.
// No text recognition, cropped bitmap, profile from the synthetic layout, or inferred tile labels.
internal sealed record HandRow(Box Bounds, Box[] Tiles, byte[][] Marks);
internal sealed class HandLocator : IAnalyser
{
    private Box? last;
    internal HandRow? Row { get; private set; }
    internal void Reset() { Row = null; last = null; }

    public Observation Inspect(Pixels pixels, CancellationToken token)
    {
        Row = null;
        var row = Locate(pixels, token);
        var stable = row != null && last is { } prior &&
            Math.Abs(prior.X - row.Bounds.X) <= 3 && Math.Abs(prior.Y - row.Bounds.Y) <= 3 &&
            Math.Abs(prior.Width - row.Bounds.Width) <= 3 && Math.Abs(prior.Height - row.Bounds.Height) <= 3;
        last = row?.Bounds;
        if (row == null || !stable) return new(false, false, [], ["uncalibrated"]);
        Row = row;
        return new(true, false, [new("hand", row.Bounds, [], 0)], ["uncalibrated"]);
    }

    internal static HandRow? Locate(Pixels frame, CancellationToken token)
    {
        int w = frame.Width, h = frame.Height;
        byte[] data = frame.Bgr;
        if (w < 480 || h < 270 || w > 8192 || h > 8192 || data.Length != 3 * w * h) return null;
        bool Light(int x, int y)
        {
            int i = 3 * (y * w + x);
            return data[i] >= 148 && data[i + 1] >= 175 && data[i + 2] >= 175 &&
                Math.Abs(data[i + 1] - data[i + 2]) < 48;
        }

        // Horizontal runs close to either rim of the upright hand, never the lobby/header.
        int minWidth = Math.Max(12, w / 42), maxWidth = w / 14;
        List<(int X, int Size)> line = new(32);
        for (int y = h - 1; y >= h * 71 / 100; y -= Math.Max(1, h / 360))
        {
            token.ThrowIfCancellationRequested();
            line.Clear();
            for (int x = w / 30; x < w - w / 30; x++)
            {
                if (!Light(x, y)) continue;
                int start = x;
                while (x < w && Light(x, y)) x++;
                int width = x - start;
                if (width < minWidth || width > maxWidth) continue;
                if (line.Count > 0 && (x - width - line[^1].X > width * 1.35 ||
                    Math.Abs(line[^1].Size - width) > width * .17)) line.Clear();
                line.Add((start, width));
                if (line.Count < 10) continue;
                if (line.Count > 14) break;
                // Require a repeated row, a bounded vertical extent and coherent face heights.
                if (line.Count is not (10 or 13 or 14)) continue;
                if (line.Count < 14 && x + width < w && Light(x + width / 2, y)) continue;
                var tiles = new List<Box>();
                foreach (var slot in line)
                {
                    int inset = Math.Max(1, slot.Size / 12);
                    bool Edge(int row) => Light(slot.X + inset, row) || Light(slot.X + slot.Size - inset - 1, row);
                    int top = y, bottom = y;
                    while (top > 0 && y - top < slot.Size * 2 && Edge(top - 1)) top--;
                    while (bottom + 1 < h && bottom - y < slot.Size * 2 && Edge(bottom + 1)) bottom++;
                    int height = bottom - top + 1;
                    if (height < slot.Size * 1.05 || height > slot.Size * 1.85 ||
                        top < h * .68 || bottom < h * .84 ||
                        tiles.Count > 0 && (Math.Abs(tiles[0].Y - top) > height * .08 ||
                            Math.Abs(tiles[0].Height - height) > height * .10)) break;
                    tiles.Add(new(slot.X, top, slot.Size, height));
                }
                if (tiles.Count != line.Count) continue;
                int left = tiles[0].X, upper = tiles.Min(t => t.Y);
                int right = tiles[^1].X + tiles[^1].Width, lower = tiles.Max(t => t.Y + t.Height);
                if (left > w * .35 || right - left < w * .35 || right < w * .55) continue;
                byte[][] marks = tiles.Select(Signature).ToArray();
                if (marks.Count(a => a.Count(k => k != 0) is >= 1 and <= 18) < tiles.Count - 2) continue;
                return new(new(left, upper, right - left, lower - upper), [.. tiles], marks);
            }
        }
        return null;

        // 4 × 5 dominant ink classes per tile, no source pixels retained.
        byte[] Signature(Box box)
        {
            byte[] marks = new byte[20];
            Span<int> counts = stackalloc int[5];
            for (int j = 0; j < 20; j++)
            {
                counts.Clear();
                int x0 = box.X + (j % 4 + 1) * box.Width / 6;
                int x1 = box.X + (j % 4 + 2) * box.Width / 6;
                int y0 = box.Y + (j / 4 + 1) * box.Height / 7;
                int y1 = box.Y + (j / 4 + 2) * box.Height / 7;
                for (int r = y0; r < y1; ++r)
                for (int c = x0; c < x1; ++c)
                {
                    int i = 3 * (w * r + c);
                    int b = data[i], g = data[i + 1], red = data[i + 2];
                    int kind = Light(c, r) ? 0 : red > Math.Max(b, g) + 35 ? 1 :
                        g > red + 25 && g > b ? 2 : b > red + 25 ? 3 : 4;
                    counts[kind]++;
                }
                int best = 1;
                for (int k = 2; k <= 4; ++k) if (counts[k] > counts[best]) best = k;
                if (counts[best] * 6 >= (y1 - y0) * (x1 - x0)) marks[j] = (byte)best;
            }
            return marks;
        }
    }
}
