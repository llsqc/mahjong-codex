using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows;
using MahjongCodex.Practice;

static class LocalCheck
{
    public static Task Run(string home,string engine)
    {
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>
        {
            try
            {
                var type=typeof(Session).Assembly.GetType("MahjongCodex.Practice.PracticeBrowser")!;
                if((string?)type.GetMethod("Worker")!.Invoke(null,[home])!=engine) throw new Exception("worker pin");
                var window=new Window {Width=960,Height=690,ShowActivated=false,ShowInTaskbar=false};
                var pane=new PracticePane(home,window);
                window.Content=pane;
                pane.Lobby();
                window.Show();
                try
                {
                    var content=(FrameworkElement)window.Content;
                    content.UpdateLayout();
                    if(!pane.Status.Contains("独立引擎") || pane.Current!=null) throw new Exception("lobby");
                    var image=new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth),(int)Math.Ceiling(content.ActualHeight),96,96,PixelFormats.Pbgra32);
                    image.Render(content);
                    var encoder=new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(image));
                    using var file=File.Create("scratch/entry28.png");
                    encoder.Save(file);
                }
                finally { window.Close(); }
                Console.WriteLine("PASS pinned worker + WPF entry");
                done.SetResult();
            }
            catch(Exception e) { done.SetException(e); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }
}
