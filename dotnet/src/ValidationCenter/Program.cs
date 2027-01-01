using System.IO;
using System.Windows;
using MahjongCodex.Desktop;
using MahjongCodex.Domain.Validation;
using MahjongCodex.Replay;
using MahjongCodex.Vision;

namespace MahjongCodex.ValidationCenter;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // An explicit fresh, local launch plus confirmation are required before discovery.
        var stamp = Environment.GetEnvironmentVariable("MAHJONG_VALIDATION_READY");
        Environment.SetEnvironmentVariable("MAHJONG_VALIDATION_READY", null);
        bool live = args is ["--steam"];
        if (live && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MAHJONG_VALIDATION_TITLE"))) return 2;
        if (!CanLaunch(args, stamp, DateTimeOffset.UtcNow.ToUnixTimeSeconds())) return 2;
        using var single = new Mutex(true, @"Local\MahjongCodex.ValidationCenter", out bool unique);
        if (!unique) return 3;
        if (live && MessageBox.Show("仅限本次已确认的 Steam 四人练习桌。确认后可查找候选窗口，选择并点击开始才会取帧。关闭后授权失效。",
            "确认本次练习桌已就绪", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return 4;

        bool retain = live && MessageBox.Show(
            "本次是否额外保存手牌内部的 24×32 五色牌面样本？只保存在本机会话目录，最多 128 张，用于离线标注。选“否”仍可按原方式校准。",
            "本次可选采样", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        var app = new Application();
        string root = Path.Combine(AppContext.BaseDirectory, "sessions", live ? "steam" : "synthetic");
        using var control = new Coordinator(!live, live ? new WindowFeed() : new DemoFeed(),
            live ? new HandLocator() : new TableAnalyser(), () => new ValidationJournal(root), retain);
        var window = new ValidationWindow(control);
        // Discover before showing our own window, which may cover the game on a single monitor.
        control.Execute(ActionId.Detect);
        window.Closing += (_, _) => control.Dispose();
        return app.Run(window);
    }

    internal static bool CanLaunch(string[] args, string? stamp, long now) =>
        args.Length == 0 || args is ["--steam"] && long.TryParse(stamp, out long ready)
            && ready >= now - 90 && ready <= now;
}

internal sealed class DemoFeed : IFeed
{
    private int step;
    private static readonly Pixels Opening = TableAnalyser.Fixture(0);
    private static readonly Target Demo = new(1, 1, 1, 0, 0, Opening.Width, Opening.Height, 96, Opening.Width, Opening.Height);
    public Target[] Find() => [Demo];
    public void Reset() => step = 0;
    public Pixels? Grab(Target target, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return target == Demo ? TableAnalyser.Fixture(Math.Min(60, step++)) : null;
    }
}
