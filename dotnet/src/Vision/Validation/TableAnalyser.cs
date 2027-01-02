using MahjongCodex.Domain.Validation;
using Rect = MahjongCodex.Domain.PixelRect;

namespace MahjongCodex.Vision;

public sealed partial class TableAnalyser : IAnalyser
{
    public Observation Inspect(Pixels pixels, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        static Observation Reject(string issue) => new(false, false, [], [issue]);
        if (pixels is not { Width: > 0 and <= 16384, Height: > 0 and <= 16384, Bgr: not null } ||
            pixels.Bgr.Length != 3L * pixels.Width * pixels.Height) return Reject("invalid_frame");

        var active = Locate(pixels, token);
        if (active.Width == 0 || active.Height == 0) return Reject("no_table");
        if (active.Width < Width * .75 || active.Height < Height * .75 ||
            Math.Abs(active.Width * Height - active.Height * Width) > active.Width * Height * .025)
            return Reject("geometry");

        var image = new Profile(pixels, active);
        var readings = new List<Reading>();
        var issues = new HashSet<string>();
        // Require a complete visible standings panel before reporting a terminal frame.
        bool end = image.Text(Heading, 3, Ink.Gold) == "END";
        if (end)
        {
            if (image.Coverage(Result, Ink.Dark) < .75) return Reject("uncertain");
        }
        else if (image.Coverage(new(0, 0, Width, Height), Ink.Felt) < .45 ||
                 image.Coverage(Panel, Ink.Dark) < .65)
            return Reject("uncalibrated");

        int scoreCount = 0;
        for (int i = 0; i < 4; ++i)
        {
            token.ThrowIfCancellationRequested();
            var box = Score(i, end);
            if (image.Number($"score_{i}", box, 5, readings)) ++scoreCount;
            else issues.Add("unreadable");
        }
        if (end) return scoreCount == 4 ? new(false, true, readings.ToArray(), []) : Reject("uncertain");
        if (!image.Number("center", Remaining, 2, readings)) issues.Add("unreadable");
        if (scoreCount < 2) return Reject("uncalibrated");

        int visible = 0;
        foreach (var rack in Racks)
        {
            token.ThrowIfCancellationRequested();
            var cards = new List<string>();
            bool gap = false, damaged = false;
            for (int index = 0; index < rack.Rows * rack.Columns; ++index)
            {
                var card = rack.Card(index);
                if (image.Coverage(card, Ink.Felt) > .95)
                {
                    gap = true;
                    continue;
                }
                if (gap || image.Coverage(card, Ink.White) < .66 ||
                    image.Tile(rack.Text(index)) is not string tile)
                {
                    damaged = true;
                    continue;
                }
                cards.Add(tile);
                ++visible;
            }

            damaged |= rack.Name switch
            {
                "hand" => cards.Count is not (13 or 10 or 7 or 4 or 1),
                "dora" => cards.Count == 0,
                "meld_0" or "meld_1" or "meld_2" or "meld_3" => cards.Count is not (0 or 3),
                _ => false
            };
            if (damaged) issues.Add("unknown_tile");
            if (damaged || cards.Count > 0)
                readings.Add(new(rack.Name, image.Map(rack.Bounds), damaged ? [] : cards.ToArray(),
                    damaged ? 0 : .95));
        }
        token.ThrowIfCancellationRequested();
        if (visible < 4) return Reject("uncalibrated");
        return new(true, false, readings.ToArray(), issues.ToArray());
    }

