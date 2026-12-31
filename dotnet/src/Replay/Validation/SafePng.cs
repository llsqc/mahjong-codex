using System.Buffers.Binary;
using System.IO.Compression;

namespace MahjongCodex.Replay;

public sealed partial class ValidationJournal
{
    // The host owns rendering. Validate its narrow PNG format, never accept metadata or raw BGR.
    private static void CheckPng(ReadOnlySpan<byte> image)
    {
        Require(image.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
        image = image[8..];
        int width = 0, height = 0;
        using var compressed = new MemoryStream();
        while (image.Length >= 12)
        {
            int size = BinaryPrimitives.ReadInt32BigEndian(image);
            Require(size >= 0 && size <= image.Length - 12);
            var type = image.Slice(4, 4);
            var data = image.Slice(8, size);
            Require(Crc(image.Slice(4, size + 4)) == BinaryPrimitives.ReadUInt32BigEndian(image[(8 + size)..]));
            image = image[(12 + size)..];
            if (width == 0)
            {
                Require(type.SequenceEqual("IHDR"u8) && size == 13 &&
                    data[8..].SequenceEqual(new byte[] { 8, 2, 0, 0, 0 }));
                width = BinaryPrimitives.ReadInt32BigEndian(data);
                height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                Require(width is > 0 and <= 960 && height is > 0 and <= 960);
            }
            else if (type.SequenceEqual("IDAT"u8)) compressed.Write(data);
            else
            {
                Require(type.SequenceEqual("IEND"u8) && size == 0 && image.IsEmpty && compressed.Length > 0);
                compressed.Position = 0;
                using var pixels = new ZLibStream(compressed, CompressionMode.Decompress);
                Span<byte> row = stackalloc byte[width * 3 + 1];
                for (int y = 0; y < height; y++)
                {
                    Require(pixels.ReadAtLeast(row, row.Length, throwOnEndOfStream: false) == row.Length && row[0] <= 4);
                }
                Require(pixels.ReadByte() == -1);
                return;
            }
        }
        throw new InvalidDataException("invalid_png");
    }

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint crc = uint.MaxValue;
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++) crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xedb88320;
        }
        return ~crc;
    }
}
