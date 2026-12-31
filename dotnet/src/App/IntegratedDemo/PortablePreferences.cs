using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MahjongCodex.Desktop;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

namespace MahjongCodex.App.IntegratedDemo;

internal sealed class PortablePreferences(string root)
{
    public static bool Enabled(string root) => File.Exists(Path.Combine(root, "portable.flag"));
    private readonly string folder = Path.Combine(root, "config");
    private string FileName => Path.Combine(folder, "demo.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter<BaseLayout>(allowIntegerValues: false) }
    };

    private static DisplayPreferences Validate(DisplayPreferences value)
    {
        if (value.Source != null || value.MatchFormat != null) throw new SettingsException("invalid_preferences");
        // The shared validator requires a source and format. Neither belongs to a demo file or session.
        var checkedKeys = PreferenceRules.Validate(value with { Source = TableSourceKind.AkagiLog, MatchFormat = "east_only" });
        return checkedKeys with { Source = null, MatchFormat = null };
    }

    private DisplayPreferences? Read()
    {
        var directory = Directory.CreateDirectory(folder);
        if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new SettingsException("invalid_path");
        var file = new FileInfo(FileName);
        if (!file.Exists) return null;
        if (file.Attributes.HasFlag(FileAttributes.ReparsePoint) || file.Length > 16384)
            throw new SettingsException("invalid_document");
        return Validate(JsonSerializer.Deserialize<DisplayPreferences>(File.ReadAllBytes(FileName), Options)
            ?? throw new SettingsException("invalid_document"));
    }

    public DisplayPreferences LoadOrCreate()
    {
        try
        {
            if (Read() is { } saved) return saved;
            Save(PreferenceRules.Defaults, false);
            return PreferenceRules.Defaults;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { throw new SettingsException("read_failed"); }
    }

    public void Save(DisplayPreferences value) => Save(value, true);

    private void Save(DisplayPreferences value, bool replace)
    {
        try
        {
            if (replace) Read(); // Preserve damaged or incompatible files.
            var data = JsonSerializer.SerializeToUtf8Bytes(Validate(value), Options);
            var temp = Path.Combine(folder, Path.GetRandomFileName());
            var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                using (stream)
                {
                    stream.Write(data);
                    stream.Flush(true);
                }
                File.Move(temp, FileName, replace);
            }
            catch
            {
                File.Delete(temp);
                throw;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { throw new SettingsException("write_failed"); }
    }
}
