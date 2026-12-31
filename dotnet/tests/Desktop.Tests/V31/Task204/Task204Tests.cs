using System.IO;
using System.Text.Json;
using System.Windows.Input;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Desktop.Tests.V31.Task204;

public sealed class Task204Tests : IDisposable
{
    private static readonly DisplayPreferences Example = new(TableSourceKind.AkagiLog, "hanchan",
        "smart", "safe", 3500, BaseLayout.Detailed, .75, "A", "B", "C");
    private readonly string file;

    public Task204Tests()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "tasks", "TASK-204.md")))
            root = root.Parent;
        var dir = Directory.CreateDirectory(Path.Combine(root!.FullName, "scratch", "204-" + Guid.NewGuid()));
        file = Path.Combine(dir.FullName, "synthetic.json");
    }

    public void Dispose()
    {
        File.Delete(file);
        Directory.Delete(Path.GetDirectoryName(file)!);
    }

    [Fact]
    public void DefaultShapeAndLegacyUpgrade()
    {
        var missing = DesktopSettings.Load(file);
        Assert.Equal(PreferenceRules.Defaults, missing.ToPreferences());
        missing.Save(file);
        ParityAssert.Equal("204.v1", JsonElement.Parse(
            """{"schema_version":1,"akagi_path":null,"decision_mode":"deep","timeout_ms":5000,"play_style":"balanced"}"""),
            JsonElement.Parse(File.ReadAllBytes(file)));
        const string old = """{"schema_version":1,"akagi_path":"synthetic.exe","timeout_ms":1,"play_style":"other"}""";
        File.WriteAllText(file, old);
        var loaded = DesktopSettings.Load(file);
        Assert.Equal(PreferenceRules.Defaults with { TimeoutMs = 1 }, loaded.ToPreferences());
        Assert.Equal(old, File.ReadAllText(file));
        Assert.Throws<SettingsException>(() => new SettingsViewModel(loaded).Confirm());
        DesktopSettings.SavePreferences(file, Example);
        var upgraded = DesktopSettings.Load(file);
        Assert.Equal("synthetic.exe", upgraded.AkagiPath);
        Assert.Equal(Example, upgraded.ToPreferences());
        Assert.Equal(Example with { PlayStyle = "balanced", DecisionMode = "deep" }, upgraded.Effective().ToPreferences());
        var legacy = new SettingsViewModel(upgraded) { SourceIndex = 0, FormatIndex = 0 };
        Assert.Equal(Example with { Source = TableSourceKind.SteamVision, MatchFormat = "east_only" },
            legacy.Confirm().Preferences.ToPreferences());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"schema_version":1,"schema_version":1}""")]
    [InlineData("""{"schema_version":2}""")]
    [InlineData("""{"schema_version":22}""")]
    [InlineData("""{"schema_version":1,"akagi_path":"//bad/file"}""")]
    [InlineData("""{"schema_version":1,"unexpected":true}""")]
    public void InvalidFileSurvivesSave(string original)
    {
        File.WriteAllText(file, original);
        Assert.Throws<SettingsException>(() => DesktopSettings.SavePreferences(file, Example));
        Assert.Equal(original, File.ReadAllText(file));
    }

    [Fact]
    public void DamagedExtendedKeysAndFailedWriteKeepOldBytes()
    {
        DesktopSettings.SavePreferences(file, Example);
        var original = File.ReadAllText(file);
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.Equal("write_failed", Assert.Throws<SettingsException>(() =>
                DesktopSettings.SavePreferences(file, Example with { TimeoutMs = 1 })).Message);
        Assert.Equal(original, File.ReadAllText(file));
        InvalidFileSurvivesSave(original.Replace("\"B\"", "\"a\""));
    }

    private sealed class Command(System.Action<object?> run) : ICommand
    {
        public bool Enabled = true;
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => Enabled;
        public void Execute(object? parameter) => run(parameter);
    }

    [Fact]
    public void DraftPreviewCancelAndExplicitSave()
    {
        List<object?> calls = [];
        var command = new Command(calls.Add);
        var editor = new PreferenceEditor(new(ToggleLayout: command, ConfirmTarget: command, SavePreferences: command));
        var snapshot = new DisplaySnapshot { Preferences = Example };
        editor.Present(snapshot);
        Assert.True(editor.Detailed);
        editor.Reset();
        Assert.False(editor.Detailed);
        Assert.False(editor.Save());
        Assert.Equal("Source", editor.FirstError);
        Assert.Contains("赛制", editor.Message);
        editor.Cancel();
        Assert.Equal(.75, editor.Alpha);
        editor.LayoutKey = "b";
        Assert.False(editor.Save());
        Assert.Contains("重复", editor.Message);
        editor.LayoutKey = "v";
        editor.HideKey = "esc";
        editor.Alpha = .5;
        editor.Budget = "1";
        editor.Present(snapshot.Revoke());
        Assert.Empty(calls);
        Assert.True(editor.Save());
        Assert.Equal(Example with { TimeoutMs = 1, ToggleLayoutKey = "V", HideKey = "Esc", Opacity = .5 },
            Assert.Single(calls));
        editor.Reset();
        editor.Cancel();
        Assert.Equal("1", editor.Budget);
        editor.Present(new());
        Assert.Null(editor.Source);
        Assert.Equal("5000", editor.Budget);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("5001")]
    [InlineData("+1")]
    [InlineData(" 1")]
    [InlineData("１")]
    [InlineData("")]
    public void InvalidBudget(string text)
    {
        var editor = new PreferenceEditor(new(SavePreferences: new Command(_ => Assert.Fail())));
        editor.Present(new() { Preferences = Example });
        editor.Budget = text;
        Assert.False(editor.Save());
        Assert.Equal("Budget", editor.FirstError);
        Assert.Equal(text, editor.Budget);
    }

    [Fact]
    public void RejectInvalidProjection()
    {
        foreach (var bad in new[] { Example with { Source = (TableSourceKind)8 }, Example with { MatchFormat = null },
            Example with { DecisionMode = "?" }, Example with { PlayStyle = "?" }, Example with { Layout = (BaseLayout)9 },
            Example with { Opacity = double.NaN }, Example with { Opacity = .49 }, Example with { Opacity = 1.01 },
            Example with { HideKey = "" }, Example with { ToggleLayoutKey = "Ctrl+A" },
            Example with { ToggleVisibilityKey = "Esc", HideKey = "ESC" } })
            Assert.Throws<SettingsException>(() => PreferenceRules.Validate(bad));
    }

    [Fact]
    public void FailedCommandPreservesDraft()
    {
        var command = new Command(_ => throw new SettingsException("write_failed")) { Enabled = false };
        foreach (var editor in new[] { new PreferenceEditor(new()), new PreferenceEditor(new(SavePreferences: command)) })
        {
            editor.Present(new() { Preferences = Example });
            editor.Budget = "5000";
            Assert.False(editor.Save());
            command.Enabled = editor.HasSave;
            Assert.False(editor.Save());
            Assert.Equal("5000", editor.Budget);
            editor.Cancel();
            Assert.Equal("3500", editor.Budget);
        }
    }

    private sealed class Lease(System.Action release) : IDisposable
    {
        public void Dispose() => release();
    }

    private sealed class Registrar : IHotkeyRegistrar
    {
        public Dictionary<string, System.Action> Callbacks = [];
        public List<string> Released = [];
        public string? Busy;
        public string? FailRelease;
        public IDisposable? Register(string key, System.Action invoke)
        {
            if (key == Busy) return null;
            Callbacks.Add(key, invoke);
            return new Lease(() =>
            {
                Released.Add(key);
                if (FailRelease == key) throw new InvalidOperationException();
            });
        }
    }

    [Fact]
    public void RegistrationRespectsValidityAndDisposal()
    {
        var registrar = new Registrar();
        var current = true;
        List<string> calls = [];
        var hide = new Command(_ => calls.Add("hide"));
        var commands = new DisplayCommands(ToggleLayout: new Command(_ => calls.Add("layout")),
            ToggleVisibility: new Command(_ => calls.Add("visibility")), Hide: hide);
        using var scope = new PreferenceHotkeys(registrar, new(), commands, () => current);
        registrar.Callbacks["V"]();
        registrar.Callbacks["H"]();
        registrar.Callbacks["Esc"]();
        hide.Enabled = false;
        registrar.Callbacks["Esc"]();
        current = false;
        registrar.Callbacks["V"]();
        scope.Dispose();
        current = true;
        registrar.Callbacks["H"]();
        scope.Dispose();
        Assert.Equal(["layout", "visibility", "hide"], calls);
        Assert.Equal(["V", "H", "Esc"], registrar.Released);
    }

    [Fact]
    public void ReleaseFailureStillInvalidatesAllKeys()
    {
        var registrar = new Registrar { FailRelease = "A" };
        var cmd = new Command(_ => Assert.Fail());
        var scope = new PreferenceHotkeys(registrar, Example,
            new(ToggleLayout: cmd, ToggleVisibility: cmd, Hide: cmd), () => true);
        Assert.Throws<AggregateException>(scope.Dispose);
        Assert.Equal(["A", "B", "C"], registrar.Released);
        foreach (var invoke in registrar.Callbacks.Values) invoke();
    }

    [Fact]
    public void ConflictReleasesPartialRegistration()
    {
        var registrar = new Registrar { Busy = "B" };
        var cmd = new Command(_ => Assert.Fail());
        var commands = new DisplayCommands(ToggleLayout: cmd, ToggleVisibility: cmd);
        Assert.Throws<SettingsException>(() => new PreferenceHotkeys(registrar,
            Example with { HideKey = "a" }, commands, () => true));
        Assert.Empty(registrar.Callbacks);
        Assert.Throws<SettingsException>(() => new PreferenceHotkeys(registrar, Example, commands, () => true));
        registrar.Callbacks["A"]();
        Assert.Equal(["A"], registrar.Released);
    }
}
