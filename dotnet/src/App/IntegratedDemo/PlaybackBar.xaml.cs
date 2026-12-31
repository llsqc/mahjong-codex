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

    protected override Size MeasureOverride(Size constraint)
    {
        // Measure unconstrained first. A ScrollViewer measured in the remaining space
        // would report only its viewport and hide a clipped turn counter.
        var natural = new Size(double.PositiveInfinity, double.PositiveInfinity);
        Actions.Measure(natural);
        FrameworkElement timeline = controller.InMatch ? Running : Standard;
        timeline.Measure(natural);
        var pixel = 1 / System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        var stack = constraint.Width < Actions.DesiredSize.Width + timeline.DesiredSize.Width + 2 * pixel;
        DockPanel.SetDock(Actions, stack ? Dock.Top : Dock.Right);
        Actions.Margin = stack ? new Thickness(0, 0, 0, 5) : default;
        return base.MeasureOverride(constraint);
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
        finally
        {
            syncing = false;
            InvalidateMeasure();
        }
    }
}
