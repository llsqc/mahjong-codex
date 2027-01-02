using System.Windows;
using System.Windows.Controls;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

namespace MahjongCodex.App.Unified;

public sealed partial class ClientPages
{
    static TextBox Output()=>new()
    {
        IsReadOnly=true, TextWrapping=TextWrapping.Wrap, Padding=new Thickness(14), Height=328,
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto, FontSize=15, BorderThickness=new Thickness(0),
        Background=System.Windows.Media.Brushes.WhiteSmoke
    };

    Border Recovery()
    {
        var kind=Choices(145,"未完成检查点","离线重建","完整练习明细");
        var select=Choices(340);
        var result=Output();
        var status=Label("");
        var format=Choices(135,"四人东风","四人半庄");
        var number=Field("1",65);
        var items=new List<(long Slot,Func<PracticeGame?> Read)>();
        void Reload()
        {
            result.Clear();
            items.Clear();
            select.Items.Clear();
            Try(status,()=>{
                if(kind.SelectedIndex==0)
                {
                    foreach(var id in PracticeJournal.Checkpoints(home))
                    {
                        if(PracticeJournal.OpenCheckpoint(home,id) is not { } game)continue;
                        select.Items.Add($"{id.ToString("N")[..8]}   {PracticeText.Mode(game.Format)} · {game.Hands} 局 · {game.Plays.Length} 次舍牌");
                        items.Add((0,()=>PracticeJournal.OpenCheckpoint(home,id)));
                    }
                }
                else
                {
                    string dir=kind.SelectedIndex==1 ? Path.Combine(home,"practice-rebuilt") : home;
                    foreach(var entry in PracticeJournal.History(dir))
                    {
                        select.Items.Add($"#{entry.Slot}   {PracticeText.Mode(entry.Format)} · {entry.Hands} 局 · {entry.Count} 次舍牌");
                        items.Add((entry.Slot,()=>PracticeJournal.Open(dir,entry.Slot)));
                    }
                }
                if(items.Count>0)select.SelectedIndex=0;
                else result.Text="本目录还没有此类记录。";
            });
        }
        void Show(bool diff=false,bool issues=false)
        {
            result.Clear();
            if(select.SelectedIndex<0)return;
            Try(status,()=>{
                var item=items[select.SelectedIndex];
                var game=item.Read()??throw new InvalidDataException();
                using var text=new StringWriter();
                text.WriteLine(kind.SelectedIndex switch {0=>"未完成检查点",1=>"本场根据日志重建。时延来自日志，无法确认当时的首次显示时间。",_=>"完整练习"});
                PracticeReview.Write(item.Slot,game,diff,text,issues);
                if(!diff && !issues)
                    foreach(var op in game.Operations??[])
                        text.WriteLine($"第{op.Hand}局 #{op.Seq}  {op.Scope}  建议 {op.Suggested??"—"}  实际 {op.Actual??op.Outcome}  匹配 {op.MatchMs?.ToString()??"—"} ms  首显 {op.DisplayMs?.ToString()??"—"} ms");
                result.Text=text.ToString();
                result.ScrollToHome();
            });
        }
        async void Import()
        {
            if(!int.TryParse(number.Text,out int n)||n<1) {status.Text="请输入要读取的场次，首场请填 1。";return;}
            var file=new Microsoft.Win32.OpenFileDialog{Filter="Akagi|inspector.jsonl"};
            if(file.ShowDialog(window)!=true)return;
            string mode=format.SelectedIndex==0?"east_only":"hanchan";
            if(MessageBox.Show(window,$"{file.FileName}\n{PracticeText.Mode(mode)} · 第 {n} 场\n请确认这是你授权读取的 AI 练习日志。核实来源一致后，助手会合并记录并清理对应检查点。若没有对应记录，将另存为重建档。",
                "确认本次读取",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            Lock(true);
            using var stop=new CancellationTokenSource();
            void Cancel(object? sender,EventArgs e)=>stop.Cancel();
            window.Closed+=Cancel;
            try
            {
                status.Text="正在核对记录…";
                var saved=await Task.Run(()=>Session.Archive(home,file.FileName,mode,n,stop.Token));
                kind.SelectedIndex=saved.Recovered?2:1;
                Reload();
                select.SelectedIndex=items.FindIndex(i=>i.Slot==saved.Slot);
                status.Text=saved.Recovered?$"已恢复完整记录 #{saved.Slot}":$"已保存重建档 #{saved.Slot}";
            }
            catch(Exception e) when(Expected(e)||e is OperationCanceledException)
            { status.Text="重建未完成。请确认日志包含完整对局，并核对场次和检查点。"; }
            finally {window.Closed-=Cancel;Lock(false);}
        }
        kind.SelectionChanged+=(_,_)=>Reload();
        select.SelectionChanged+=(_,_)=>Show();
        Reload();
        return Card("练习明细与恢复",Row(kind,select,Button("查看全部",()=>Show()),Button("只看分歧",()=>Show(true)),
            Button("提示异常",()=>Show(false,true))),result,
            Row(format,Label("文件内场次"),number,Button("选择日志并重建",Import,true)),status);
    }
}
