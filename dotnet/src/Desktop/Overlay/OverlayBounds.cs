namespace MahjongCodex.Desktop.Overlay;

public static class OverlayBounds
{
    // Monitor work area and target origin are physical pixels. Drag offsets are DIP.
    public static int Coordinate(int origin, double offset, int dpi, int size, int start, int end)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi);
        if (!double.IsFinite(offset) || size < 0 || end <= start) throw new ArgumentOutOfRangeException();
        var desired = origin + Math.Round(offset * dpi / 96);
        return (int)Math.Clamp(desired, start, Math.Max(start, (double)end - size));
    }
}
