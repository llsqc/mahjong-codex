using System.Buffers.Binary;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using MahjongCodex.Domain.Validation;

namespace MahjongCodex.Desktop;

internal sealed class ValidationModel
{
    private Phase phase;
    private int selected = -1;
    private BitmapSource? image;
    public bool HasImage => image != null;
    public bool Offline { get; private set; }
    public Target[] Choices { get; private set; } = [];
    public Reading[] Readings { get; private set; } = [];
    public Target? TargetAt(int index) => index >= 0 && index < Choices.Length ? Choices[index] : null;
    public Reading? RegionAt(int index) => index > 0 && index <= Readings.Length ? Readings[index - 1] : null;
    public bool CanStart => phase is Phase.Ready or Phase.Stopped;
    public string PhaseLabel => phase switch
    {
        Phase.Idle => "待检测", Phase.Ready => "已就绪", Phase.Waiting => "等待牌桌",
        Phase.Running => "验证中", Phase.Paused => "已暂停", Phase.Stopped => "已停止", _ => "异常"
    };
    public string[] RegionNames => ["完整画面", .. Readings.Select(r => RegionName(r.Region))];

    private static string RegionName(string id)
    {
        if (id.Length >= 3 && id[^2] == '_' && id[^1] is >= '0' and <= '3')
        {
            string[] players = ["本人", "下家", "对家", "上家"];
            var label = id[..^2] switch { "river" => "牌河", "meld" => "副露", "score" => "点数", _ => null };
            if (label != null) return players[id[^1] - '0'] + label;
        }
        return id switch { "hand" => "手牌", "draw" => "摸牌", "dora" => "宝牌指示牌",
            "center" => "局况", "buttons" => "操作区", "timer" => "计时", _ => "其他区域" };
    }

    public void Clear()
    {
        image = null;
        Readings = [];
        phase = Phase.Fault;
    }

    public void Load(Status status)
    {
        Clear();
        Offline = status.Offline;
        Choices = status.Choices;
        phase = status.Phase;
        selected = status.Selected;
        if (phase is not (Phase.Running or Phase.Paused) || TargetAt(selected) == null) return;
        image = Decode(status.PreviewPng);
        if (image != null) Readings = status.Readings;
    }

    private static BitmapSource? Decode(byte[]? bytes)
    {
        if (bytes is not { Length: >= 33 and <= 33554432 } ||
            !bytes.AsSpan(0, 8).SequenceEqual((ReadOnlySpan<byte>)[137, 80, 78, 71, 13, 10, 26, 10])) return null;
        var w = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16));
        var h = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20));
        if (w is 0 or > 8192 || h is 0 or > 8192 || w * h > 16777216) return null;
        try
        {
            using var stream = new MemoryStream(bytes, false);
            var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            frame.Freeze();
            return frame;
        }
        catch (Exception) { return null; }
    }

    public BitmapSource? ImageFor(int target, int region)
    {
        if (target != selected || image == null) return null;
        if (region == 0) return image;
        if (RegionAt(region)?.Bounds is not { X: >= 0, Y: >= 0, Width: > 0, Height: > 0 } b ||
            TargetAt(target) is not { Width: > 0, Height: > 0 } t ||
            (long)b.X + b.Width > t.Width || (long)b.Y + b.Height > t.Height) return null;
        // Bounds are physical client pixels. The safe redraw can be downscaled.
        double sx = (double)image.PixelWidth / t.Width, sy = (double)image.PixelHeight / t.Height;
        int x = (int)(b.X * sx), y = (int)(b.Y * sy);
        int right = Math.Min(image.PixelWidth, (int)Math.Ceiling((b.X + b.Width) * sx));
        int bottom = Math.Min(image.PixelHeight, (int)Math.Ceiling((b.Y + b.Height) * sy));
        return new CroppedBitmap(image, new Int32Rect(x, y, right - x, bottom - y));
    }
}
