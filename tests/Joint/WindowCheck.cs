using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using MahjongCodex.Domain;
using MahjongCodex.Practice;

static class WindowCheck
{
    public static Task Run(string root,string[] rows)
    {
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(() =>
        {
            var dispatcher=Dispatcher.CurrentDispatcher;
            dispatcher.InvokeAsync(async () =>
            {
                try { await Show(root,rows); done.SetResult(); }
                catch(Exception e) { done.SetException(e); }
                finally { dispatcher.InvokeShutdown(); }
            });
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    static async Task Show(string root,string[] rows)
    {
        var path=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"logs","window")).FullName,"inspector.jsonl");
        File.WriteAllText(path,"");
        var window=new Window {Width=960,Height=690,ShowActivated=false,ShowInTaskbar=false};
        var pane=new PracticePane(root,window);
        window.Content=pane;
        window.Show();
        try
        {
            var fake=new Probe();
            Func<IClock,JointAnalysis> factory=c=>new(fake,c);
            var method=typeof(PracticePane).GetMethod("RunAsync",BindingFlags.Instance|BindingFlags.NonPublic)!;
            var monitor=(Task)method.Invoke(window.Content,[null,path,"hanchan",factory])!;
            File.AppendAllLines(path,rows.Take(4));
            for(int i=0;i<180 && !pane.Status.Contains("Akagi 参考 ·");i++) await Task.Delay(20);
            if(fake.Count!=1 || !pane.Status.Contains("Akagi 参考 ·")) throw new Exception(pane.Status);
            var content=(FrameworkElement)window.Content;
            content.UpdateLayout();
            var image=new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth),(int)Math.Ceiling(content.ActualHeight),96,96,PixelFormats.Pbgra32);
            image.Render(content);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using(var file=File.Create(Path.Combine(root,"joint.png"))) encoder.Save(file);
            File.AppendAllLines(path,[rows[4]]);
            await Task.Delay(230);
            if(pane.Status.Contains("Akagi 参考 ·")) throw new Exception("stale");
            window.Close();
            await monitor.WaitAsync(TimeSpan.FromSeconds(4));
        }
        finally { if(window.IsVisible) window.Close(); }
    }
}
