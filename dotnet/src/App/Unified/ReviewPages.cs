using System.Windows;
using System.Windows.Controls;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

namespace MahjongCodex.App.Unified;

internal sealed partial class ClientPages
{
    static TextBox Output()=>new()
    {
        IsReadOnly=true, TextWrapping=TextWrapping.Wrap, Padding=new Thickness(14), Height=328,
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto, FontSize=15, BorderThickness=new Thickness(0),
        Background=System.Windows.Media.Brushes.WhiteSmoke
    };

    Border Archives()
    {
        var mode=Choices(126,"全部赛制","四人东风","四人半庄");
        var slot=Field("",78);
        var hand=Field("",66);
        var turn=Field("",66);
        var result=Output();
        var status=Label("");
        void Execute(params string[] args)
        {
            status.Text="";
            result.Clear();
            Try(status,()=>{
                using var text=new StringWriter();
                history.Execute(text,args);
                result.Text=text.ToString();
                result.ScrollToHome();
            });
        }
        void List()
        {
            if(mode.SelectedIndex==0) Execute("list");
            else Execute("list",mode.SelectedIndex==1?"east":"south");
        }
        void Inspect()
        {
            var fields=new List<string>{"show",slot.Text.Trim()};
            if(hand.Text.Trim()!="" || turn.Text.Trim()!="") fields.Add(hand.Text.Trim());
            if(turn.Text.Trim()!="")fields.Add(turn.Text.Trim());
            Execute(fields.ToArray());
        }
        mode.SelectionChanged+=(_,_)=>List();
        List();
        return Card("对局存档",Label("合成牌谱按编号倒序显示。选择编号后可查看整场，或填写从 1 开始的局号与巡号。"),
            Row(mode,Button("刷新列表",List),Label("存档编号"),slot,Label("局号"),hand,Label("巡号"),turn,
                Button("逐巡查看",Inspect,true),Button("只看分歧",()=>Execute("diff",slot.Text.Trim()))),
            result,Row(Button("导出存档",()=>Execute("export",slot.Text.Trim())),
                Button("导入存档",()=>Execute("import",slot.Text.Trim()))),
            Label("导入和导出使用程序目录内的 match-编号.mcj。导入会追加记录，导出不会覆盖已有文件。"),status);
    }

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
                text.WriteLine(kind.SelectedIndex switch {0=>"未完成检查点",1=>"重建时延来自日志，无实机首显",_=>"完整练习"});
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
            if(!int.TryParse(number.Text,out int n)||n<1) {status.Text="场次从 1 开始。";return;}
            var file=new Microsoft.Win32.OpenFileDialog{Filter="Akagi|inspector.jsonl"};
            if(file.ShowDialog(window)!=true)return;
            string mode=format.SelectedIndex==0?"east_only":"hanchan";
            if(MessageBox.Show(window,$"{file.FileName}\n{PracticeText.Mode(mode)} · 第 {n} 场\n确认只读取本人授权的 AI 练习日志？同源验证通过会合档并清理对应检查点，无对应记录时保存重建档。",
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
            { status.Text="重建未完成，请核对完整日志、场次与检查点。"; }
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
