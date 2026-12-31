namespace MahjongCodex.App;

public partial class App : System.Windows.Application
{
    // TASK-096 will wire the host. Until then no sources or UI are started.
    protected override void OnStartup(System.Windows.StartupEventArgs e) => Shutdown();
}
