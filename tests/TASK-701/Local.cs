using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32.SafeHandles;

static class Local
{
    // No exception text from the OS, deserializer or directory is exposed by the command.
    public sealed class Rejected(string reason) : Exception(reason);
    public static void Require(bool ok, string code)
    {
        if (!ok) throw new Rejected(code);
    }

    public static string DirectoryPath(string path)
    {
        Require(OperatingSystem.IsWindows() && !path.StartsWith('\\') && !path.StartsWith('/') &&
            !path.Split('/', '\\').Contains(".."), "path");
        var full = Path.GetFullPath(path);
        Require(full.Length >= 3 && full[1] == ':' && !full.AsSpan(2).Contains(':') &&
            new DriveInfo(full[..3]).DriveType == DriveType.Fixed, "drive");
        var parents = new Stack<DirectoryInfo>();
        for (var d = new DirectoryInfo(full); d != null; d = d.Parent) parents.Push(d);
        foreach (var d in parents)
            Require((File.GetAttributes(d.FullName) & FileAttributes.ReparsePoint) == 0, "link");
        return full;
    }

    [StructLayout(LayoutKind.Explicit, Size = 52)]
    struct FileInfoNative
    {
        [FieldOffset(40)] public uint LinkCount;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInfoNative info);

    public static byte[] Read(string path, int max = 16 * 1024 * 1024)
    {
        // Paths come exclusively from verifier-generated names and prechecked directories.
        Require((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0, "file");
        using var f = File.OpenRead(path);
        Require(GetFileInformationByHandle(f.SafeFileHandle, out var i) && i.LinkCount == 1, "link");
        Require(f.Length <= max, "size");
        var bytes = new byte[(int)f.Length];
        f.ReadExactly(bytes);
        return bytes;
    }

    static readonly JsonSerializerOptions Strict = new()
    {
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        MaxDepth = 16
    };

    public static T Parse<T>(string text) where T : class =>
        JsonSerializer.Deserialize<T>(text, Strict) ?? throw new Rejected("null");

    public static string Text(string path) => new UTF8Encoding(false, true).GetString(Read(path));

    public static T[] Rows<T>(string path) where T : class
    {
        using var reader = new StringReader(Text(path));
        var rows = new List<T>();
        while (reader.ReadLine() is { } line)
        {
            Require(line.Length is > 0 and <= 65536 && rows.Count < 100000, "line");
            rows.Add(Parse<T>(line));
        }
        return rows.ToArray();
    }

    public static void Inventory(string dir, IEnumerable<string> expected)
    {
        var names = Directory.EnumerateFileSystemEntries(dir).Select(Path.GetFileName);
        Require(names.Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal)), "inventory");
    }
}
