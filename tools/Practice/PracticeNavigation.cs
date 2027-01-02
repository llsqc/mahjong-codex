using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MahjongCodex.Replay;
using static MahjongCodex.Practice.PracticeText;

namespace MahjongCodex.Practice;

public sealed partial class PracticePane
{
    PracticeGame? game;
    int[] indices = [];
    int position;
    ComboBox hands = null!, filter = null!;
    Button previous = null!, next = null!;
    bool updating;
    string summary = "";

    public void History(long? slot = null)
    {
        if (stop != null) return;
        game=null;
        indices=[];
        Reset("练习复盘","我的复盘","在本机选择一场练习");
        if(HomeRequested==null) controls.Children.Add(Button("对局助手",Lobby));
        var games = Choice(144);
        controls.Children.Add(games);
        try
        {
            var entries = PracticeJournal.History(home).ToArray();
            if (entries.Length == 0)
            {
                controls.Children.Remove(games);
                if(HomeRequested==null) info.Text="本目录还没有完整对局。";
                return;
            }
            foreach (var item in entries)
                games.Items.Add($"#{item.Slot}   {Mode(item.Format)} · {item.Hands} 局");
            hands = Choice(106);
            filter = Choice(96);
            foreach (var label in new[] {"全部舍牌","仅看分歧","提示异常"}) filter.Items.Add(label);
            filter.SelectedIndex = 0;
            previous = Button("上一巡",() => Step(-1));
            next = Button("下一巡",() => Step(1),true);
            controls.Children.Add(hands); controls.Children.Add(filter);
            controls.Children.Add(previous); controls.Children.Add(next);
            hands.SelectionChanged += (_,_) => Rebuild();
            filter.SelectionChanged += (_,_) => Rebuild();
            games.SelectionChanged += (_,_) => {
                if (games.SelectedIndex >= 0) LoadGame(entries[games.SelectedIndex].Slot);
            };
            games.SelectedIndex = slot == null ? 0 : Array.FindIndex(entries,x => x.Slot == slot);
            if (games.SelectedIndex < 0) info.Text = "未找到指定记录，请检查存档。";
        }
        catch (Exception e) when (Expected(e))
        {
#if UNIFIED
            if(desk!=null) ReviewDesk(PracticeFrames.Idle("复盘","无法打开练习记录",PracticeReview.ReadError));
            else
#endif
            info.Text=PracticeReview.ReadError;
        }
    }

    void LoadGame(long slot)
    {
        updating = true;
        game = null;
        try
        {
            hands.Items.Clear();
            game = PracticeJournal.Open(home,slot) ?? throw new InvalidDataException();
            hands.Items.Add("全部局次");
            for (int h = 1; h <= game.Hands; h++)
            {
                var r = game.Rounds?[h-1];
                hands.Items.Add(r == null ? $"第 {h} 局" : PracticeReview.RoundLabel(r));
            }
            hands.SelectedIndex = 0; filter.SelectedIndex = 0;
            int count = game.Plays.Length;
            summary = $"记录 #{slot} · 全场{count}次舍牌中，{game.Plays.Count(p=>p.Suggested!=null)}次有同巡参考，{game.Plays.Count(PracticeFrames.Different)}次与参考不同";
        }
        catch (Exception e) when (Expected(e)) { game = null; }
        finally { updating = false; }
        Rebuild();
    }

    void Rebuild()
    {
        if (updating) return;
        var selected = game;
        indices = selected == null ? [] : Enumerable.Range(0,selected.Plays.Length).Where(i => {
            var p = selected.Plays[i];
            return (hands.SelectedIndex == 0 || hands.SelectedIndex == p.Hand) &&
                (filter.SelectedIndex switch {
                    1 => PracticeFrames.Different(p),
                    2 => PracticeReview.LiveIssue(selected,i),
                    _ => true
                });
        }).ToArray();
        position = 0;
        Step(0);
    }

    void Step(int offset)
    {
        position = Math.Clamp(position + offset,0,Math.Max(0,indices.Length - 1));
        previous.Content=filter.SelectedIndex>0 ? "上一条" : "上一巡";
        next.Content=filter.SelectedIndex>0 ? "下一条" : "下一巡";
        previous.IsEnabled = position > 0;
        next.IsEnabled = position + 1 < indices.Length;
        progress.Maximum = Math.Max(1,indices.Length);
        progress.Value = indices.Length == 0 ? 0 : position+1;
        caption.Text = $"逐巡复盘     /     {(game == null ? "无法打开" : summary)}";
#if UNIFIED
        if(caption.Parent is QuantityPanel header) header.Track(caption,caption.Text);
#endif
        string hint=filter.SelectedIndex==2 ? " "+PracticeReview.IssueScope : "";
        if (game == null || indices.Length == 0)
        {
            string title=game==null ? "无法打开练习记录" : game.Plays.Length==0 ? "没有本人舍牌" : filter.SelectedIndex==2 ? "提示异常" : filter.SelectedIndex==1 ? "仅看分歧" : "全部舍牌";
            string explanation=game==null ? PracticeReview.ReadError : game.Plays.Length==0 ? PracticeReview.Empty : PracticeReview.NoMatch(game,hands.SelectedIndex,filter.SelectedIndex>0)+hint;
            var empty=PracticeFrames.Idle("复盘",title,explanation);
#if UNIFIED
            if(desk!=null) { ReviewDesk(empty); info.Text=""; }
            else
#endif
            { board.Present(empty); info.Text=explanation; }
            return;
        }
        int i = indices[position];
        var p = game.Plays[i];
        int turn = i - Array.FindIndex(game.Plays,x => x.Hand == p.Hand) + 1;
        var r = game.Rounds?[p.Hand-1];
#if UNIFIED
        if(desk!=null) ReviewDesk(PracticeFrames.Review(game,i),p,game.Details?[i],i>=game.LivePlays);
        else
#endif
        board.Present(PracticeFrames.Review(game,i));
        string result = r == null ? $"第{p.Hand}局" : PracticeReview.Round(r,game.Self).TrimEnd('。');
#if UNIFIED
        if(desk!=null)
        {
            string progressText=filter.SelectedIndex switch
            {
                1=>$"第{position+1}条分歧，共{indices.Length}条",
                2=>$"第{position+1}条提示异常，共{indices.Length}条",
                _=>hands.SelectedIndex==0 ? $"全场第{position+1}次，共{indices.Length}次" : $"本局共{indices.Length}次"
            };
            info.Text=$"{result} · 本局第{turn}次舍牌 · {progressText}。"+hint;
            if(game.LivePlays is int live && i>=live) info.Text+="本巡由日志重建，无法确认建议当时的首次显示时间。";
            if(info.Parent is QuantityPanel location) location.Track(info,info.Text);
            return;
        }
#endif
        string timing = game.Details == null ? "旧档无计时" : PracticeReview.Timing(game.Details[i]);
        info.Text = $"{position+1} / {indices.Length}    ·    本局第 {turn} 次舍牌     {result}\n{timing}";
    }

    void OnKey(object sender, KeyEventArgs e)
    {
#if UNIFIED
        if(desk!=null)
        {
            TermKey(e);
            if(reading || e.Handled) return;
        }
#endif
        if (game == null || Keyboard.FocusedElement is ComboBox ||
            e.Key is not (Key.Left or Key.Right)) return;
        Step(e.Key == Key.Left ? -1 : 1);
        e.Handled = true;
    }
}
