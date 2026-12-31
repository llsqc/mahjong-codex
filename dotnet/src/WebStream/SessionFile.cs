using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace MahjongCodex.WebStream;

/// <summary>Windows session file checks. The legacy path constructor never selects a fallback.</summary>
internal sealed partial class SessionFile
{
    private readonly string path;
    private static readonly HashSet<string> Denied = new(StringComparer.OrdinalIgnoreCase)
    {
        "sensitive", "user data", "browser", "webview2", "ebwebview", "chrome", "chromium",
        "firefox", "edge", "profiles", "cookies", "network", "local storage", "session storage", "indexeddb"
    };

    internal SessionFile(string value)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (string.IsNullOrEmpty(value) || value.StartsWith('\\') || value.StartsWith('/') ||
            (Path.IsPathRooted(value) && !Path.IsPathFullyQualified(value)) ||
            value.Split('\\', '/').Any(p => p is "." or ".." || p.EndsWith('.') || p.EndsWith(' ')))
            throw new ArgumentException("path");
        try { path = Path.GetFullPath(value); }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException)
        {
            throw new ArgumentException("path");
        }
        string[] parts = path[3..].Split('\\');
        if (path.StartsWith('\\') || parts.Length < 3 || parts[^1] != "inspector.jsonl" ||
            !parts[^3].Equals("logs", StringComparison.OrdinalIgnoreCase) ||
            parts.Any(p => Denied.Contains(p) || p.Contains('~') || p.Contains(':') ||
                p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new ArgumentException("path");
    }

    // BY_HANDLE_FILE_INFORMATION exposes hard-link count and identity even across equal-content rotations.
    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfoNative
    {
        public uint Attributes, CreatedLow, CreatedHigh, AccessLow, AccessHigh, WriteLow, WriteHigh;
        public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInfoNative info);

    internal readonly record struct Identity(uint Volume, uint High, uint Low);

    internal FileStream Open(out Identity id)
    {
        if (selection != null) return OpenSelected(out id);
        if (new DriveInfo(path[..3]).DriveType == DriveType.Network) throw new ArgumentException("path");
        for (int end = 3; ; )
        {
            var attrs = File.GetAttributes(path[..end]);
            if ((attrs & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                throw new ArgumentException("path");
            if (end == path.Length)
            {
                if (attrs.HasFlag(FileAttributes.Directory)) throw new ArgumentException("path");
                break;
            }
            end = path.IndexOf('\\', end + 1);
            if (end < 0) end = path.Length;
        }

        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
        try
        {
            if (!GetFileInformationByHandle(file.SafeFileHandle, out var info)) throw new IOException();
            if (info.Links != 1 || (info.IndexHigh | info.IndexLow) == 0 || !file.CanSeek)
                throw new ArgumentException("path");
            id = new(info.Volume, info.IndexHigh, info.IndexLow);
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }
}
