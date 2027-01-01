using System.Text.Json;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

static class StabilityChecks
{
    static void Need(bool ok, string reason)
    {
        if (!ok) throw new InvalidDataException(reason);
    }

    public static async Task Run(string root, JsonElement[] demo)
    {
        var clock = new Clock();
        string home = Directory.CreateDirectory(Path.Combine(root, "stability")).FullName;
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(home, "logs", "test")).FullName, "inspector.jsonl");
        int stamp = 0;
        Session New()
        {
            File.WriteAllText(path, "");
            return new(path, "east_only", home, clock);
        }
        void Event(object e) => File.AppendAllText(path, JsonSerializer.Serialize(
            new {kind = "mjai_event", ts_ms = ++stamp, @event = e}) + "\n");
        void Reply(object trigger, string pai, bool drawn) =>
            File.AppendAllText(path, JsonSerializer.Serialize(new { kind = "bot_reaction", ts_ms = ++stamp,
                actor_id = 0, trigger, action = new {type = "dahai", actor = 0, pai, tsumogiri = drawn}}) + "\n");
        void End()
        {
            Event(new {type = "end_kyoku"});
            Event(new {type = "end_game"});
        }
        void Start()
        {
            foreach (var e in demo.Take(3)) Event(e);
        }
        void At(int ms) => clock.Now = TimeSpan.FromMilliseconds(ms);
        var draw = new {type = "ryukyoku", deltas = new[]{0,0,0,0}};
        await using (var s = New())
        {
            Start();
            await s.Poll(default);
            At(125);
            Reply(demo[2],"1p",true);
            await s.Poll(default);
            At(210);
            Need(s.NextScreen()!.Contains("摸切 1筒"), "display");
            s.MarkDisplayed();
            At(5000);
            Need(s.Flow.Suggestion == null && !s.NextScreen()!.Contains("摸切 1筒"), "five second limit");
            At(8700);
            Event(demo[3]); Event(draw); End();
            await s.Poll(default);
            var game = PracticeJournal.Open(home, s.Slot!.Value)!;
            Need(game.Details!.Single() is { Expired:true, MatchMs:125, DisplayMs:210, ThinkMs:8700, Draw:"1p" }
                && game.Plays.Single().Suggested == "1p", "expiry archive");
            var writer = new StringWriter();
            PracticeReview.Write(1,game,true,writer);
            Need(writer.ToString().Contains("有分歧") && writer.ToString().Contains("首显 210 ms"), "review");
        }

        await using (var s = New())
        {
            Start(); Reply(demo[2],"1p",true);
            await s.Poll(default);
            Need(s.Flow.Suggestion != null, "pre replay");
            Event(demo[0]); Reply(demo[2],"1p",true);
            await s.Poll(default);
            Need(s.Recovering && s.Flow.Suggestion == null, "mute");
            Event(demo[1]); Event(demo[2]); Reply(demo[2],"1p",true); Event(demo[3]);
            await s.Poll(default);
            Need(s.Flow.Plays.Count == 1 && s.Flow.Suggestion == null, "single discard");
            foreach (var e in demo.Skip(4).Take(7)) Event(e);
            Reply(demo[10],demo[11].GetProperty("pai").GetString()!,demo[11].GetProperty("tsumogiri").GetBoolean());
            await s.Poll(default);
            Need(!s.Recovering && s.Flow.Suggestion != null, "resume");
            Event(demo[11]); Event(draw); End();
            await s.Poll(default);
            var game = PracticeJournal.Open(home,s.Slot!.Value)!;
            Need(game is {Hands:1, Recoveries:1, Plays.Length:2} && game.Plays[1].Suggested != null, "replay archive");
        }
        await using (var s = New())
        {
            Start(); Event(demo[0]); Event(demo[1]); Event(new {type="tsumo", actor=0, pai="9m"});
            bool rejected = false;
            try { await s.Poll(default); } catch (InvalidDataException) { rejected = true; }
            Need(rejected && s.Finished && s.Slot == null, "divergent replay");
        }

        foreach (bool forbidden in new[] {false, true})
        {
            await using var s = New();
            Event(demo[0]);
            string[] hidden = Enumerable.Repeat("?",13).ToArray();
            string[] hand = ["1m","4m","8m","3p","5p","6p","7p","8p","8p","1s","S","E","C"];
            Event(new {type="start_kyoku", bakaze="E", kyoku=4, honba=0, kyotaku=0, oya=3,
                scores=new[]{25000,25000,25000,25000},dora_marker="8s",tehais=new[]{hand,hidden,hidden,hidden}});
            Event(new {type="tsumo", actor=3, pai="?"});
            Event(new {type="dahai", actor=3, pai="5p", tsumogiri=true});
            var chi = new {type="chi",actor=0,target=3,pai="5p",consumed=new[]{"6p","7p"}};
            Event(chi);
            Reply(chi,forbidden ? "5p" : "E",false);
            await s.Poll(default);
            Need(s.Flow.Snapshot?.Legal?.Actions.All(a=>a.Move.Tile?.Code is not ("5p" or "8p")) == true, "kuikae");
            Need(forbidden ? s.Flow.Suggestion == null : s.Flow.Suggestion?.Move.Tile?.Code == "1z", "chi filter");
            Event(new {type="dahai", actor=0, pai="E", tsumogiri=false});
            foreach (int winner in new[]{1,2})
                Event(new {type="hora",actor=winner,target=0,deltas=new[]{-7000,3000,4000,0}});
            End();
            await s.Poll(default);
            var game = PracticeJournal.Open(home,s.Slot!.Value)!;
            Need(game.Rounds!.Single() is {Result:"deal_in",EndScores:[18000,28000,29000,25000]}, "shared ron");
        }
        await using (var s = New())
        {
            string[] hand = ["1m","2m","3m","4m","5m","6m","7p","8p","9p","2s","3s","4s","P"];
            string[] hidden = Enumerable.Repeat("?",13).ToArray();
            Event(demo[0]);
            Event(new {type="start_kyoku", bakaze="E", kyoku=1, honba=0, kyotaku=0, oya=0,
                scores=new[]{25000,25000,25000,25000}, dora_marker="9p", tehais=new[]{hand,hidden,hidden,hidden}});
            Event(new {type="tsumo", actor=0, pai="1m"});
            Event(new {type="reach", actor=0});
            Event(new {type="dahai", actor=0, pai="1m", tsumogiri=true});
            Event(new {type="reach_accepted", actor=0});
            foreach (int seat in new[]{1,2,3})
            {
                Event(new {type="tsumo", actor=seat,pai="?"});
                Event(new {type="dahai", actor=seat,pai="8s",tsumogiri=true});
            }
            Event(new {type="tsumo",actor=0,pai="1m"});
            Event(new {type="dahai",actor=0,pai="1m",tsumogiri=true});
            Event(draw); End();
            await s.Poll(default);
            var game = PracticeJournal.Open(home,s.Slot!.Value)!;
            Need(game.Details is [{Kind:"riichi"},{Kind:"locked"}] && game.Rounds![0].EndScores![0]==24000,"riichi deposit");
            var writer = new StringWriter();
            PracticeReview.Write(5,game,false,writer);
            Need(writer.ToString().Contains("无普通舍牌"),"forced discards excluded");
        }
        await using (var s = New())
        {
            Event(demo[3]); Start(); Reply(demo[2],"1p",true);
            await s.Poll(default);
            Need(s.Recovering && s.Flow.Suggestion == null,"mid-hand fragment");
            Event(demo[3]); Event(draw); Event(new {type="end_kyoku"});
            Event(demo[1]); Event(demo[2]); Reply(demo[2],"1p",true);
            await s.Poll(default);
            Need(!s.Recovering && s.Flow.Suggestion != null,"resume next hand");
            Event(demo[3]); Event(draw); End();
            await s.Poll(default);
            var game=PracticeJournal.Open(home,s.Slot!.Value)!;
            Need(game.Recoveries==1 && game.Plays is [{Suggested:null},{Suggested:"1p"}],"quarantine");
        }
        // Active polling should expose a 100 ms window, but never flash a stale
        // suggestion when both the response and the discard arrive in one read.
        foreach (bool together in new[] {false, true})
        {
            At(0);
            await using var s = New();
            Need(s.PollDelayMs == 100 && s.NextScreen()!.Contains("等待新一场") &&
                s.NextScreen() == null, "idle screen");
            Start();
            await s.Poll(default);
            Need(s.PollDelayMs == 20, "active cadence");
            Reply(demo[2],"1p",true);
            if (!together)
            {
                At(s.PollDelayMs);
                await s.Poll(default);
                var text = s.NextScreen()!;
                Need(text.Contains("摸切 1筒") && text.IndexOf("摸切 1筒") < text.IndexOf("手牌") &&
                    s.NextScreen() == null, "prompt priority");
                s.MarkDisplayed();
            }
            At(100);
            Event(demo[3]);
            await s.Poll(default);
            Need(!s.NextScreen()!.Contains("摸切 1筒"), "stale suggestion");
            Event(draw); End();
            await s.Poll(default);
            var game = PracticeJournal.Open(home,s.Slot!.Value)!;
            var d = game.Details!.Single();
            Need(d.MissReason == null && d.DisplayMs == (together ? (int?)null : 20) &&
                d.MatchMs != null && s.NextScreen() == null, "display acknowledgement");
            var writer = new StringWriter();
            PracticeReview.Write(1,game,false,writer,true);
            Need(writer.ToString().Contains(together ? "未记录显示" : "首显至出牌 80 ms"), "issue list");
        }
        await using (var s = New())
        {
            Start();
            await s.Poll(default);
            At(500);
            Event(demo[3]); Event(draw); End();
            await s.Poll(default);
            var game = PracticeJournal.Open(home,s.Slot!.Value)!;
            Need(game.Details!.Single().MissReason == "no_match", "missing reason roundtrip");
            var writer = new StringWriter();
            PracticeReview.Write(1,game,false,writer,true);
            Need(writer.ToString().Contains("未收到可核对"), "missing label");
        }
        await using (var s = New())
        {
            At(0);
            Event(demo[0]); Event(demo[1]);
            var south = new {type="tsumo",actor=0,pai="S"};
            var discard = new {type="dahai",actor=0,pai="S",tsumogiri=true};
            Event(south); Reply(south,"S",true);
            await s.Poll(default);
            Need(s.NextScreen()!.Contains("摸切 南"), "first south");
            s.MarkDisplayed();
            At(250);
            Event(discard);
            foreach (int seat in new[]{1,2,3})
            {
                Event(new {type="tsumo", actor=seat,pai="?"});
                Event(new {type="dahai", actor=seat,pai="8s",tsumogiri=true});
            }
            Reply(south,"S",true);
            stamp++;
            Event(south);
            await s.Poll(default);
            Need(s.Flow.Suggestion == null, "ambiguous reply leaked");
            At(345);
            Event(discard); Event(draw); End();
            await s.Poll(default);
            var game = PracticeJournal.Open(home,s.Slot!.Value)!;
            Need(game.Details is [{MissReason:null, DisplayMs:0},{MissReason:"repeated_early"}] &&
                game.Plays[1].Suggested == null, "early duplicate across layers");
            var writer = new StringWriter();
            PracticeReview.Write(1,game,false,writer,true);
            Need(writer.ToString().Contains("同牌重复") && !writer.ToString().Contains("· 舍牌 1 "),
                "250 ms threshold");
        }
        Need(PracticeJournal.History(home).Count==10,"unexpected writes");
        Console.WriteLine("PASS active cadence, fast turns, stale suppression, missing reason roundtrip");
        Console.WriteLine("PASS expiry, first display, replay recovery, divergent rejection, kuikae, double ron");
    }
}
