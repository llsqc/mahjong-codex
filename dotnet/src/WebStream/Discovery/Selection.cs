using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace MahjongCodex.WebStream;

internal sealed partial class SessionFile
{
    private const uint OpenReparsePoint = 0x00200000, BackupSemantics = 0x02000000;
    private const uint GenericRead = 0x80000000, OpenExisting = 3;
    private const string Name = "inspector.jsonl";
    private static readonly HashSet<string> ExtraDenied = new(StringComparer.OrdinalIgnoreCase)
    {
        "history", "majsoul", "webview", "profile", "cache", "credentials", "login data", "default",
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$"
    };

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share,
        IntPtr security, uint disposition, uint flags, IntPtr template);

    private readonly record struct Stamp(Identity Id, uint CreatedHigh, uint CreatedLow);
    private Stamp[]? selection;
    private volatile bool retired;
    internal string CandidatePath => path;
    internal DateTime LastWriteUtc { get; private set; }
    internal long ScanSize { get; private set; }
    internal bool Selected => selection != null;

    // Stable across re-opening this selected file, distinct across rotations and games.
    // No path, names or source event data leave the reader.
    internal Guid GameKey(long offset, System.Text.Json.JsonElement start)
    {
        if (selection == null) throw new InvalidOperationException("unselected");
        var file = selection[^1];
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new {
            file.Id.Volume, file.Id.High, file.Id.Low, file.CreatedHigh, file.CreatedLow, offset, start
        });
        return new Guid(System.Security.Cryptography.SHA256.HashData(bytes).AsSpan(0,16));
    }
    internal void Retire() => retired = true;
    internal string VerifiedPath()
    {
        using var probe = Open(out _);
        return path;
    }

    private static bool Safe(string part)
    {
        string stem = part.Split('.')[0].TrimEnd();
        return part.Length > 0 && !part.EndsWith('.') && !part.EndsWith(' ') &&
            !part.Contains('~') && part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
            !Denied.Contains(part) && !ExtraDenied.Contains(part) && !ExtraDenied.Contains(stem) &&
            !(stem.Length == 4 && "0123456789¹²³".Contains(stem[3]) &&
              (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
               stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)));
    }

    private static SafeFileHandle Inspect(string path, bool directory, bool read, out Stamp stamp)
    {
        // Zero desired access at discovery. Never follow the final component.
        var handle = CreateFileW(path, read ? GenericRead : 0,
            directory ? FileShare.ReadWrite : FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero, OpenExisting, OpenReparsePoint | (directory ? BackupSemantics : 0), IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            handle.Dispose();
            if (error == 5) throw new UnauthorizedAccessException("check_read");
            throw new IOException("unavailable");
        }
        try
        {
            if (!GetFileInformationByHandle(handle, out var info)) throw new IOException();
            var flags = (FileAttributes)info.Attributes;
            if ((flags & (FileAttributes.Device | FileAttributes.ReparsePoint)) != 0 ||
                flags.HasFlag(FileAttributes.Directory) != directory || (!directory && info.Links != 1) ||
                (info.IndexHigh | info.IndexLow) == 0) throw new IOException();
            stamp = new(new(info.Volume, info.IndexHigh, info.IndexLow), info.CreatedHigh, info.CreatedLow);
            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    // Keep each checked parent open without delete sharing until the leaf is open.
    private sealed class Parents : IDisposable
    {
        private readonly List<SafeFileHandle> handles = [];
        internal readonly List<Stamp> Stamps = [];

        internal void Pin(string root, Stamp[]? expected, CancellationToken token)
        {
            if (new DriveInfo(root[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram)) throw new IOException();
            for (int end = 3; ; )
            {
                token.ThrowIfCancellationRequested();
                handles.Add(Inspect(root[..end], true, false, out var stamp));
                if (expected != null && stamp != expected[Stamps.Count]) throw new IOException();
                Stamps.Add(stamp);
                if (end == root.Length) break;
                end = root.IndexOf('\\', end + 1);
                if (end < 0) end = root.Length;
            }
        }

        public void Dispose()
        {
            foreach (var handle in handles) handle.Dispose();
        }
    }

    // Explicit selection never enumerates sibling sessions. Reuse pinned parents on every poll.
    internal static SessionFile SelectPractice(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            !char.IsAsciiLetter(path[0]) || path[1] != ':' || !path[3..].Split('/', '\\').All(Safe))
            throw new ArgumentException("path");
        var selected = new SessionFile(path);
        using var parents = new Parents();
        parents.Pin(Path.GetDirectoryName(selected.path)!, null, default);
        using var leaf = Inspect(selected.path, false, false, out var file);
        selected.selection = [.. parents.Stamps, file];
        return selected;
    }

    internal static List<SessionFile> Scan(string root, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root) ||
            !char.IsAsciiLetter(root[0]) || root[1] != ':') throw new ArgumentException();
        root = Path.TrimEndingDirectorySeparator(root.Replace('/', '\\'));
        if (!root[3..].Split('\\').All(Safe) ||
            !Path.GetFileName(root).Equals("logs", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException();

        using var parents = new Parents();
        parents.Pin(root, null, token);
        List<SessionFile> result = [];
        foreach (var dir in Directory.EnumerateDirectories(root))
        {
            token.ThrowIfCancellationRequested();
            if (!Safe(Path.GetFileName(dir))) continue;
            try
            {
                using var session = Inspect(dir, true, false, out var folder);
                var candidate = new SessionFile(Path.Combine(dir, Name));
                using var leaf = Inspect(candidate.path, false, false, out var file);
                if (!GetFileInformationByHandle(leaf, out var info)) continue;
                long write = ((long)info.WriteHigh << 32) | info.WriteLow;
                if (write < 0 || write > DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc).ToFileTimeUtc()) continue;
                candidate.LastWriteUtc = DateTime.FromFileTimeUtc(write);
                candidate.ScanSize = ((long)info.SizeHigh << 32) | info.SizeLow;
                candidate.selection = [.. parents.Stamps, folder, file];
                result.Add(candidate);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // A single uninspectable child is not a selectable session.
            }
        }
        result.Sort((a, b) => string.CompareOrdinal(Path.GetDirectoryName(a.path), Path.GetDirectoryName(b.path)));
        return result;
    }

    private FileStream OpenSelected(out Identity id)
    {
        if (retired) throw new IOException("stale");
        using var parents = new Parents();
        parents.Pin(Path.GetDirectoryName(path)!, selection, default);
        var handle = Inspect(path, false, true, out var file);
        try
        {
            if (file != selection![^1] || retired) throw new IOException("stale");
            id = file.Id;
            return new FileStream(handle, FileAccess.Read, 1);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }
}
