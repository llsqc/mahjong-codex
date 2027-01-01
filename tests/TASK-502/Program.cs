using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MahjongCodex.Desktop.Practice;

static class Program
{
    private static readonly BoardFrame Review = new(true,"建议不同","东 2 局 · 1 本场","25,000 点",
        ["1m","2m","3m","0m","1p","3p","0p","7p","1s","0s","7s","1z","7z","6s"],
        13,13,2,"手切 3万","实际 摸切 6索    ·    建议不同",["2s","9p","6z","7m","3z"]);
    private static readonly BoardFrame[] Cases =
    [
        Review,
        Review with { Review=false, Status="已匹配", PlayedIndex=-1, SuggestedIndex=13, Action="摸切 6索", Detail="已匹配当前巡目", Dora=["8m"] },
        Review with { Status="建议一致", SuggestedIndex=13, Action="摸切 6索", Detail="实际 摸切 6索    ·    建议一致" },
        Review with { Status="暂无参考", SuggestedIndex=-1, Action="无参考建议", Detail="实际 摸切 6索" },
        Review with { Review=false, Status="建议过期", SuggestedIndex=-1, PlayedIndex=-1, Action="等待匹配", Detail="已撤销上一巡建议" },
        new(false,"等待匹配","","",[],-1,-1,-1,"等待匹配","收到手牌后将在此显示",[]),
        Review with { Status="历史恢复", Tiles=["1m","2m","3m","4m","5m","0m","6m","7m","8m","9m","1z","2z","3z","4z"], PlayedIndex=-1,SuggestedIndex=-1,Action="已恢复历史",Detail="万子与风牌" },
        Review with { Tiles=["1p","2p","3p","4p","5p","0p","6p","7p","8p","9p","5z","6z","7z","5z"],PlayedIndex=4,SuggestedIndex=5,Action="手切 赤5筒",Detail="实际 手切 5筒    ·    建议不同" },
        Review with { Tiles=["1s","2s","3s","4s","5s","0s","6s","7s","8s","9s"],DrawIndex=-1,PlayedIndex=0,SuggestedIndex=9,Action="手切 9索",Detail="实际 手切 1索    ·    建议不同" },
        new(false,"等待响应","南 4 局 · 4 本场","103,500 点",["2m","2m","4s","5s"],-1,-1,-1,"碰","副露练习",["2p","0s"]),
    ];
    private static readonly (int width,int height)[] Sizes=[(620,266),(840,360),(1100,472)];

