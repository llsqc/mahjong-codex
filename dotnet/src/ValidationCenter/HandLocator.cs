using MahjongCodex.Domain.Validation;

namespace MahjongCodex.ValidationCenter;

// Conservative cold start. Infer a row from repeated, separately bounded light tile faces.
// No text recognition, cropped bitmap, profile from the synthetic layout, or inferred tile labels.
internal sealed record HandRow(Box Bounds, Box[] Tiles, byte[][] Marks);
internal sealed class HandLocator : IAnalyser
{
    private HandRow? previous;
    private Box? anchor;
    private int frameWidth, frameHeight;
    internal int Candidates { get; private set; }
    internal HandRow? Row { get; private set; }
    internal string Reason { get; private set; } = "missing";
    internal void Reset() { Row = previous = null; anchor = null; }

    // Hover animation affects the top much more than the baseline of the row.
    internal static bool Aligned(Box a, Box b)
    {
        int dy = Math.Max(3, Math.Min(a.Height, b.Height) / 11);
        return Math.Abs(a.X - b.X) <= dy && Math.Abs(a.Width - b.Width) <= dy &&
            Math.Abs(a.Y + a.Height - b.Y - b.Height) <= dy &&
            Math.Abs(a.Height - b.Height) <= dy * 2;
    }

    public Observation Inspect(Pixels pixels, CancellationToken token)
    {
        if (frameWidth != pixels.Width || frameHeight != pixels.Height) Reset();
        frameWidth = pixels.Width;
        frameHeight = pixels.Height;
        Row = null;
        var row = Locate(pixels, token, anchor, n => Candidates = n);
        bool stable = row != null && previous != null && row.Tiles.Length == previous.Tiles.Length &&
            Aligned(row.Bounds, previous.Bounds);
        previous = row;
        Reason = row == null ? "missing" : !stable ? "unstable" : "uncalibrated";
        if (row == null || !stable) return new(false, false, [], [Reason]);
        Row = row;
        if (row.Tiles.Length >= 10) anchor = row.Tiles[0];
        bool draw = row.Tiles.Length % 3 == 2;
        var end = row.Tiles[^(draw ? 2 : 1)];
        var hand = row.Bounds with { Width = end.X + end.Width - row.Bounds.X };
        List<Reading> readings = [new("hand", hand, [], 0)];
        if (draw) readings.Add(new("draw", row.Tiles[^1], [], 0));
        return new(true, false, readings.ToArray(), ["uncalibrated"]);
    }

    internal static HandRow? Locate(Pixels frame, CancellationToken token, Box? anchor = null, Action<int>? report = null)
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
        // Collect complete faces across different scanlines before grouping them. A lifted
        // tile does not necessarily share a white rim with either neighbour.
        List<Box> faces = [];
        for (int y = h - 1; y >= h * 71 / 100; y -= Math.Max(1, h / 360))
        {
            token.ThrowIfCancellationRequested();
            for (int x = w / 30; x < w - w / 30; x++)
            {
                if (!Light(x, y)) continue;
                int start = x;
                while (x < w && Light(x, y)) x++;
                int width = x - start;
                if (width < minWidth || width > maxWidth) continue;
                int inset = Math.Max(1, width / 12);
                bool Edge(int r) => Light(start + inset, r) || Light(start + width - inset - 1, r);
                int top = y, bottom = y;
                while (top > 0 && y - top < width * 2 && Edge(top - 1)) top--;
                while (bottom + 1 < h && bottom - y < width * 2 && Edge(bottom + 1)) bottom++;
                int height = bottom - top + 1;
                if (height < width * 1.05 || height > width * 1.85 ||
                    top < h * .68 || bottom < h * .84) continue;
                int index = faces.FindIndex(b => Math.Abs(b.X - start) < width / 2);
                var box = new Box(start, top, width, height);
                if (index < 0) faces.Add(box);
                else if (width > faces[index].Width) faces[index] = box;
            }
        }
        report?.Invoke(faces.Count);
        faces.Sort((a, b) => a.X.CompareTo(b.X));
        HandRow? best = null;
        for (int first = 0; first < faces.Count;)
        {
            int stop = first + 1;
            var left = faces[first];
            while (stop < faces.Count)
            {
                var prior = faces[stop - 1];
                var next = faces[stop];
                int gap = next.X - prior.X - prior.Width;
                if (gap < -2 || gap > left.Width * .8 || Math.Abs(next.Width - left.Width) > left.Width * .17 ||
                    Math.Abs(next.Height - left.Height) > left.Height * .16) break;
                stop++;
            }
            var tiles = faces.GetRange(first, stop - first).ToArray();
            first = stop;
            int count = tiles.Length;
            if (count is < 1 or > 14 || count % 3 == 0 || left.X > w * .35) continue;
            // Short hands only follow a verified long row at the same position and scale.
            if (count < 10 && (anchor == null || !Aligned(left, anchor))) continue;
            int baseline = tiles.Select(t => t.Y + t.Height).Order().ElementAt(count / 2);
            if (tiles.Count(t => Math.Abs(t.Y + t.Height - baseline) > left.Height * .08) > 1 ||
                tiles.Any(t => Math.Abs(t.Y + t.Height - baseline) > left.Height * .30)) continue;
            int handCount = count % 3 == 2 ? count - 1 : count;
            if (Enumerable.Range(1, handCount - 1).Any(i =>
                tiles[i].X - tiles[i - 1].X > left.Width * 1.35)) continue;
            int upper = tiles.Min(t => t.Y), lower = tiles.Max(t => t.Y + t.Height);
            int right = tiles[^1].X + tiles[^1].Width;
            if (count >= 10 && (right - left.X < w * .35 || right < w * .55)) continue;
            byte[][] marks = tiles.Select(Signature).ToArray();
            if (marks.Count(a => a.Count(k => k != 0) is >= 1 and <= 18) < Math.Max(1, count - 2)) continue;
            if (best != null) return null;
            best = new(new(left.X, upper, right - left.X, lower - upper), tiles, marks);
        }
        return best;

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
