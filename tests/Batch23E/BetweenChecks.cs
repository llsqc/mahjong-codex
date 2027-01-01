using System.Text.Json;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

static class BetweenChecks
{
    static void Need(bool ok,string label)
    {
        if (!ok) throw new InvalidDataException(label);
    }

    static async Task SameHand(string home,string actions)
    {
        var a=File.ReadAllLines(Path.Combine(actions,"east_only","chi.jsonl"));
        foreach (string mode in new[]{"exact","stale","duplicate","slow","different","before"})
        {
            var folder=Path.Combine(home,"between","chi-"+mode);
            var path=Path.Combine(Directory.CreateDirectory(Path.Combine(folder,"logs","fixture")).FullName,"inspector.jsonl");
            File.WriteAllText(path,"");
            var clock=new Clock();
            await using var s=new Session(path,"east_only",folder,clock);
            async Task Push(int ms,params string[] events)
            {
                clock.Now=TimeSpan.FromMilliseconds(ms);
                File.AppendAllLines(path,events);
                await s.Poll(default);
            }
            await Push(0,a[0],a[1],a[2]);
            var early=a[4].Replace("100400",mode switch { "stale"=>"100279","before"=>"100239",_=>"100290" });
            if(mode=="different") early=early.Replace("4m","7m");
            await Push(10,a[0].Replace("100000","100240"),a[1],early);
            if(mode=="duplicate") await Push(12,early);
            await Push(15,a[2]);
            Need(s.Flow.Suggestion==null,"replayed chi");
            await Push(mode=="slow"?170:20,a[3]);
            Need((s.Flow.Suggestion!=null)==(mode=="exact"),"same hand "+mode);
        }
        Console.WriteLine("PASS same-hand chi, stale, duplicate, slow, different, pre-restart");
    }

    static void South(string home,string samples)
    {
        var rows=File.ReadAllLines(Path.Combine(samples,"hanchan","complete.jsonl"));
        var path=Path.Combine(Directory.CreateDirectory(Path.Combine(home,"logs","south")).FullName,"inspector.jsonl");
        var events=new List<string>();
        foreach(int i in Enumerable.Range(0,7).Concat(Enumerable.Range(143,rows.Length-143)))
        {
            var row=System.Text.Json.Nodes.JsonNode.Parse(rows[i])!;
            foreach(string field in new[]{"event","trigger","action"})
                if(row[field] is { } e)
                {
                    if(e["id"]!=null) e["id"]=1;
                    if(e["actor"]!=null) e["actor"]=(e["actor"]!.GetValue<int>()+1)%4;
                    if(e["tehais"] is System.Text.Json.Nodes.JsonArray hands)
                    {
                        var first=hands[0]; hands.RemoveAt(0); hands.Insert(1,first);
                        e["bakaze"]="S"; e["kyoku"]=i==1?2:3; e["oya"]=i==1?1:2; e["honba"]=i==1?8:0;
                    }
                    if(e["scores"]!=null) e["scores"]=System.Text.Json.Nodes.JsonNode.Parse(
                        i==1?"[58500,2800,8000,30700]":"[62900,2800,3600,30700]");
                }
            if(i==143) row["event"]=JsonSerializer.SerializeToNode(new {
                type="hora",actor=0,target=2,deltas=new[]{4400,0,-4400,0},scores=new[]{62900,2800,3600,30700}});
            if(row["actor_id"]!=null) row["actor_id"]=1;
            events.Add(row.ToJsonString());
        }
        File.WriteAllLines(path,events);
        var game=Session.Rebuild(path,"hanchan",1,default);
        Need(game.Self==1 && game.Hands==2 && game.Recoveries==1 && game.Rounds![1].Number==3 &&
            game.Plays.First(x=>x.Hand==2).Suggested=="3m","south after ron");
        Console.WriteLine("PASS south 2 honba 8 ron -> reconnect south 3");
    }