    private static int Reopen()
    {
        // First use of all static resources happens on a thread that exits before the second window.
        for(int i=0;i<2;i++)
        {
            Exception? error=null;
            var thread=new Thread(()=>
            {
                try
                {
                    var board=new PracticeBoard();
                    var window=new Window{Width=880,Height=410,Content=board,ShowActivated=false,
                        ShowInTaskbar=false,Title="TASK-502 合成重开测试"};
                    board.Present(Review);
                    window.Show();
                    window.UpdateLayout();
                    foreach(var f in Cases)
                    {
                        board.Present(f);
                        window.UpdateLayout();
                        var image=new RenderTargetBitmap(880,410,96,96,PixelFormats.Pbgra32);
                        image.Render(board);
                        var p=new int[880*410];
                        image.CopyPixels(p,880*4,0);
                        if(!p.Any(c=>(c>>>24)==255))throw new InvalidOperationException("empty board");
                    }
                    window.Close();
                }
                catch(Exception ex){error=ex;}
                finally{Dispatcher.CurrentDispatcher.InvokeShutdown();}
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();thread.Join();
            if(error!=null)throw error;
        }
        Console.WriteLine("PASS 2 sequential STA windows, 10 frames each");
        return 0;
    }
    [STAThread] static int Main(string[] args)
    {
        if (args is ["--reopen"]) return Reopen();
        if (args is ["--check"]) return Check();
        if (args is ["--render",var directory])
        {
            Directory.CreateDirectory(directory);
            var board = new PracticeBoard();
            foreach(var (w,h) in Sizes)
            for(int i=0;i<Cases.Length;i++)
            {
                var image=Render(board,Cases[i],w,h);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using var output=File.Create(Path.Combine(directory,$"board-{w}-{i}.png"));
                png.Save(output);
            }
            return 0;
        }
        if (args.Length!=0) return 2;
        var app=new Application();
        var surface=new PracticeBoard{Width=840,Height=360};
        var window=new Window{Content=surface,SizeToContent=SizeToContent.WidthAndHeight,ResizeMode=ResizeMode.CanMinimize,
            WindowStartupLocation=WindowStartupLocation.CenterScreen};
        int current=0, size=1;
        void Show()
        {
            var (w,h)=Sizes[size];
            surface.Width=w;
            surface.Height=h;
            surface.Present(Cases[current]);
            window.Title=$"合成预览 · {current}  /  {w} × {h}    左右切换场景    上下切换尺寸";
        }
        window.KeyDown+=(_,e)=>
        {
            switch(e.Key)
            {
                case Key.Left: current=(current+Cases.Length-1)%Cases.Length;break;
                case Key.Right: current=(current+1)%Cases.Length;break;
                case Key.Up: size=(size+1)%Sizes.Length;break;
                case Key.Down: size=(size+Sizes.Length-1)%Sizes.Length;break;
                default:return;
            }
            Show();
        };
        Show();
        return app.Run(window);
    }

    private static RenderTargetBitmap Render(PracticeBoard board,BoardFrame frame,int w,int h)
    {
        board.Present(frame);
        board.Measure(new Size(w,h));
        board.Arrange(new Rect(0,0,w,h));
        board.UpdateLayout();
        var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        image.Render(board);
        return image;
    }

    private static int[] Pixels(PracticeBoard board,BoardFrame f,int w=840,int h=360)
    {
        var pixels=new int[w*h];
        Render(board,f,w,h).CopyPixels(pixels,w*4,0);
        return pixels;
    }

    private static int Check()
    {
        int count=0;
        void Expect(bool condition,string name)
        {
            if(!condition) throw new InvalidOperationException(name);
            count++;
        }
        var board=new PracticeBoard();
        foreach(var (w,h) in Sizes)
        foreach(var f in Cases)
        {
            var p=Pixels(board,f,w,h);
            // WPF Pbgra32 antialiasing can round opaque coverage from 255 to 254.
            Expect(p.All(c=>(c>>>24)>=254),"opaque within rounding tolerance");
            int Count(int rgb)=>p.Skip(w*h/2).Count(c=>(c&0xffffff)==rgb);
            Expect((Count(0xffcf66)>25)==(f.SuggestedIndex>=0),"gold");
            Expect((Count(0xff8d7c)>25)==(f.PlayedIndex>=0),"coral");
            Expect(p.SequenceEqual(Pixels(new PracticeBoard(),f,w,h)),"no stale pixels");
        }
        var all=Cases.SelectMany(f=>f.Tiles).Distinct().ToArray();
        Expect(all.Length==37,"37 faces");
        var faces=all.Select(code=>Pixels(board,Review with {Tiles=[code],SuggestedIndex=-1,PlayedIndex=-1,DrawIndex=-1})
            .Skip(235*840).Take(71*840).ToArray()).ToList();
        Expect(faces.All(x=>faces.Count(y=>x.SequenceEqual(y))==1),"unique faces");
        Expect(!Pixels(board,Review).SequenceEqual(Pixels(board,Review with {DrawIndex=-1})),"draw gap");
        var invalid=Review with {PlayedIndex=99,SuggestedIndex=-2,DrawIndex=-1};
        Expect(Pixels(board,invalid).SequenceEqual(Pixels(board,invalid with {PlayedIndex=-1,SuggestedIndex=-1})),"indices");
        var expected=Pixels(board,Review);
        for(int i=0;i<2;i++)
        {
            Exception? error=null;
            var thread=new Thread(()=>
            {
                try { Expect(expected.SequenceEqual(Pixels(new PracticeBoard(), Review)),"repeat STA"); }
                catch(Exception ex) {error=ex;}
                finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();thread.Join();
            if(error!=null)throw error;
        }
        Console.WriteLine($"PASS {count} checks, 37 faces, 10 frames, 3 sizes, 2 STA reopens");
        return 0;
    }
}
