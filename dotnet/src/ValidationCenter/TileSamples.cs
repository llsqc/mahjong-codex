using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MahjongCodex.Domain.Validation;

namespace MahjongCodex.ValidationCenter;

// Only the inset of individually validated faces is sampled. Persist a normalized
// five-ink glyph, never a source crop, title, screen coordinates or surrounding UI.
internal sealed class TileSamples
{
    private const int W = 24, H = 32;
    private static readonly byte[][] Palette =
        [[250,248,235], [180,30,36], [20,120,65], [30,65,146], [25,30,35]];
    private readonly List<byte[]> saved = [];
    private byte[][]? prior;
    public int Count => saved.Count;
    public void ClearPending() => prior = null;

    public byte[][] Collect(Pixels p, HandRow? row)
    {
        if (row == null || row.Tiles.Length < 10 || Count >= 128)
        {
            ClearPending();
            return [];
        }
        var faces = new List<byte[]>();
        foreach (var tile in row.Tiles)
        {
            if (tile.Width < W || tile.Height < H || tile.Y < p.Height * .70 || tile.X < 0 ||
                tile.X > p.Width - tile.Width || tile.Y > p.Height - tile.Height ||
                tile.Height < tile.Width * 1.05 || tile.Height > tile.Width * 1.85 ||
                Math.Abs(tile.Y + tile.Height - row.Bounds.Y - row.Bounds.Height) > tile.Height * .10)
            {
                ClearPending();
                return [];
            }
            var mask = new byte[W * H];
            int borderInk = 0;
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int u = tile.X + (x + 2) * tile.Width / (W + 3);
                int v = tile.Y + (y + 2) * tile.Height / (H + 3);
                int i = (p.Width * v + u) * 3;
                int b = p.Bgr[i], g = p.Bgr[i + 1], r = p.Bgr[i + 2];
                var ink = (byte)(Math.Min(r, Math.Min(g, b)) >= 155 ? 0 :
                    r > Math.Max(b, g) + 35 ? 1 : g > r + 25 && g > b ? 2 : b > r + 25 ? 3 : 4);
                if (x == 0 || y == 0 || x == W - 1 || y == H - 1)
                {
                    if (ink != 0) borderInk++;
                    continue;
                }
                mask[y * W + x] = ink;
            }
            if (borderInk > 8 || mask.Count(k => k != 0) > W * H / 2)
            {
                ClearPending();
                return [];
            }
            faces.Add(mask);
        }
        var old = prior;
        prior = faces.ToArray();
        if (old == null || old.Length != faces.Count) return [];
        var output = new List<byte[]>();
        for (int i = 0; i < faces.Count && Count < 128; i++)
        {
            var face = faces[i];
            if (Distance(face, old[i]) > 12 || saved.Any(a => Distance(face, a) <= 12)) continue;
            saved.Add(face);
            var rgb = new byte[W * H * 3];
            for (int j = 0; j < face.Length; j++) Palette[face[j]].CopyTo(rgb, j * 3);
            output.Add(SafeView.Encode(BitmapSource.Create(W, H, 96, 96, PixelFormats.Rgb24,
                null, rgb, W * 3)));
        }
        return output.ToArray();
    }

    private static int Distance(byte[] a, byte[] b)
    {
        int changes = 0;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) changes++;
        return changes;
    }
}
