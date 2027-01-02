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

    static string OperationText(PracticeOperation op)
    {
        static string Describe(string code)
        {
            var parts=code.Split(':');
            string Tile(string value)=>PracticeText.TileName(value[..2]);
            string Used(string tiles)=>string.Join("、",Enumerable.Range(0,tiles.Length/2).Select(i=>Tile(tiles[(2*i)..])));
            return parts switch
            {
                ["pass"]=>"过牌",
                ["nine_terminals"]=>"九种九牌",
                ["riichi" or "discard",var tile,var how] =>
                    (parts[0]=="riichi"?"宣告立直，":"")+PracticeText.Discard(tile,how=="draw"),
                ["tsumo",var tile,_]=>"自摸"+Tile(tile),
                ["ron",var tile,_]=>"荣和"+Tile(tile),
                ["ankan",var tiles]=>"暗杠"+Tile(tiles),
                ["kakan",var tile,_]=>"加杠"+Tile(tile),
                ["pon" or "chi" or "daiminkan",var tile,_,var used] =>
                    (parts[0]=="pon"?"碰":parts[0]=="chi"?"吃":"大明杠")+Tile(tile)+"（使用"+Used(used)+"）",
                _=>"无法确认"
            };
        }
        string scope=op.Scope switch
        {
            "choice"=>"可选操作","forced"=>"被动操作","result"=>"流局结果","recovery"=>"恢复记录",_=>"操作范围不明"
        };
        string suggested=op.Suggested==null ? "未记录建议" : "建议"+Describe(op.Suggested);
        string actual=op.Actual!=null ? "实际"+Describe(op.Actual) : op.Outcome switch
        {
            "unclaimed"=>"未观察到响应","interrupted"=>"操作中断","exhaustive"=>"荒牌流局",
            "nine_terminals"=>"九种九牌流局","four_winds"=>"四风连打流局","four_riichi"=>"四家立直流局",
            "four_kans"=>"四杠散了","triple_ron"=>"三家荣和流局",
            _=>op.Scope=="result"?"流局原因未确认":"无法确认实际操作"
        };
        string Time(int? ms)=>ms is int value ? value+"毫秒" : "未记录";
        return $"第{op.Hand}局 · 事件{op.Seq} · {scope}。{suggested}，{actual}。匹配耗时{Time(op.MatchMs)}，首次显示时间{Time(op.DisplayMs)}。";
    }

    Border Recovery()
    {
        var kind=Choices(168,"未完成的练习记录","离线重建","完整练习明细");
        var select=Choices(340);
        var result=Output();
        var status=Label("");
        var format=Choices(135,"四人东风","四人半庄");
        var number=Field("1",65);
        var items=new List<(long Slot,string? Checkpoint,Func<PracticeGame?> Read)>();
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
                        items.Add((0,id.ToString("N")[..8],()=>PracticeJournal.OpenCheckpoint(home,id)));
                    }
                }
                else
                {
                    string dir=kind.SelectedIndex==1 ? Path.Combine(home,"practice-rebuilt") : home;
                    foreach(var entry in PracticeJournal.History(dir))
                    {
                        select.Items.Add($"#{entry.Slot}   {PracticeText.Mode(entry.Format)} · {entry.Hands} 局 · {entry.Count} 次舍牌");
                        items.Add((entry.Slot,null,()=>PracticeJournal.Open(dir,entry.Slot)));
                    }
                }
                if(items.Count>0)select.SelectedIndex=0;
                else result.Text="本目录还没有此类记录。";
            },PracticeReview.ReadError);
        }
        void Show(bool diff=false,bool issues=false)
        {
            result.Clear();
            if(select.SelectedIndex<0)return;
            Try(status,()=>{
                var item=items[select.SelectedIndex];
                var game=item.Read()??throw new InvalidDataException();
                // Standalone rebuilt archives predate mixed archives and carry no live prefix.
                if(kind.SelectedIndex==1) game=game with {LivePlays=0};
                using var text=new StringWriter();
                if(kind.SelectedIndex==1) text.WriteLine("本场根据日志重建，时延来自日志。");
                PracticeReview.WriteRecord(item.Slot,game,diff,text,issues,item.Checkpoint);
                if(!diff && !issues)
                    foreach(var op in game.Operations??[])
                        text.WriteLine(OperationText(op));
                result.Text=text.ToString();
                result.ScrollToHome();
            },PracticeReview.ReadError);
        }
        async void Import()
        {
            if(!int.TryParse(number.Text,out int n)||n<1) {status.Text="请输入要读取的场次，首场请填 1。";return;}
            var file=new Microsoft.Win32.OpenFileDialog{Filter="Akagi|inspector.jsonl"};
            if(file.ShowDialog(window)!=true)return;
            string mode=format.SelectedIndex==0?"east_only":"hanchan";
            if(MessageBox.Show(window,$"{file.FileName}\n{PracticeText.Mode(mode)} · 第 {n} 场\n请核对上方文件、赛制和场次，并确认授权读取这场 AI 练习。来源核对一致后，助手会合并记录并删除对应的临时检查点。找不到对应记录时，会另存为重建档。",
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
            { status.Text="未能完成重建。请确认日志包含从开局到结束的完整记录，并核对文件内的场次。若要恢复未完成的练习，还需确认临时记录来自同一场。"; }
            finally {window.Closed-=Cancel;Lock(false);}
        }
        kind.SelectionChanged+=(_,_)=>Reload();
        select.SelectionChanged+=(_,_)=>Show();
        Reload();
        return Card("选择记录",Row(kind,select,Button("查看全部",()=>Show()),Button("只看分歧",()=>Show(true)),
            Button("提示异常",()=>Show(false,true))),result,
            Row(format,Label("文件内场次"),number,Button("选择日志并重建",Import,true)),status);
    }
}
