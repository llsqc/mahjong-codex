using System.Globalization;
using MahjongCodex.Domain.Validation;

namespace MahjongCodex.Vision;

public sealed partial class TableAnalyser
{
    // Geometry and visible text only. This is a vision stimulus, not a rules replay.
    public static Pixels Fixture(int step)
    {
        if (step is < 0 or > 60) throw new ArgumentOutOfRangeException(nameof(step));
        var frame = new Pixels(Width, Height, new byte[Width * Height * 3]);
        if (step == 0) return frame;

        void Fill(Box box, int rgb)
        {
            for (int y = box.Y; y < box.Y + box.Height; ++y)
            {
                int i = 3 * (y * Width + box.X);
                for (int x = 0; x < box.Width; ++x)
                {
                    frame.Bgr[i++] = (byte)(rgb & 255);
                    frame.Bgr[i++] = (byte)((rgb >> 8) & 255);
                    frame.Bgr[i++] = (byte)(rgb >> 16);
                }
            }
        }

        void Print(Box box, string text, int rgb)
        {
            int scale = box.Height / 7;
            for (int n = 0; n < text.Length; ++n)
            {
                byte[] mask = Font[text[n]];
                for (int y = 0; y < 7; ++y)
                    for (int x = 0; x < 5; ++x)
                        if ((mask[y] & (16 >> x)) != 0)
                            Fill(new(box.X + (n * 6 + x) * scale, box.Y + y * scale, scale, scale), rgb);
            }
        }

        bool result = step == 60;
        Fill(new(0, 0, Width, Height), result ? 0x142433 : 0x176c62);
        Fill(result ? Result : Panel, 0x101929);
        string[] scores = result ? ["32200", "27700", "23000", "17100"] : ["25000", "25000", "25000", "25000"];
        for (int i = 0; i < 4; ++i) Print(Score(i, result), scores[i], 0xfff8e8);
        if (result)
        {
            Print(Heading, "END", 0xffc44d);
            return frame;
        }

        int draws = (step + 1) / 2;
        Print(Remaining, (70 - draws).ToString("D2", CultureInfo.InvariantCulture), 0xfff8e8);
        string[] hand = ["m1","m2","m3","m0","m6","p2","p3","p4","s0","s6","z5","z5","z5"];
        string[] wall = ["p0","z1","s8","m7","z6","m8","s4","p7","p9","s2","m9","z2","s1","p1",
            "z3","m4","z4","p8","s7","s9","m5","p5","s5","p6","s3","z7","m2","p3","s4","z1"];
        var tiles = Racks.ToDictionary(r => r.Name, _ => new List<string>());
        tiles["dora"].Add("p4");
        for (int turn = 0; turn < draws; ++turn)
        {
            int player = turn % 4;
            string tile = wall[turn];
            if (turn * 2 + 2 > step)
            {
                if (player == 0) tiles["draw"].Add(tile);
                break;
            }
            if (player == 0)
            {
                int index = turn / 4;
                (tile, hand[index]) = (hand[index], tile);
            }
            tiles[$"river_{player}"].Add(tile);
        }

        tiles["hand"].AddRange(hand.Take(step >= 40 ? 10 : 13));
        if (step >= 40) tiles["meld_0"].AddRange(hand.Skip(10));
        if (step >= 12) tiles["meld_1"].AddRange(["s2","s3","s4"]);
        if (step >= 24) tiles["meld_2"].AddRange(["z6","z6","z6"]);
        if (step >= 48) tiles["meld_3"].AddRange(["p7","p8","p9"]);

        foreach (var rack in Racks)
        {
            var cards = tiles[rack.Name];
            for (int i = 0; i < cards.Count; ++i)
            {
                Fill(rack.Card(i), 0xfff8e8);
                Print(rack.Text(i), cards[i], cards[i][1] == '0' ? 0xae1126 : 0x182637);
            }
        }
        return frame;
    }
}