    // Strip near-black letterboxing. Ignore sparse specks along an otherwise empty edge.
    private static Rect Locate(Pixels p, CancellationToken token)
    {
        bool Lit(int start, int stride, int count)
        {
            token.ThrowIfCancellationRequested();
            int hits = 0;
            int jump = Math.Max(1, count / 128);
            for (int i = 0; i < count; i += jump)
            {
                int offset = (start + i * stride) * 3;
                if ((p.Bgr[offset] > 18 || p.Bgr[offset + 1] > 18 || p.Bgr[offset + 2] > 18)
                    && ++hits >= Math.Min(3, count)) return true;
            }
            return false;
        }

        int top = 0, bottom = p.Height, left = 0, right = p.Width;
        while (top < bottom && !Lit(top * p.Width, 1, p.Width)) ++top;
        while (bottom > top && !Lit((bottom - 1) * p.Width, 1, p.Width)) --bottom;
        if (top == bottom) return default;
        while (left < right && !Lit(left + top * p.Width, p.Width, bottom - top)) ++left;
        while (right > left && !Lit(right - 1 + top * p.Width, p.Width, bottom - top)) --right;
        return new(left, top, right - left, bottom - top);
    }

    private enum Ink { Other, Felt, Dark, White, Gold, Red }
    private sealed class Profile(Pixels pixels, Rect active)
    {
        public Box Map(Box box)
        {
            var r = Coordinates.Table(active, new(box.X, box.Y, box.Width, box.Height), new(Width, Height));
            return new(r.Left, r.Top, r.Width, r.Height);
        }

        private Ink Sample(int x, int y)
        {
            int offset = 3 * ((active.Top + y * active.Height / Height) * pixels.Width +
                active.Left + x * active.Width / Width);
            int b = pixels.Bgr[offset], g = pixels.Bgr[offset + 1], r = pixels.Bgr[offset + 2];
            if (r > 190 && g > 190 && b > 180) return Ink.White;
            if (r > 185 && g > 135 && b < 130) return Ink.Gold;
            if (r > 120 && g < 80 && b < 90) return Ink.Red;
            if (g > 65 && g - r > 30 && b > r + 15 && b <= g + 35) return Ink.Felt;
            if (r < 70 && g < 85 && b is > 20 and < 100) return Ink.Dark;
            return Ink.Other;
        }

        public double Coverage(Box box, Ink ink)
        {
            int count = 0;
            for (int j = 0; j < 12; ++j)
                for (int i = 0; i < 16; ++i)
                    if (Sample(box.X + (2 * i + 1) * box.Width / 32,
                        box.Y + (2 * j + 1) * box.Height / 24) == ink) ++count;
            return count / 192d;
        }

        public string? Text(Box box, int length, Ink ink)
        {
            int scale = box.Height / 7;
            Ink background = ink is Ink.Gold or Ink.White ? Ink.Dark : Ink.White;
            Span<byte> raster = stackalloc byte[7];
            Span<char> label = stackalloc char[length];
            for (int n = 0; n < length; ++n)
            {
                raster.Clear();
                for (int y = 0; y < 7; ++y)
                    for (int x = 0; x < 6; ++x)
                    {
                        var pixel = Sample(box.X + (6 * n + x) * scale + scale / 2,
                            box.Y + y * scale + scale / 2);
                        if (pixel == ink && x < 5) raster[y] |= (byte)(16 >> x);
                        else if (pixel != background) return null;
                    }
                char match = default;
                foreach (var (glyph, mask) in Font)
                    if (raster.SequenceEqual(mask)) { match = glyph; break; }
                if (match == default) return null;
                label[n] = match;
            }
            return new string(label);
        }

        public string? Tile(Box box)
        {
            var dark = Text(box, 2, Ink.Dark);
            if (dark is ['m' or 'p' or 's', >= '1' and <= '9'] or ['z', >= '1' and <= '7']) return dark;
            var red = Text(box, 2, Ink.Red);
            return red is "m0" or "p0" or "s0" ? red : null;
        }
        public bool Number(string name, Box box, int length, List<Reading> readings)
        {
            var value = Text(box, length, Ink.White);
            bool valid = value != null && value.All(char.IsAsciiDigit) && value[0] != '0';
            readings.Add(new(name, Map(box), valid ? [value!] : [], valid ? .95 : 0));
            return valid;
        }
    }
}
