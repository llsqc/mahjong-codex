using System.IO;
using System.Windows.Input;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.Desktop.Tests.Restore.Task213;

public sealed class Task213Tests
{
    private sealed class Command(Action<object?> run) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => run(parameter);
    }

    private static DisplaySnapshot Demo(DisplayPreferences? preferences = null) => new()
    {
        Demo = new("合成", "东一局", 1, null, null, false, "self"),
        Preferences = preferences
    };

    [Fact]
    public void DemoAppliesWithoutChoosingOrConfirmingRealSource()
    {
        List<object?> calls = [];
        var editor = new PreferenceEditor(new(ConfirmTarget: new Command(_ => Assert.Fail()),
            SavePreferences: new Command(calls.Add)));
        Assert.False(editor.CanApply);
        editor.Present(Demo());
        Assert.True(editor.CanApply);
        Assert.Equal(["1", "2", "3", "4", "5"], editor.Budgets.Select(item => item.Value));
        Assert.False(editor.Detailed);
        editor.LayoutIndex = 1;
        editor.Style = "high_value";
        editor.Budget = "2000";
        editor.Alpha = .63;
        editor.LayoutKey = "x";
        editor.Present(Demo() with { Sequence = 3 });
        Assert.True(editor.IsDirty);
        Assert.Empty(calls);
        Assert.True(editor.Save());
        Assert.Equal(PreferenceRules.Defaults with { Layout = BaseLayout.Detailed, PlayStyle = "high_value",
            TimeoutMs = 2000, Opacity = .63, ToggleLayoutKey = "X" }, Assert.Single(calls));
        Assert.False(editor.IsDirty);
        Assert.Contains("已应用", editor.Message);
        editor.Reset();
        editor.Cancel();
        Assert.True(editor.Detailed);
        Assert.Equal("X", editor.LayoutKey);
    }

    [Fact]
    public void LeavingDemoDiscardsDraftAndRestoresRequiredValidation()
    {
        var editor = new PreferenceEditor(new(SavePreferences: new Command(_ => Assert.Fail())));
        editor.Present(Demo());
        editor.Alpha = .5;
        editor.Present(new());
        Assert.False(editor.CanApply);
        Assert.False(editor.IsDirty);
        Assert.False(editor.Save());
        Assert.Equal("Source", editor.FirstError);
        Assert.Throws<SettingsException>(() => PreferenceRules.Validate(PreferenceRules.Defaults));
    }

    [Fact]
    public void DemoResetLeavesHiddenConfigurationAlone()
    {
        var saved = new DisplayPreferences(TableSourceKind.AkagiLog, "hanchan", "smart", "safe",
            3100, BaseLayout.Detailed, .6, "A", "B", "C");
        List<object?> calls = [];
        var editor = new PreferenceEditor(new(SavePreferences: new Command(calls.Add)));
        editor.Present(Demo(saved));
        editor.Reset();
        Assert.True(editor.Save());
        Assert.Equal(PreferenceRules.Defaults with
        {
            Source = saved.Source, MatchFormat = "hanchan", DecisionMode = "smart"
        }, Assert.Single(calls));
    }

    [Theory]
    [InlineData("h", .8, "VisibilityKey")]
    [InlineData("Ctrl+A", .8, "LayoutKey")]
    [InlineData("V", .49, "Alpha")]
    [InlineData("V", 1.01, "Alpha")]
    public void InvalidDemoDraftDoesNotInvokeSave(string key, double alpha, string field)
    {
        var editor = new PreferenceEditor(new(SavePreferences: new Command(_ => Assert.Fail())));
        editor.Present(Demo());
        editor.Alpha = alpha;
        editor.LayoutKey = key;
        Assert.False(editor.Save());
        Assert.True(editor.SaveFailed);
        Assert.Equal(field, editor.FirstError);
        editor.Cancel();
        Assert.False(editor.HasMessage);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void HostFailureKeepsDraftForRetry()
    {
        var editor = new PreferenceEditor(new(SavePreferences: new Command(_ => throw new SettingsException("key_conflict"))));
        editor.Present(Demo());
        editor.VisibilityKey = "B";
        Assert.False(editor.Save());
        Assert.Contains("占用", editor.Message);
        Assert.Equal("B", editor.VisibilityKey);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public void OldMillisecondsAndExtendedSettingsSurviveRoundTrip()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "tasks", "TASK-213.md")))
            root = root.Parent;
        var path = Path.Combine(root!.FullName, "scratch", $"213-{Guid.NewGuid()}.json");
        try
        {
            new DesktopSettings(timeoutMs: 3501).Save(path);
            var baseline = DesktopSettings.Load(path);
            Assert.Equal(1, baseline.SchemaVersion);
            var p = baseline.ToPreferences() with { Source = TableSourceKind.SteamVision, MatchFormat = "east_only",
                Layout = BaseLayout.Detailed, Opacity = .75, HideKey = "Z" };
            DesktopSettings.SavePreferences(path, p);
            var extended = DesktopSettings.Load(path);
            Assert.Equal(2, extended.SchemaVersion);
            Assert.Equal(p, extended.ToPreferences());
            var editor = new PreferenceEditor(new(SavePreferences: new Command(value => Assert.Equal(p, value))));
            editor.Present(Demo(extended.ToPreferences()));
            Assert.Contains(KeyValuePair.Create("3501", "3.501"), editor.Budgets);
            editor.Budget = "1000";
            editor.Cancel();
            Assert.True(editor.Save());
        }
        finally { File.Delete(path); }
    }
}
