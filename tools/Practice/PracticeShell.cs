using System.Windows;
using MahjongCodex.WebStream.Discovery;

namespace MahjongCodex.Practice;

// Compatibility host for older standalone builds only.
public sealed class PracticeWindow : Window
{
    readonly PracticePane pane;
    public PracticeWindow(string home)
    {
        Title="MahjongCodex   ·   练习与复盘";
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        MinWidth=660; MinHeight=515;
        Width=Math.Min(914,SystemParameters.WorkArea.Width);
        Height=Math.Min(630,SystemParameters.WorkArea.Height);
        Content=pane=new(home,this);
    }
    public bool ConsoleRequested => pane.ConsoleRequested;
    public Session? Current => pane.Current;
    public string Status => pane.Status;
    public long? SavedSlot => pane.SavedSlot;
    public long Rows => pane.Rows;
    public long Responses => pane.Responses;
    public void Lobby()=>pane.Lobby();
    public void History(long? slot=null)=>pane.History(slot);
    public Task MonitorAsync(PracticeSource source,string format)=>pane.MonitorAsync(source,format);
    public static bool Open(string home)
    {
        bool menu = false;
        Exception? error = null;
        var ui = new Thread(() => {
            try {
                var window = new PracticeWindow(home);
                window.Lobby();
                window.ShowDialog();
                menu = window.ConsoleRequested;
            } catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start(); ui.Join();
        if (error != null) { Console.Error.WriteLine("图形窗口不可用，已返回文字菜单。"); return true; }
        return menu;
    }

}
