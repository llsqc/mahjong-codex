using System.Text.Json;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

static class RecoveryChecks
{
    static void Need(bool condition, string label)
    {
        if (!condition) throw new InvalidDataException(label);
    }

    static string Actual(PracticeGame game) => JsonSerializer.Serialize(new {
        game.Self, game.Format, game.Hands, game.Rounds,
        Turns=game.Plays.Select(x=>new {x.Hand,x.Played,x.Drawn}),
        Actions=game.Operations!.Where(x=>x.Actual != null).Select(x=>new {x.Hand,x.Actual})
    });

    static async Task AfterKan(string home, string samples)
    {
        string[] original=File.ReadAllLines(Path.Combine(samples,"east_only","daiminkan.jsonl"));
        var path=Path.Combine(Directory.CreateDirectory(Path.Combine(home,"logs","kan")).FullName,"inspector.jsonl");
        foreach (string test in new[] { "before", "after", "late", "conflict" })
        {
            File.WriteAllText(path,"");
            var clock=new Clock();
            await using var s=new Session(path,"east_only",home,clock);
            async Task Push(IEnumerable<string> lines,int ms)
            {
                clock.Now=TimeSpan.FromMilliseconds(ms);
                File.AppendAllLines(path,lines);
                await s.Poll(default);
            }
            await Push(original.Take(6),0);
            await Push([original[7]],100);
            if(test!="after") await Push([original[8]],120);
            if(test=="conflict") await Push([original[8].Replace("300800","300801").Replace("9m\",\"tsumogiri\":true","1m\",\"tsumogiri\":false")],130);
            Need(s.Flow.Suggestion==null,"no incomplete window");
            int marker=test=="late" ? 5100 : 2150;
            await Push([original[6].Replace("300600","300799")],marker);
            if(test=="after") await Push([original[8]],2200);
            bool matched=test is "before" or "after";
            Need((s.Flow.Suggestion?.Move.Tile?.Code=="9m")==matched,"kan indicator "+test);
            if(matched)
            {
                s.MarkDisplayed();
                clock.Now=TimeSpan.FromMilliseconds(5100);
                Need(s.Flow.Suggestion==null && s.DisplayedThisTurn!=null,"deadline and turn memory");
            }
            await Push(original.Skip(9),5700);
            var game=PracticeJournal.Open(home,s.Slot!.Value)!;
            Need(s.DisplayedThisTurn==null && (game.Plays.Single().Suggested=="9m")==matched &&
                game.Operations!.Single(x=>x.Trigger=="tsumo").Choices.Contains("discard:9m:draw"),"kan archive "+test);
        }
        Console.WriteLine("PASS delayed dora, order, original deadline, conflicting replies, displayed turn");
    }

