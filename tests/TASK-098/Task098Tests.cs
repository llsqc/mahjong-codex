using MahjongCodex.App;
using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.Desktop;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using Xunit;

public class Task098Tests
{
    static readonly string Root = Path.GetFullPath("../../../../../scratch", AppContext.BaseDirectory);
    static string Fresh()
    {
        var d = Directory.CreateDirectory(Path.Combine(Root, "098 配置测试", Guid.NewGuid().ToString("N")));
        return d.FullName;
    }

    [Fact]
    public void MissingDemoCannotFallBackToOriginalProfile()
    {
        var dir = Fresh();
        Assert.Null(StartupPolicy.DemoDirectory(dir));
        File.WriteAllText(Path.Combine(dir, "portable.flag"), "offline-demo-v1");
        Assert.Throws<DirectoryNotFoundException>(() => StartupPolicy.DemoDirectory(dir));
        var data = Directory.CreateDirectory(Path.Combine(dir, "demo-v1"));
        Assert.Equal(data.FullName, StartupPolicy.DemoDirectory(dir));
    }

    [Fact]
    public async Task PreferenceEditorPersistsOnlyPortableCopies()
    {
        var library = await DemoLibrary.LoadAsync(Path.Combine(Root, "demo-v1"), default);
        Assert.Equal(20, library.Length);
        Assert.Equal(140, library.Sum(m => m.Hands.Length));
        Assert.Equal(1498, library.SelectMany(m => m.Hands).Sum(h => h.Turns.Length));
        DemoController Make(string dir)
        {
            var c = new DemoController(library, new MonotonicClock(TimeProvider.System));
            StartupPolicy.ConfigureDemo(c, dir);
            return c;
        }
        var original = Fresh();
        using var legacy = Make(original);
        legacy.SetPreferences(PreferenceRules.Defaults with { PlayStyle = "safe" });
        Assert.False(Directory.Exists(Path.Combine(original, "config")));
        var portable = Fresh();
        File.WriteAllText(Path.Combine(portable, "portable.flag"), "offline-demo-v1");
        var config = Path.Combine(portable, "config", "demo.json");
        using var candidate = Make(portable);
        Assert.True(File.Exists(config));
        var editor = new PreferenceEditor(candidate.Commands);
        editor.Present(candidate.Current);
        editor.Style = "high_value";
        editor.Alpha = .75;
        editor.Layout = BaseLayout.Detailed;
        editor.LayoutKey = "z";
        Assert.True(editor.Save());
        var text = File.ReadAllText(config);
        Assert.DoesNotContain("Akagi", text);
        Assert.DoesNotContain("Source", text);
        Assert.Contains("high_value", text);
        using var reopened = Make(portable);
        var preferences = reopened.Current.Preferences!;
        Assert.Equal(.75, preferences.Opacity);
        Assert.Equal(BaseLayout.Detailed, preferences.Layout);
        Assert.Equal("Z", preferences.ToggleLayoutKey);
        Assert.Equal("high_value", preferences.PlayStyle);
        Assert.False(reopened.Current.Live || reopened.Current.Ready);
        Assert.Null(preferences.Source);
        var copy = Fresh();
        File.WriteAllText(Path.Combine(copy, "portable.flag"), "offline-demo-v1");
        Directory.CreateDirectory(Path.Combine(copy, "config"));
        var second = Path.Combine(copy, "config", "demo.json");
        File.Copy(config, second);
        using var copied = Make(copy);
        Assert.Equal(preferences, copied.Current.Preferences);
        copied.SetPreferences(PreferenceRules.Defaults);
        Assert.Equal(text, File.ReadAllText(config));
        Assert.NotEqual(text, File.ReadAllText(second));
        Assert.Equal("safe", legacy.Current.Preferences!.PlayStyle);
        using var reset = Make(original);
        Assert.Equal(PreferenceRules.Defaults, reset.Current.Preferences);

        foreach (var broken in new[] { "{", "{\"Opacity\":1,\"Opacity\":0.5}", "{\"Secret\":1}",
            text.Replace("0.75", "0.1"), text.Replace("\"Z\"", "\"H\"") })
        {
            File.WriteAllText(second, broken);
            Assert.Throws<SettingsException>(() => StartupPolicy.ConfigureDemo(copied, copy));
            Assert.Throws<SettingsException>(() => copied.SetPreferences(preferences));
            Assert.Equal(broken, File.ReadAllText(second));
            Assert.Equal(PreferenceRules.Defaults, copied.Current.Preferences);
        }
    }
}
