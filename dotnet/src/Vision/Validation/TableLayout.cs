using MahjongCodex.Domain.Validation;

namespace MahjongCodex.Vision;

// A single calibrated synthetic profile. The renderer and matcher share geometry
// and visible glyph templates, never an array of expected observations.
public sealed partial class TableAnalyser
{
    private const int Width = 960, Height = 540;
    private static readonly Box Panel = new(390, 208, 180, 110);
    private static readonly Box Result = new(300, 100, 360, 340);
    private static readonly Box Heading = new(444, 140, 72, 28);
    private static readonly Box Remaining = new(462, 252, 36, 21);

    private static Box Score(int player, bool result) => result
        ? new(420, 194 + player * 54, 120, 28)
        : new(402 + (player % 2) * 94, 220 + player / 2 * 72, 60, 14);

    private sealed record Rack(string Name, int X, int Y, int Columns, int Rows = 1, int Scale = 2)
    {
        public int Pitch => Scale == 3 ? 48 : 30;
        private int Line => Scale == 3 ? 64 : 40;
        public Box Bounds => new(X, Y, Columns * Pitch - 2, Rows * Line - 4);
        public Box Card(int slot) => new(X + slot % Columns * Pitch, Y + slot / Columns * Line,
            Pitch - 2, Line - 4);

        public Box Text(int slot)
        {
            var card = Card(slot);
            return new(card.X + (card.Width - 12 * Scale) / 2, card.Y + (card.Height - 7 * Scale) / 2,
                12 * Scale, 7 * Scale);
        }
    }

    private static readonly Rack[] Racks =
    [
        new("hand", 132, 454, 13, Scale: 3), new("draw", 772, 454, 1, Scale: 3),
        new("river_0", 390, 328, 6, 2), new("river_1", 588, 226, 6, 2),
        new("river_2", 390, 122, 6, 2), new("river_3", 192, 226, 6, 2),
        new("meld_0", 20, 466, 3), new("meld_1", 832, 250, 3),
        new("meld_2", 432, 46, 3), new("meld_3", 36, 250, 3), new("dora", 44, 44, 5)
    ];

    // Visible 5x7 block lettering, one column of tracking. Suit letters use capitals.
    private static readonly Dictionary<char, byte[]> Font = new()
    {
        ['0'] = [14,17,19,21,25,17,14], ['1'] = [4,12,4,4,4,4,14],
        ['2'] = [14,17,1,2,4,8,31], ['3'] = [30,1,1,14,1,1,30],
        ['4'] = [2,6,10,18,31,2,2], ['5'] = [31,16,16,30,1,1,30],
        ['6'] = [6,8,16,30,17,17,14], ['7'] = [31,1,2,4,8,8,8],
        ['8'] = [14,17,17,14,17,17,14], ['9'] = [14,17,17,15,1,2,12],
        ['m'] = [17,27,21,21,17,17,17], ['p'] = [30,17,17,30,16,16,16],
        ['s'] = [15,16,16,14,1,1,30], ['z'] = [31,1,2,4,8,16,31],
        ['E'] = [31,16,16,30,16,16,31], ['N'] = [17,25,25,21,19,19,17],
        ['D'] = [30,17,17,17,17,17,30]
    };
}