    public static async Task Run(string home, string samples)
    {
        if (Environment.GetEnvironmentVariable("PRACTICE_OPERATIONS_TEST") is string actions)
            await AfterKan(Path.Combine(home,"kan-check"), actions);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(samples,"manifest.json")));
        Need(doc.RootElement.GetProperty("synthetic").GetBoolean(),"synthetic");
        var baseline = new Dictionary<string,string>();
        int complete=0, pending=0, restored=0;
        foreach (var spec in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string format=spec.GetProperty("format").GetString()!, name=spec.GetProperty("case").GetString()!;
            Need(format is "east_only" or "hanchan" && name.All(c=>char.IsAsciiLetter(c)||c=='_'),"case");
            string id=format+"-"+name;
            var expected=spec.GetProperty("expected");
            int Count(string field) => expected.GetProperty(field).GetInt32();
            string status=expected.GetProperty("status").GetString()!;
            var folder=Path.Combine(home,"recovery",id);
            var path=Path.Combine(Directory.CreateDirectory(Path.Combine(folder,"logs","fixture")).FullName,"inspector.jsonl");
            var lines=File.ReadAllLines(Path.Combine(samples,format,name+".jsonl"));
            var segments=expected.GetProperty("segments").EnumerateArray().Where(x=>
                x.GetProperty("outcome").GetString()=="recovered").ToArray();
            File.WriteAllText(path,"");
            var clock=new Clock();
            var session=new Session(path,format,folder,clock);
            int failure=0;
            await using (session)
            {
                for (int i=1; i<=lines.Length; i++)
                {
                    // Each new hand advances the fake monotonic clock, including an 80-minute half game.
                    // The jump occurs after start_kyoku, outside player decisions.
                    clock.Now=TimeSpan.FromMinutes(Math.Max(0,session.Flow.Hands-1)*10)+TimeSpan.FromMilliseconds(i*10);
                    File.AppendAllText(path,lines[i-1]+"\n");
                    try { await session.Poll(default); }
                    catch (InvalidDataException ex) when (ex.Message=="divergent_prefix") { failure=i; break; }
                    foreach (var segment in segments)
                    {
                        int At(string field) => segment.GetProperty(field).GetInt32();
                        if (i>=At("start_line") && i<=At("late_line"))
                            Need(session.Recovering && session.Flow.Suggestion==null,id+" history "+i);
                        if (i==At("fresh_reply_line"))
                        {
                            Need(!session.Recovering && session.Flow.Suggestion!=null,id+" reply "+i);
                            restored++;
                        }
                    }
                    if (session.Flow.Suggestion!=null) session.MarkDisplayed();
                }
            }
            int failedAt=expected.GetProperty("failure_line").ValueKind==JsonValueKind.Null ? 0 : Count("failure_line");
            Need(failure==failedAt && session.Recoveries==Count("recoveries"),id+" failure/recovery");
            Need(!session.CheckpointFailed && PracticeJournal.History(folder).Count==Count("formal_saves"),id+" storage");
            if (status=="complete")
            {
                if (format=="hanchan") Need(clock.Now.TotalMinutes>=80,id+" duration");
                var game=PracticeJournal.Open(folder,1)!;
                Need(session.Slot==1 && session.Finished && game.Hands==Count("hands") &&
                    game.Plays.Length==Count("self_discards") && game.Recoveries==Count("recoveries") &&
                    PracticeJournal.Checkpoints(folder).Count==0,id+" completed");
                if (name=="clean") baseline[format]=Actual(game);
                Need(Actual(game)==baseline[format],id+" lost or duplicate action");
                var replay=Session.Rebuild(path,format,1,default);
                Need(Actual(replay)==Actual(game) && replay.Operations!.All(o=>o.DisplayMs==null) &&
                    replay.Details!.All(d=>d.DisplayMs==null),id+" rebuild");
                Need(PracticeJournal.SaveRebuilt(folder,replay)==1 && PracticeJournal.SaveRebuilt(folder,replay)==1 &&
                    PracticeJournal.History(folder).Count==1,id+" idempotent");
                if (name=="reconnect")
                {
                    File.AppendAllLines(path,lines);
                    Need(Actual(Session.Rebuild(path,format,2,default))==Actual(game),id+" second game");
                }
                complete++;
            }
            else
            {
                Need(session.Slot==null && PracticeJournal.Checkpoints(folder).Single()==session.CheckpointId,id+" missing partial");
                var snapshot=PracticeJournal.OpenCheckpoint(folder,session.CheckpointId)!;
                Need(snapshot.Hands==Count("hands") && snapshot.Plays.Length==Count("self_discards"),id+" partial");
                Need(snapshot.Details!.Any(d=>d.DisplayMs!=null),id+" missing display timing");
                if(status=="muted") Need(session.Recovering,id+" mute");
                if(name is "truncated" or "mid_replay")
                {
                    var full=File.ReadAllLines(Path.Combine(samples,format,"reconnect.jsonl"));
                    Need(full.Take(lines.Length).SequenceEqual(lines),id+" suffix source");
                    File.AppendAllLines(path,full.Skip(lines.Length));
                    var recovered=Session.Rebuild(path,format,1,default);
                    Need(Actual(recovered)==baseline[format] && recovered.Recoveries==4 &&
                        PracticeJournal.OpenCheckpoint(folder,session.CheckpointId)!=null,id+" recovery from completed file");
                    File.WriteAllLines(path,lines);
                }
                try { Session.Rebuild(path,format,1,default); throw new Exception(id+" partial imported"); }
                catch (InvalidDataException) { }
                pending++;
            }
        }
        Need(complete==4 && pending==8 && restored>=8,"coverage");
        Console.WriteLine($"PASS reconnect completed={complete} incomplete={pending} fresh={restored}");
    }
}
