using System.IO;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Text.Json;

namespace MahjongCodex.Desktop;

public sealed class SettingsException(string code) : Exception(code);

public sealed class DesktopSettings
{
    public int SchemaVersion => 1;
    public string? AkagiPath { get; }
    public string DecisionMode { get; }
    public int TimeoutMs { get; }
    public string PlayStyle { get; }

    public DesktopSettings(string? akagiPath = null, string decisionMode = "deep",
        int timeoutMs = 5000, string playStyle = "balanced")
    {
        if (timeoutMs is < 1 or > 5000) throw new SettingsException("invalid_timeout");
        if (decisionMode is not ("deep" or "smart" or "fast")) throw new SettingsException("invalid_mode");
        if (playStyle is null) throw new SettingsException("invalid_style");
        if (akagiPath != null)
        {
            var path = akagiPath.Replace('/', '\\');
            var drive = path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':';
            if (string.IsNullOrWhiteSpace(path) || path.Length > 32767 || path.StartsWith(@"\\") ||
                (drive && (path.Length < 3 || path[2] != '\\')) ||
                Path.GetFileName(path) is "" or ".." or "." ||
                path[(drive ? 2 : 0)..].Any(c => c < 32 || "<>:\"|?*".Contains(c)))
                throw new SettingsException("invalid_path");
        }
        AkagiPath = akagiPath;
        DecisionMode = decisionMode;
        TimeoutMs = timeoutMs;
        PlayStyle = playStyle is "safe" or "high_value" ? playStyle : "balanced";
    }

    public DesktopSettings Effective() => new(AkagiPath, timeoutMs: TimeoutMs);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        WriteIndented = true
    };
    private const int Limit = 256 * 1024;
    private static bool FileError(Exception e) =>
        e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    public static DesktopSettings Load(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            var buffer = new byte[Limit + 1];
            int count = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            if (count > Limit) throw new SettingsException("too_large");
            var root = JsonElement.Parse(buffer.AsSpan(0, count));
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("schema_version", out var v))
                throw new SettingsException("invalid_document");
            var names = new HashSet<string>();
            foreach (var p in root.EnumerateObject())
            {
                if (!names.Add(p.Name)) throw new SettingsException("duplicate_key");
                if (p.Name is not ("schema_version" or "akagi_path" or "decision_mode" or "play_style" or "timeout_ms"))
                    throw new SettingsException("unknown_key");
            }
            if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out int version) || version != 1)
                throw new SettingsException("unsupported_version");
            int timeout = 5000;
            if (root.TryGetProperty("timeout_ms", out var t) &&
                (t.ValueKind != JsonValueKind.Number || !t.TryGetInt32(out timeout)))
                throw new SettingsException("invalid_timeout");
            string? Read(string key, string? fallback, string code)
            {
                if (!root.TryGetProperty(key, out var item)) return fallback;
                if (fallback == null && item.ValueKind == JsonValueKind.Null) return null;
                if (item.ValueKind != JsonValueKind.String) throw new SettingsException(code);
                return item.GetString();
            }
            return new(Read("akagi_path", null, "invalid_path"), Read("decision_mode", "deep", "invalid_mode")!,
                timeout, Read("play_style", "balanced", "invalid_style")!);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return new(); }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { throw new SettingsException("invalid_json"); }
        catch (Exception e) when (FileError(e)) { throw new SettingsException("read_failed"); }
    }

    public void Save(string file)
    {
        string? temporary = null;
        try
        {
            var directory = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            var sibling = Path.Combine(directory.FullName, Path.GetRandomFileName());
            using (var stream = new FileStream(sibling, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                temporary = sibling;
                JsonSerializer.Serialize(stream, this, Options);
                stream.Flush(true);
            }
            File.Move(sibling, file, true);
            temporary = null;
        }
        catch (Exception e) when (FileError(e)) { throw new SettingsException("write_failed"); }
        finally
        {
            if (temporary != null)
                try { File.Delete(temporary); } catch (Exception e) when (FileError(e)) { }
        }
    }
}
