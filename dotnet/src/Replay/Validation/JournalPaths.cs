using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace MahjongCodex.Replay;

public sealed partial class ValidationJournal
{
    // Keep directories open without delete sharing while their descendants are in use.
    private sealed class Pins : IDisposable
    {
        private readonly List<SafeFileHandle> handles = [];

        public string Open(string path, bool create)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
            Require(!path.StartsWith(@"\\", StringComparison.Ordinal) &&
                !path.StartsWith("//", StringComparison.Ordinal) &&
                !path.Split('/', '\\').Contains(".."));
            var directory = new DirectoryInfo(Path.GetFullPath(path));
            Require(directory.FullName[1] == ':' && !directory.FullName.AsSpan(2).Contains(':')
                && new DriveInfo(directory.Root.FullName).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Ram);
            var chain = new Stack<DirectoryInfo>();
            for (var part = directory; part != null; part = part.Parent) chain.Push(part);
            foreach (var part in chain) Add(part.FullName, create);
            return directory.FullName;
        }

        public void Add(string path, bool create)
        {
            if (!Directory.Exists(path))
            {
                Require(create && !File.Exists(path) && new DirectoryInfo(path).LinkTarget == null);
                Directory.CreateDirectory(path);
            }
            handles.Add(CheckedHandle(path, directory: true));
        }

        public static FileStream Read(string path)
        {
            var handle = CheckedHandle(path, directory: false);
            try { return new FileStream(handle, FileAccess.Read); }
            catch
            {
                handle.Dispose();
                throw;
            }
        }

        private static SafeFileHandle CheckedHandle(string path, bool directory)
        {
            const uint OpenReparsePoint = 0x00200000, BackupSemantics = 0x02000000, GenericRead = 0x80000000;
            var handle = CreateFileW(path, directory ? 0 : GenericRead,
                directory ? FileShare.ReadWrite : FileShare.Read, IntPtr.Zero, 3,
                OpenReparsePoint | (directory ? BackupSemantics : 0), IntPtr.Zero);
            try
            {
                if (handle.IsInvalid) throw new IOException("journal_open_failed");
                var attributes = File.GetAttributes(handle);
                Require((attributes & (FileAttributes.Device | FileAttributes.ReparsePoint)) == 0 &&
                    attributes.HasFlag(FileAttributes.Directory) == directory);
                if (!directory)
                    Require(GetFileInformationByHandleEx(handle, 1, out var info, 24) && info.Links == 1);
                return handle;
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            foreach (var handle in handles) handle.Dispose();
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct StandardInfo
    {
        [FieldOffset(16)] public uint Links;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share, IntPtr security,
        uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int kind, out StandardInfo info, int size);
}
