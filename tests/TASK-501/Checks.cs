using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MahjongCodex.Desktop;
using MahjongCodex.Domain.Validation;

internal static class Checks
{
    public static int Run()
    {
        int count = 0;
        void Check(bool condition, string item)
        {
            if (!condition) throw new InvalidOperationException(item);
            count++;
        }
        var fake = new Synthetic(Phase.Idle);
        var window = new ValidationWindow(fake) { ShowActivated = false };
        T Get<T>(string name) where T : class => (T)window.FindName(name);
        Button ButtonAt(string name) => Get<Button>(name);
        void Click(string name)
        {
            var b = ButtonAt(name);
            Check(b.IsEnabled, name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void Pump() => window.Dispatcher.Invoke(() => {}, DispatcherPriority.ApplicationIdle);
        void Background(Status status)
        {
            Task.Run(() => fake.Publish(status)).Wait();
            Pump();
        }
        var preview = Get<Image>("Preview");
        var regions = Get<ComboBox>("Regions");
        var targets = Get<ComboBox>("Targets");
        window.Show();
        Pump();
        Check(!ButtonAt("Start").IsEnabled && targets.IsEnabled == false, "no target");
        Click("Detect");
        Check(fake.Last.Action == ActionId.Detect && targets.Items.Count == 2, "detect");
        targets.SelectedIndex = 1;
        Pump();
        Check(Get<TextBlock>("EnvironmentText").Text.Contains("120 DPI"), "target settings");
        Click("Start");
        Check(fake.Last == (ActionId.Start,1) && !targets.IsEnabled, "selected index");
        Check(preview.Source is BitmapSource { PixelWidth:800 } && regions.Items.Count==5, "safe png");
        regions.SelectedIndex=1;
        Check(preview.Source is CroppedBitmap { PixelWidth:505, PixelHeight:67 }, "physical crop");
        foreach(var (width,height) in new[]{ (660,540), (960,720), (1120,760), (1440,900) })
        {
            window.Width=width;
            window.Height=height;
            Pump();
            var grid=(Grid)window.Content;
            foreach(var name in new[]{"Start","Pause","Resume","Stop","Emergency","Regions","Events","Preview","Targets"})
            {
                var e=Get<FrameworkElement>(name);
                var p=e.TranslatePoint(new Point(0,0),grid);
                Check(e.ActualHeight>0 && p.X>=-1 && p.Y>=-1 && p.X+e.ActualWidth <= grid.ActualWidth+1 &&
                    p.Y+e.ActualHeight <= grid.ActualHeight+1,name+" layout "+width);
            }
        }
        Click("Pause");
        Check(fake.Last==(ActionId.Pause,1) && regions.SelectedIndex==1, "paused");
        Click("Resume");
        Check(fake.Last==(ActionId.Resume,1), "resume");
        Click("Stop");
        Check(preview.Source==null && fake.Last==(ActionId.Stop,1),"stop");
        var good=Synthetic.Make(Phase.Running,1);
        Background(good);
        Check(preview.Source!=null && Get<TextBlock>("Frames").Text=="1248","background");
        Background(good with { PreviewPng = [1,2,3] });
        Check(preview.Source==null, "reject malformed png");
        Background(good with { Readings = [new("hand",new(int.MaxValue,0,20,20),[],1)] });
        regions.SelectedIndex=1;
        Check(preview.Source==null,"reject bad region");
        Background(good with { Offline=false });
        Check(Get<TextBlock>("SourceText").Text.Contains("授权"), "authorized label, fake only");
        Background(Synthetic.Make(Phase.Waiting,1));
        Check(preview.Source==null && ButtonAt("Stop").IsEnabled,"waiting");
        Background(Synthetic.Make(Phase.Fault,1));
        Check(preview.Source==null && Get<TextBlock>("Faults").Text=="1","fault");
        Task.Run(()=>fake.Publish(good)).Wait();
        Click("Emergency");
        Pump();
        Check(fake.Last.Action==ActionId.Emergency && preview.Source==null, "stale frame");
        Click("Start");
        Task.Run(()=>fake.Publish(good)).Wait();
        fake.Throw=true;
        Click("Pause");
        Pump();
        Check(preview.Source==null && ButtonAt("Emergency").IsEnabled, "throw");
        fake.Throw=false;
        Click("Emergency");
        Check(Get<TextBlock>("PhaseText").Text=="已停止", "recovery");
        Task.Run(()=>fake.Publish(good)).Wait();
        window.Close();
        Pump();
        Check(fake.Subscribers==0 && fake.Disposals==1 && preview.Source==null, "close");
        Console.WriteLine($"PASS {count} checks, 4 sizes, synthetic only");
        return 0;
    }
}
