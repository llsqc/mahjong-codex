using System.Security.Cryptography;
using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.Parity;

public sealed class ManualClock : IClock
{
    public TimeSpan Now { get; private set; }

    public ManualClock(TimeSpan start = default) => AdvanceTo(start);

    public void AdvanceBy(TimeSpan elapsed) => AdvanceTo(Now + elapsed);

    public void AdvanceTo(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, Now);
        Now = time;
    }
}

public sealed record FixtureCase(string Id, string Module, JsonElement Input, JsonElement Expected)
{
    public void AssertExpected(JsonElement actual) => ParityAssert.Equal(Id, Expected, actual);
}

public static class Fixtures
{
    private const string ManifestHash = "4051af94537b3df14e9a18838cef924999b84e034bfc33d7447c16bec733e021";

    public static IReadOnlyDictionary<string, FixtureCase> Load(string? directory = null)
    {
        directory ??= FindDirectory();
        var manifest = Read(directory, "manifest.json", ManifestHash);
        var baseline = manifest.GetProperty("baseline").GetString();
        var cases = new Dictionary<string, FixtureCase>(StringComparer.Ordinal);
        foreach (var group in manifest.GetProperty("modules").EnumerateArray())
        {
            var module = group.GetProperty("module").GetString()!;
            var rows = Read(directory, group.GetProperty("file").GetString()!, group.GetProperty("sha256").GetString()!);
            if (rows.GetArrayLength() != group.GetProperty("count").GetInt32())
                throw new InvalidDataException($"Invalid count for {module}");
            foreach (var row in rows.EnumerateArray())
            {
                var id = row.GetProperty("id").GetString()!;
                if (row.GetProperty("baseline").GetString() != baseline ||
                    row.GetProperty("module").GetString() != module ||
                    !cases.TryAdd(id, new(id, module, row.GetProperty("input"), row.GetProperty("expected"))))
                    throw new InvalidDataException($"Invalid fixture {module}/{id}");
            }
        }
        if (cases.Count != manifest.GetProperty("count").GetInt32())
            throw new InvalidDataException("Invalid fixture total");
        return cases.AsReadOnly();
    }

    private static JsonElement Read(string directory, string file, string hash)
    {
        var bytes = File.ReadAllBytes(Path.Combine(directory, file));
        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != hash)
            throw new InvalidDataException($"SHA-256 mismatch for {file}");
        return JsonElement.Parse(bytes);
    }

    private static string FindDirectory()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "migration", "fixtures");
            if (File.Exists(Path.Combine(path, "manifest.json"))) return path;
        }
        throw new DirectoryNotFoundException("Missing migration/fixtures");
    }
}
