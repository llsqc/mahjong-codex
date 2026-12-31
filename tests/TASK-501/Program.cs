using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MahjongCodex.Desktop;
using MahjongCodex.Domain.Validation;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (args is ["--check"]) return Checks.Run();
        var phase = args switch
        {
            [] => Phase.Ready, ["--idle"] => Phase.Idle, ["--running"] => Phase.Running,
            ["--waiting"] => Phase.Waiting, ["--fault"] => Phase.Fault, ["--paused"] => Phase.Paused,
            _ => (Phase?)null
        };
        if (phase == null) return 2;
        app.ShutdownMode = ShutdownMode.OnMainWindowClose;
        return app.Run(new ValidationWindow(new Synthetic(phase.Value)));
    }
}

internal sealed class Synthetic : IControl
{
    private static readonly Target[] Choices =
    [
        new(1, 1, 1, 40, 80, 1600, 900, 168, 2560, 1440),
        new(2, 2, 1, 120, 90, 1280, 720, 120, 1920, 1080)
    ];
    public int Disposals;
    public bool Throw;
    public (ActionId Action, int Target) Last;
    public Status Current { get; private set; }
    public event Action<Status>? Changed;
    public int Subscribers => Changed?.GetInvocationList().Length ?? 0;
    public Synthetic(Phase phase) => Current = Make(phase, 0);

    public void Publish(Status s)
    {
        Current = s;
        Changed?.Invoke(s);
    }

    public void Execute(ActionId action, int selected = 0)
    {
        Last = (action, selected);
        if (Throw) throw new IOException();
        var phase = action switch
        {
            ActionId.Detect => Phase.Ready, ActionId.Start or ActionId.Resume => Phase.Running,
            ActionId.Pause => Phase.Paused, _ => Phase.Stopped
        };
        var next = Make(phase, selected);
        Publish(action == ActionId.Emergency ? next with { Message = "已紧急停止", Events = ["紧急停止 · 已清除预览"] } : next);
    }

    private static readonly Lazy<byte[]> Picture = new(Draw);
    public static Status Make(Phase phase, int selected)
    {
        bool picture = phase is Phase.Running or Phase.Paused;
        var message = phase switch
        {
            Phase.Idle => "请先检测合成目标", Phase.Ready => "选择目标后开始验证",
            Phase.Waiting => "等待可识别的牌桌", Phase.Fault => "画面异常，请重新检测",
            Phase.Paused => "预览已冻结", Phase.Running => "已识别合成牌桌", _ => "本次验证已结束"
        };
        var t = Choices[selected];
        Reading Region(string name, int x, int y, int w, int h, params string[] values) =>
            new(name, new(x*t.Width/800, y*t.Height/450, w*t.Width/800, h*t.Height/450), values, .96);
        return new(phase, true, phase == Phase.Idle ? [] : Choices, phase == Phase.Idle ? -1 : selected,
            message, picture ? 1248 : 0, picture ? 36 : 0, phase == Phase.Fault ? 1 : 0,
            phase == Phase.Running ? 24.5 : 0, picture ? 17 : 0, picture ? Picture.Value : null,
            picture ? [Region("hand",128,356,504,66,"m1","m2","m3","p2","p3","p4","p0","s5","s6","s7","z1","z1","z5"),
                Region("draw",640,356,42,66,"z5"), Region("center",314,155,172,126,"1"),
                Region("river_0",310,284,180,54,"s2","m4","p7","m9","s5","p3")] : [],
            picture ? ["00:51　" + message, "00:48　手牌变化 · 已生成脱敏关键帧", "00:45　东一局 · 开始验证"] :
            ["00:00　" + (phase == Phase.Fault ? "异常 · " : "") + message]);
    }

    private static byte[] Draw()
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            Brush felt = new SolidColorBrush(Color.FromRgb(24,86,72));
            Brush ink = new SolidColorBrush(Color.FromRgb(13,49,43));
            dc.DrawRoundedRectangle(felt, null, new Rect(0,0,800,450), 16,16);
            void Text(string label, Brush color, double size, double x,double y)
            {
                var text = new FormattedText(label, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
                    new Typeface("Microsoft YaHei"), size, color, 1);
                dc.DrawText(text, new Point(x-text.Width/2,y-text.Height/2));
            }
            void Row(int x, int y, int width, params string[] tiles)
            {
                foreach(var tile in tiles)
                {
                    dc.DrawRoundedRectangle(Brushes.FloralWhite, null, new Rect(x,y,width-3,width*1.38),4,4);
                    Text(tile, tile is "白" or "0p" ? Brushes.Firebrick : ink, width*.51,x+(width-3)*.5,y+width*.67);
                    x+=width;
                }
            }
            dc.DrawRoundedRectangle(ink,null,new Rect(314,155,172,126),12,12);
            Text("东一局",Brushes.White,29,400,196);
            Text("合成牌桌",Brushes.Gold,19,400,243);
            Row(128,360,38,"1m","2m","3m","2p","3p","4p","0p","5s","6s","7s","东","东","白");
            Row(640,360,38,"白");
            Row(310,291,30,"2s","4m","7p","9m","5s","3p");
            Row(310,103,30,"9p","1m","2m","西","9s","8s");
            Row(100,197,30,"2p","北","3m","1p","8m","1s");
            Row(520,197,30,"西","北","7m","9p","1s","9s");
            Text("对家",Brushes.White,20,400,58);
            Text("上家",Brushes.White,20,180,156);
            Text("下家",Brushes.White,20,606,156);
        }
        var bitmap = new RenderTargetBitmap(800,450,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
    public void Dispose() => Disposals++;
}
