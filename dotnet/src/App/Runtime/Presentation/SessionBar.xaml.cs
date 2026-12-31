using System.Windows.Controls;
using MahjongCodex.App.Runtime.Contracts;

namespace MahjongCodex.App.Runtime.Presentation;

public partial class SessionBar : UserControl
{
    private readonly ISyntheticDiscovery discovery;
    private readonly ISyntheticSession session;
    private readonly SyntheticDisplay display;
    private readonly string root;
    internal event Action<Guid, string, CancellationToken>? Started;
    private CancellationTokenSource? lifetime;
    private Task operation = Task.CompletedTask;
    private bool busy;

    internal SessionBar(string root, ISyntheticDiscovery discovery, ISyntheticSession session, SyntheticDisplay display)
    {
        InitializeComponent();
        (this.root, this.discovery, this.session, this.display) = (root, discovery, session, display);
        Refresh.Click += (_, _) => operation = RunAsync(null);
        Start.Click += (_, _) =>
        {
            if (Choices.SelectedItem is LogCandidate candidate) operation = RunAsync(candidate);
        };
        Stop.Click += async (_, _) => await StopAsync("已停止，请重新选择");
        Float.Click += (_, _) => display.Shortcut((display.Current.Preferences ?? new()).ToggleVisibilityKey);
        Choices.SelectionChanged += (_, _) => UpdateButtons();
        display.Changed += frame =>
        {
            Notice.Text = frame.Session == null || frame.Status == "参考未确认" ? frame.Status :
                frame.Sync switch
                {
                    Domain.SyncStatus.Desynchronized => "失同步，等待可信开局",
                    Domain.SyncStatus.Synchronized => frame.Turn == null ? "已同步 · 等待决策" : "已同步",
                    _ => "等待可信开局"
                };
            if (frame.Session == null && !busy && lifetime != null)
            {
                Choices.ItemsSource = null;
                lifetime.Cancel();
                lifetime.Dispose();
                lifetime = null;
            }
            UpdateButtons();
        };
        display.Clear("请列出并选择合成会话");
    }

    private void UpdateButtons()
    {
        Refresh.IsEnabled = !busy && lifetime == null;
        Format.IsEnabled = Choices.IsEnabled = Refresh.IsEnabled;
        Start.IsEnabled = Choices.IsEnabled && Choices.SelectedItem != null;
        Stop.IsEnabled = lifetime != null;
    }

    private async Task RunAsync(LogCandidate? candidate)
    {
        if (busy || lifetime != null) return;
        busy = true;
        lifetime = new();
        var token = lifetime.Token;
        if (candidate == null) Choices.ItemsSource = null;
        UpdateButtons();
        try
        {
            if (candidate == null)
            {
                var list = await discovery.DiscoverAsync(root, token);
                token.ThrowIfCancellationRequested();
                Choices.ItemsSource = list;
                Choices.SelectedIndex = -1;
                Notice.Text = list.Count == 0 ? "暂无合成会话" : "请选择会话和赛制";
            }
            else
            {
                display.Select();
                var binding = await discovery.BindAsync(candidate.Id, token);
                var format = Format.SelectedIndex == 0 ? "east_only" : "hanchan";
                var table = await session.StartAsync(binding, format, token);
                if (!token.IsCancellationRequested && display.Current.Session == table)
                    Started?.Invoke(candidate.Id, format, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception)
        {
            Choices.ItemsSource = null;
            display.Clear("会话不可用，请重新列出");
            await StopReaderAsync();
        }
        finally
        {
            if (display.Current.Session == null && !token.IsCancellationRequested)
            {
                lifetime.Cancel();
                lifetime.Dispose();
                lifetime = null;
            }
            busy = false;
            UpdateButtons();
        }
    }

    private async Task StopReaderAsync()
    {
        try
        {
            if (session.Current is { } table) await session.StopAsync(table);
        }
        catch (Exception)
        {
            IsEnabled = false;
            Notice.Text = "停止失败，请关闭联调窗口";
        }
    }

    private Task stopping = Task.CompletedTask;
    internal Task StopAsync(string status)
    {
        if (!stopping.IsCompleted) return stopping;
        if (lifetime == null) return Task.CompletedTask;
        return stopping = RetireAsync(status, lifetime);
    }

    private async Task RetireAsync(string status, CancellationTokenSource source)
    {
        busy = true;
        Choices.ItemsSource = null;
        display.Clear(status);
        source.Cancel();
        try
        {
            await operation;
            await StopReaderAsync();
        }
        catch (Exception) { Notice.Text = "停止失败，请关闭联调窗口"; }
        finally
        {
            source.Dispose();
            lifetime = null;
            busy = false;
            UpdateButtons();
        }
    }
}
