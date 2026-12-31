using System.Buffers.Binary;
using System.IO.Compression;
using static Local;

// Structural checks cannot establish whether a valid image came from the trusted renderer.
static class Png
{
    static uint Crc(ReadOnlySpan<byte> data)
    {
        uint value = uint.MaxValue;
        foreach (byte b in data)
        {
            value ^= b;
            for (int i = 0; i < 8; i++)
                value = (value >> 1) ^ ((value & 1) == 1 ? 0xedb88320u : 0);
        }
        return ~value;
    }

    static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];

    public static void Check(ReadOnlySpan<byte> png)
    {
        Require(png.StartsWith(Signature), "png_header");
        var rest = png[8..];
        int height = 0, stride = 0;
        using var stream = new MemoryStream();
        while (rest.Length >= 12)
        {
            int size = BinaryPrimitives.ReadInt32BigEndian(rest);
            Require(size >= 0 && size <= rest.Length - 12, "png_size");
            var type = rest.Slice(4, 4);
            var data = rest.Slice(8, size);
            Require(Crc(rest.Slice(4, size + 4)) == BinaryPrimitives.ReadUInt32BigEndian(rest[(size+8)..]), "png_crc");
            rest = rest[(size+12)..];
            if (height == 0)
            {
                Require(type.SequenceEqual("IHDR"u8) && size == 13, "png_ihdr");
                int width = BinaryPrimitives.ReadInt32BigEndian(data);
                height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                Require(width is > 0 and <= 960 && height is > 0 and <= 960 &&
                    data[8] == 8 && data[9] == 2 && data[10..].SequenceEqual(new byte[3]), "png_format");
                stride = 1 + width * 3;
            }
            else if (type.SequenceEqual("IDAT"u8)) stream.Write(data);
            else if (type.SequenceEqual("IEND"u8))
            {
                Require(size == 0 && rest.Length == 0 && stream.Length > 0, "png_end");
                Require(stream.Length >= 6, "png_data");
                stream.Position = 0;
                uint a = 1, b = 0;
                using var inflate = new ZLibStream(stream, CompressionMode.Decompress);
                byte[] row = new byte[stride];
                for (int y = 0; y < height; y++)
                {
                    inflate.ReadExactly(row);
                    foreach (byte v in row) { a = (a + v) % 65521; b = (b + a) % 65521; }
                    Require(row[0] <= 4, "png_filter");
                }
                Require(inflate.ReadByte() == -1 && stream.Position == stream.Length &&
                    BinaryPrimitives.ReadUInt32BigEndian(stream.GetBuffer().AsSpan((int)stream.Length - 4)) ==
                    ((b << 16) | a), "png_data");
                return;
            }
            else throw new Rejected("png_metadata");

        }
        throw new Rejected("png_incomplete");
    }

    public static byte[] Fixture(bool text = false)
    {
        using var output = new MemoryStream();
        output.Write(Signature);
        void Chunk(ReadOnlySpan<byte> type, byte[] data)
        {
            byte[] block = new byte[data.Length + 12];
            BinaryPrimitives.WriteInt32BigEndian(block, data.Length);
            type.CopyTo(block.AsSpan(4));
            data.CopyTo(block, 8);
            BinaryPrimitives.WriteUInt32BigEndian(block.AsSpan(8 + data.Length), Crc(block.AsSpan(4, data.Length + 4)));
            output.Write(block);
        }
        Chunk("IHDR"u8, [0,0,0,1, 0,0,0,1, 8,2,0,0,0]);
        if (text) Chunk("tEXt"u8, [65,0,66]);
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionMode.Compress)) z.Write(new byte[4]);
        var bytes = compressed.ToArray();
        Chunk("IDAT"u8, bytes[..3]);
        Chunk("IDAT"u8, bytes[3..]);
        Chunk("IEND"u8, []);
        return output.ToArray();
    }
}
