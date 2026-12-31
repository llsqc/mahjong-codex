namespace MahjongCodex.Desktop.Overlay;

public static class OverlayBounds
{
    public static int Side(int start, int end, int width, int mainLeft, int mainRight, int dpi)
    {
        var inset = (end - start) / 50;
        var gap = (int)Math.Ceiling(12 * dpi / 96.0);
        var right = end - width - inset;
        if (mainRight > start && mainLeft < end && mainRight > mainLeft)
        {
            if (end - mainRight >= width + gap) return Math.Max(right, mainRight + gap);
            if (mainLeft - start >= width + gap) return Math.Min(start + inset, mainLeft - width - gap);
        }
        return Math.Max(start, right);
    }

    // Monitor work area and target origin are physical pixels. Drag offsets are DIP.
    public static int Coordinate(int origin, double offset, int dpi, int size, int start, int end)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi);
        if (!double.IsFinite(offset) || size < 0 || end <= start) throw new ArgumentOutOfRangeException();
        var desired = origin + Math.Round(offset * dpi / 96);
        return (int)Math.Clamp(desired, start, Math.Max(start, (double)end - size));
    }
}
