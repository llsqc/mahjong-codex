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
        Play.Command = controller.Commands.DemoCommand;
        Play.CommandParameter = "play";
        Loaded += (_, _) =>
        {
            controller.Changed += Sync;
            Sync(this, EventArgs.Empty);
        };
        Unloaded += (_, _) => controller.Changed -= Sync;
    }

    private void Sync(object? sender, EventArgs e)
    {
        var player = controller.Player;
        syncing = true;
        try
        {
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
