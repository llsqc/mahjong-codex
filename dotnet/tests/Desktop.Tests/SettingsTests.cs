using System.IO;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Desktop.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string directory;
    private readonly string file;

    public SettingsTests()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "tasks", "TASK-094.md")))
            root = root.Parent;
        directory = Directory.CreateDirectory(Path.Combine(root!.FullName, "scratch", "settings-" + Guid.NewGuid())).FullName;
        file = Path.Combine(directory, "设置.json");
    }

    public void Dispose()
    {
        File.Delete(file);
        Directory.Delete(directory);
    }

    [Xunit.Fact]
    public void MissingAndPartialSettingsUseV1Defaults()
    {
        var settings = DesktopSettings.Load(file);
        Assert.False(File.Exists(file));
        settings.Save(file);
        var expected = JsonElement.Parse("""{"schema_version":1,"akagi_path":null,"decision_mode":"deep","timeout_ms":5000,"play_style":"balanced"}""");
        ParityAssert.Equal("settings.defaults", expected, JsonElement.Parse(File.ReadAllBytes(file)));
        File.WriteAllText(file, """{"schema_version":1,"play_style":"other"}""");
        Assert.Equal("balanced", DesktopSettings.Load(file).PlayStyle);
    }

    [Theory]
    [InlineData(0, 1, TableSourceKind.SteamVision, "hanchan")]
    [InlineData(1, 0, TableSourceKind.AkagiLog, "east_only")]
    public void ExplicitChoicesAndIndependentReadiness(int source, int format, TableSourceKind kind, string match)
    {
        var vm = new SettingsViewModel(new());
        vm.SetReady(kind, true);
        Assert.Equal(source == 0 ? "已就绪" : "未就绪", vm.SteamStatus);
        Assert.Equal(source == 1 ? "已就绪" : "未就绪", vm.LogStatus);
        Assert.Equal("select_source", Assert.Throws<SettingsException>(() => vm.Confirm()).Message);
        vm.SourceIndex = source;
        Assert.Equal("select_format", Assert.Throws<SettingsException>(() => vm.Confirm()).Message);
        vm.FormatIndex = format;
        var selection = vm.Confirm();
        Assert.Equal(kind, selection.Source);
        Assert.Equal(match, selection.Format);
        vm.Timeout = "5001";
        Assert.Equal("invalid_timeout", Assert.Throws<SettingsException>(() => vm.Confirm()).Message);
    }

    [Theory]
    [InlineData("smart", "safe", 1)]
    [InlineData("fast", "high_value", 5000)]
    public void RoundTripPreservesPreferencesOnly(string mode, string style, int timeout)
    {
        const string path = @"D:\合成 路径\模型\示例.exe";
        new DesktopSettings().Save(file);
        new DesktopSettings(path, mode, timeout, style).Save(file);
        Assert.Single(Directory.EnumerateFiles(directory));
        Assert.Contains("合成", File.ReadAllText(file));
        var saved = DesktopSettings.Load(file);
        Assert.Equal((path, mode, timeout, style), (saved.AkagiPath, saved.DecisionMode, saved.TimeoutMs, saved.PlayStyle));
        var runtime = saved.Effective();
        Assert.Equal((path, "deep", timeout, "balanced"),
            (runtime.AkagiPath, runtime.DecisionMode, runtime.TimeoutMs, runtime.PlayStyle));
        Assert.DoesNotContain(path, saved.ToString());
    }

    [Theory]
    [InlineData("{", "invalid_json")]
    [InlineData("{}", "invalid_document")]
    [InlineData("""{"schema_version":1,"schema_version":1}""", "duplicate_key")]
    [InlineData("""{"schema_version":2}""", "unsupported_version")]
    [InlineData("""{"schema_version":1,"extra":"synthetic"}""", "unknown_key")]
    [InlineData("""{"schema_version":1,"timeout_ms":1.0}""", "invalid_timeout")]
    [InlineData("""{"schema_version":1,"timeout_ms":0}""", "invalid_timeout")]
    [InlineData("""{"schema_version":1,"play_style":false}""", "invalid_style")]
    [InlineData("""{"schema_version":1,"decision_mode":"unknown"}""", "invalid_mode")]
    [InlineData("""{"schema_version":1,"akagi_path":"//example/share/file"}""", "invalid_path")]
    public void InvalidInputIsNeverRewritten(string json, string code)
    {
        File.WriteAllText(file, json);
        Assert.Equal(code, Assert.Throws<SettingsException>(() => DesktopSettings.Load(file)).Message);
        Assert.Equal(json, File.ReadAllText(file));
    }

    [Xunit.Fact]
    public void OversizeAndFailedReplaceKeepOriginal()
    {
        File.WriteAllBytes(file, new byte[262145]);
        Assert.Equal("too_large", Assert.Throws<SettingsException>(() => DesktopSettings.Load(file)).Message);
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.Equal("write_failed", Assert.Throws<SettingsException>(() => new DesktopSettings().Save(file)).Message);
        Assert.Single(Directory.EnumerateFiles(directory));
        Assert.Equal(262145, new FileInfo(file).Length);
    }
}