    public static async Task Run(string home,string samples)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(samples,"manifest.json")));
        Need(doc.RootElement.GetProperty("synthetic").GetBoolean(),"synthetic");
        if(Environment.GetEnvironmentVariable("PRACTICE_OPERATIONS_TEST") is string actions)
            await SameHand(home,actions);
        South(home,samples);
        int cases=0, restores=0;
        foreach (var spec in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string format=spec.GetProperty("format").GetString()!, name=spec.GetProperty("case").GetString()!;
            Need(format is "east_only" or "hanchan" && name.All(c=>char.IsAsciiLetter(c)||c=='_'),"case");
            string id=format+"-"+name;
            var expected=spec.GetProperty("expected");
            string status=expected.GetProperty("status").GetString()!;
            var folder=Path.Combine(home,"between",id);
            var path=Path.Combine(Directory.CreateDirectory(Path.Combine(folder,"logs","fixture")).FullName,"inspector.jsonl");
            string[] Read(string key)=>File.ReadAllLines(Path.Combine(samples,format,key+".jsonl"));
            var lines=Read(name);
            File.WriteAllText(path,"");
            var clock=new Clock();
            var session=new Session(path,format,folder,clock);
            int failure=0;
            await using (session)
            {
                for (int i=1;i<=lines.Length;i++)
                {
                    using var row=JsonDocument.Parse(lines[i-1]);
                    clock.Now=TimeSpan.FromMilliseconds(row.RootElement.GetProperty("ts_ms").GetInt64());
                    File.AppendAllText(path,lines[i-1]+"\n");
                    try { await session.Poll(default); }
                    catch (InvalidDataException) when (status=="reject") { failure=i; break; }
                    if(session.Recovering) Need(session.Flow.Suggestion==null,id+" muted");
                    if(session.Flow.Suggestion!=null) session.MarkDisplayed();
                }
            }
            cases++;
            if(status=="reject")
            {
                Need(failure==expected.GetProperty("failure_line").GetInt32() && session.Slot==null,id+" reject "+failure);
                continue;
            }
            if(status=="unfinished")
            {
                var cp=PracticeJournal.OpenCheckpoint(folder,session.CheckpointId)!;
                Need(session.Slot==null && cp.Plays.Length>0,id+" checkpoint");
                var all=Read("complete");
                Need(all.Take(lines.Length).SequenceEqual(lines),id+" prefix");
                File.AppendAllLines(path,all.Skip(lines.Length));
                var copy=Path.Combine(Directory.CreateDirectory(Path.Combine(folder,"logs","other")).FullName,"inspector.jsonl");
                File.Copy(path,copy);
                Need(!Session.Archive(folder,copy,format,1,default).Recovered,id+" distinct file");
                var result=Session.Archive(folder,path,format,1,default);
                Need(result.Recovered && result==Session.Archive(folder,path,format,1,default),id+" retry");
                var full=PracticeJournal.Open(folder,result.Slot)!;
                Need(PracticeJournal.Checkpoints(folder).Count==0 && PracticeJournal.History(folder).Count==1 &&
                    full.Hands==2 && full.LivePlays==cp.Plays.Length && full.Plays.Length>cp.Plays.Length &&
                    full.Details![0].DisplayMs==cp.Details![0].DisplayMs && full.Details[0].DisplayMs!=null &&
                    full.Details.Skip(cp.Plays.Length).All(x=>x.DisplayMs==null),id+" evidence");
                restores++;
                continue;
            }
            Need(session.Slot!=null && PracticeJournal.Checkpoints(folder).Count==0,id+" save");
            var game=PracticeJournal.Open(folder,session.Slot!.Value)!;
            Need(game.Plays.Length==expected.GetProperty("self_discards").GetInt32() &&
                game.Hands==expected.GetProperty("completed_hands").GetInt32() &&
                game.Plays.SequenceEqual(Session.Rebuild(path,format,1,default).Plays),id+" roundtrip");
            if (name!="direct_end")
            {
                int n=Array.FindIndex(game.Plays,x=>x.Hand==2);
                Need(session.Recoveries==1 && game.Plays[n] is { Drawn:true,SuggestedDrawn:false }
                    && game.Plays[n].Played==expected.GetProperty("played").GetProperty("pai").GetString()
                    && game.Plays[n].Suggested==expected.GetProperty("suggested").GetProperty("pai").GetString()
                    && game.Details![n].DisplayMs!=null,id+" auto cut vs suggestion");
            }
        }
        Console.WriteLine($"PASS between hands {cases}, recovery and retry {restores}");
    }
}
