using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MahjongCodex.Desktop.Practice;
using MahjongCodex.Practice;
using MahjongCodex.Replay;
using MahjongCodex.WebStream.Discovery;

static class BoardChecks
{
    static void Need(bool value, string message)
    {
        if (!value) throw new InvalidDataException(message);
    }

    static IEnumerable<T> Children<T>(DependencyObject parent)
    {
        for (int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
        {
            var child = VisualTreeHelper.GetChild(parent,i);
            if (child is T found) yield return found;
            foreach (var item in Children<T>(child)) yield return item;
        }
    }

    public static void Run(string home, JsonElement[] demo)
    {
        var sample = PracticeJournal.Open(home,1)!;
        var one = PracticeFrames.Review(sample,0);
        Need(one.Tiles[one.PlayedIndex] == "5z" && one.SuggestedIndex == one.DrawIndex &&
            one.Tiles[one.DrawIndex] == "1p","review highlight");
        var duplicate = sample with {
            Plays = [new(1,4,"5m",false,"5m",true)],
            Details = [new("normal",0,false,null,50,["0m","5m","5m"],"5m",[])]
        };
        var same = PracticeFrames.Review(duplicate,0);
        Need(same.PlayedIndex == 1 && same.SuggestedIndex == 2 && same.DrawIndex == 2,"same face copies");
        var old = PracticeFrames.Review(duplicate with {Details=null,Rounds=null},0);
        Need(old.Tiles.Length == 0 && old.SuggestedIndex == -1,"legacy");
        int checkedTurns = 0;
        foreach (var item in PracticeJournal.History(home))
        {
            var saved = PracticeJournal.Open(home,item.Slot)!;
            for(int i=0;i<saved.Plays.Length;i++)
            {
                var face = PracticeFrames.Review(saved,i);
                var p = saved.Plays[i];
                Need(face.PlayedIndex >= 0 && face.Tiles[face.PlayedIndex] == p.Played &&
                    (p.Suggested == null ? face.SuggestedIndex == -1 :
                        face.SuggestedIndex >= 0 && face.Tiles[face.SuggestedIndex] == p.Suggested),"all highlighted");
                checkedTurns++;
            }
        }
        Need(checkedTurns == 1654,"review count");
        Exception? failure = null;
        foreach (int width in new[]{914,660})
        {
            var thread = new Thread(() => {
                var dispatcher = Dispatcher.CurrentDispatcher;
                dispatcher.InvokeAsync(async () => {
                    try { await Inspect(home,demo,width); }
                    catch (Exception ex) { failure = ex; }
                    finally { dispatcher.InvokeShutdown(); }
                });
                Dispatcher.Run();
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            if (!thread.Join(TimeSpan.FromSeconds(30))) throw new TimeoutException("WPF");
            if (failure != null) throw new InvalidOperationException("board",failure);
        }
        Console.WriteLine("PASS 1654 graphical turns, duplicate/red, live highlight, saved review, filters, two STA windows");
    }

    static async Task Inspect(string home, JsonElement[] demo, int width)
    {
        var folder = Directory.CreateDirectory(Path.Combine(home,"board"+width)).FullName;
        string logs = Directory.CreateDirectory(Path.Combine(folder,"logs")).FullName;
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(logs,"sample")).FullName,"inspector.jsonl");
        File.WriteAllText(path,"");
        var src = PracticeSource.Discover(logs,default).Single();
        var copy=Directory.CreateDirectory(Path.Combine(folder,"practice-journal-v1")).FullName;
        foreach(var entry in Directory.GetFiles(Path.Combine(home,"practice-journal-v1")))
            File.Copy(entry,Path.Combine(copy,Path.GetFileName(entry)));
        var window = new PracticeWindow(folder) { Width = width, Height = width==660 ? 515 : 630,
            ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            var root = (FrameworkElement)window.Content;
            void Capture(string name)
            {
                root.UpdateLayout();
                var bmp = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
                bmp.Render(root);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using var file = File.Create(Path.Combine(folder,name+".png"));
                enc.Save(file);
            }
            new AkagiSetup(null,logs,true).Save(folder);
            window.Lobby();
            Capture("lobby");
            Need(window.Current == null && Children<ComboBox>(root).Last().SelectedIndex == 0,"metadata only");
            window.History(1);
            Capture("review");
            var choices = Children<ComboBox>(root).ToArray();
            Need(choices.Length==3,"selectors");
            choices[2].SelectedIndex=1;
            Need(window.Status.StartsWith("1 / 1 "),"difference");
            choices[2].SelectedIndex=2;
            Need(window.Status.StartsWith("1 / 57 "),"issues");
            choices[1].SelectedIndex=2;
            Need(window.Status.Contains("东2局"),"hand");
            choices[2].SelectedIndex=1;
            Need(window.Status.Contains("没有结果"),"empty filter");
            choices[0].SelectedIndex=1;
            var next = Children<Button>(root).Single(b=>b.Content?.ToString()=="下一巡");
            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Need(window.Status.StartsWith("2 /"),"step");
            var run = window.MonitorAsync(src,"east_only");
            Need(window.Current != null,"connected");
            int stamp=0;
            void Event(JsonElement e) => File.AppendAllText(path,JsonSerializer.Serialize(
                new {kind="mjai_event",ts_ms=++stamp,@event=e})+"\n");
            if (width == 660) window.WindowState = WindowState.Minimized;
            foreach(var e in demo.Take(3)) Event(e);
            File.AppendAllText(path,JsonSerializer.Serialize(new {kind="bot_reaction",ts_ms=++stamp,
                actor_id=0,trigger=demo[2],action=demo[3]})+"\n");
            for(int j=0;j<100 && window.Current?.Flow.Suggestion == null;j++) await Task.Delay(20);
            var frame=PracticeFrames.Live(window.Current!);
            Need(frame.SuggestedIndex>=0 && frame.Tiles[frame.SuggestedIndex]=="5z","live");
            await Task.Delay(80);
            if (width == 914) Capture("live");
            else
            {
                await Task.Delay(5100);
                window.WindowState = WindowState.Normal;
                await Task.Delay(200);
                Need(PracticeFrames.Live(window.Current!).SuggestedIndex == -1, "expired while hidden");
            }
            foreach(var e in demo.Skip(3)) Event(e);
            await run.WaitAsync(TimeSpan.FromSeconds(10));
            Need(window.Current == null && window.SavedSlot == 21 && window.Rows == demo.Length+1 && window.Responses == 1 && window.Status.Contains("本局第 1 次"),"auto review");
            var record=PracticeJournal.Open(folder,PracticeJournal.History(folder).First().Slot)!;
            Need(width == 914 ? record.Details![0].DisplayMs != null :
                record.Details![0] is { DisplayMs:null, Expired:true }, "visual acknowledgement");
            File.WriteAllText(path,"");
            var interrupted = window.MonitorAsync(PracticeSource.Discover(logs,default).Single(),"east_only");
            window.Close();
            await interrupted.WaitAsync(TimeSpan.FromSeconds(3));
            Need(window.Current == null && !window.IsVisible && PracticeJournal.History(folder).Count==21,"stop");

        }
        finally { if (window.IsVisible) window.Close(); }
    }
}
