using System.Windows;
using System.Windows.Controls;

namespace MahjongCodex.App.IntegratedDemo;

public partial class PlaybackBar : UserControl
{
    private readonly DemoController controller;
    private bool syncing;
    private int displayed = -1;

    public PlaybackBar(DemoController controller)
    {
        this.controller = controller;
        InitializeComponent();
        SizeChanged += (_, _) =>
        {
            DockPanel.SetDock(Actions, ActualWidth < 900 ? Dock.Top : Dock.Right);
            Actions.Margin = ActualWidth < 900 ? new Thickness(0, 0, 0, 5) : default;
        };
        Matches.ItemsSource = controller.Player.MatchLabels;
        Matches.SelectionChanged += (_, _) => { if (!syncing) controller.SelectMatch(Matches.SelectedIndex); };
        Hands.SelectionChanged += (_, _) => { if (!syncing) controller.SelectHand(Hands.SelectedIndex); };
        Progress.ValueChanged += (_, _) => { if (!syncing) controller.Seek((int)Math.Round(Progress.Value)); };
        Previous.Click += (_, _) => controller.Seek(controller.Player.TurnIndex - 1);
        Next.Click += (_, _) => controller.Seek(controller.Player.TurnIndex + 1);
        foreach (var button in new[] { Start, Recent, Review, Pause, Stop, Play })
            button.Command = controller.Commands.DemoCommand;
        Play.CommandParameter = "play";
        Loaded += (_, _) =>
        {
            controller.ReviewRequested += ShowReview;
            controller.Changed += Sync;
            Sync(this, EventArgs.Empty);
        };
        Unloaded += (_, _) =>
        {
            controller.Changed -= Sync;
            controller.ReviewRequested -= ShowReview;
        };
    }

    private void ShowReview(object? sender, EventArgs e)
    {
        if (Window.GetWindow(this)?.FindName("Surface") is TabControl tabs)
            tabs.SelectedIndex = 1;
    }

    private void Sync(object? sender, EventArgs e)
    {
        var player = controller.Player;
        syncing = true;
        try
        {
            var active = controller.InMatch;
            Standard.Visibility = Start.Visibility = Recent.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
            Running.Visibility = Pause.Visibility = Stop.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            Review.Visibility = controller.CanReview ? Visibility.Visible : Visibility.Collapsed;
            Notice.Text = controller.MatchNotice;
            Notice.Visibility = Notice.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (active)
            {
                var playing = controller.Current.Demo?.Playing == true;
                Pause.Content = playing ? "暂停" : "继续";
                Running.Text = $"{(playing ? "整场播放" : "整场暂停")}　{controller.Current.Demo?.MatchTitle}　{player.Hand.Label} · 第 {player.TurnIndex + 1} 巡";
                Hands.IsDropDownOpen = Matches.IsDropDownOpen = false;
                return;
            }
            if (displayed != player.MatchIndex)
            {
                Matches.SelectedIndex = displayed = player.MatchIndex;
                Hands.ItemsSource = player.HandLabels;
            }
            Hands.SelectedIndex = player.HandIndex;
            Progress.Maximum = player.Last;
            Progress.Value = player.TurnIndex;
            Count.Text = $"第 {player.TurnIndex + 1} / {player.Last + 1} 巡";
            Previous.IsEnabled = player.CanBack;
            Next.IsEnabled = player.CanForward;
            Progress.IsEnabled = Play.IsEnabled = player.CanPlay;
            Play.Content = player.PlayLabel;
        }
        finally { syncing = false; }
    }
}
