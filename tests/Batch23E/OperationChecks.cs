using System.Text.Json;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

static class OperationChecks
{
    static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidDataException(label);
    }

    public static async Task Run(string home, string samples)
    {
        var folder = Directory.CreateDirectory(Path.Combine(home,"operations")).FullName;
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(folder,"logs","sim")).FullName,"inspector.jsonl");
        using var data = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(samples,"manifest.json")));
        var root = data.RootElement;
        Check(root.GetProperty("synthetic").GetBoolean(),"synthetic only");
        int cases = 0, checks = 0;
        foreach (var spec in root.GetProperty("cases").EnumerateArray())
        {
            string format = spec.GetProperty("format").GetString()!;
            string name = spec.GetProperty("case").GetString()!;
            Check(format is "east_only" or "hanchan" && name.All(c => char.IsAsciiLetter(c) || c == '_'),"case name");
            string[] rows = File.ReadAllLines(Path.Combine(samples,format,name+".jsonl"));
            File.WriteAllText(path,"");
            var clock = new Clock();
            await using var session = new Session(path,format,folder,clock);
            int seq = 0;
            foreach (var row in rows)
            {
                clock.Now = TimeSpan.FromMilliseconds(++seq * 100);
                File.AppendAllText(path,row+"\n");
                try { await session.Poll(default); }
                catch (Exception ex) { throw new InvalidDataException($"{name} row {seq}",ex); }
                if (session.Flow.Suggestion != null) session.MarkDisplayed();
            }
            Check(session.Finished && session.Rows == rows.Length && session.Slot == ++cases,name+" finish");
            var game = PracticeJournal.Open(folder,cases)!;
            var ops = game.Operations!;
            Check(game.Format == format && game.Hands == 1 && ops.Length > 0,name+" saved");
            Console.WriteLine($"{format}/{name} " + string.Join(" ",ops.Select(x =>
                $"{x.Seq}:{x.Scope}/{x.Suggested ?? "-"}/{x.Actual ?? x.Outcome}")));
            foreach (var test in spec.GetProperty("checks").EnumerateArray())
            {
                checks++;
                int trigger = test.GetProperty("trigger").GetInt32();
                string kind = test.GetProperty("operation").GetString()!;
                var op = ops.SingleOrDefault(x => x.Seq == trigger);
                string label = $"{format}/{name} #{trigger} {kind}";
                if (kind == "temporary_furiten")
                {
                    Check(op == null || !op.Choices.Any(c=>c.StartsWith("ron:")),label);
                    continue;
                }
                Check(op != null,label);
                if (kind == "nine_candidate")
                {
                    Check(op!.Scope == "uncertain" && op.Choices.Contains("nine_terminals") &&
                        op.Suggested == null && ops.Last().Outcome == (name=="nine" ? "nine_terminals":"unknown") &&
                        op.Actual == (name=="nine" ? "nine_terminals":null),label);
                    continue;
                }
                if (kind == "pass")
                {
                    Check(op!.Actual == null && op.Outcome == "unclaimed" && op.Suggested == "pass" &&
                        op.Choices.Any(x=>x.StartsWith(test.GetProperty("available").GetString()+":")),label);
                    continue;
                }
                var action = kind == "reach" ? "riichi" : kind;
                Check(op!.Actual?.StartsWith(action+":") == true && op.Choices.Contains(op.Actual), label+" actual");
                if (kind == "chi") Check(op.Choices.Count(x=>x.StartsWith("chi:")) == 3,label+" combinations");
                if (test.TryGetProperty("forced",out var forced) && forced.GetBoolean())
                    Check(op.Scope == "forced" && op.Suggested == null,label+" locked");
                else if (kind=="reach")
                    Check(op.Choices.Any(x=>x.StartsWith("riichi:")) &&
                        (op.Suggested == null || op.Suggested == op.Actual),label+" declaration");
                else if (kind=="pon" && name=="pon")
                    Check(op.Suggested=="pass" && op.Actual!="pass",label+" override");
                else if (name=="furiten" && kind=="ron")
                    Check(op.Suggested is null || op.Suggested == op.Actual,label+" repeated trigger");
                else Check(op.Suggested == op.Actual && op.DisplayMs != null,label+" reference");
            }
            if (name is "ron" or "nine") Check(game.Plays.Length==0,name+" before first discard");
            if (name=="four_winds") Check(ops.Last().Outcome=="four_winds","draw reason");
            if (cases == 1)
            {
                var invalid = game with { Operations=[ops[0] with { Suggested="untrusted" }] };
                try { PracticeJournal.Save(folder,invalid); throw new Exception("bad action accepted"); }
                catch (InvalidDataException) { }
            }
        }
        Check(cases>=30 && PracticeJournal.History(folder).Count==cases,"coverage");
        // Exercise projection only. Substituting the marker does not test whether the draw was warranted.
        string[] source = File.ReadAllLines(Path.Combine(samples,"east_only","four_winds.jsonl"));
        int markers = 0;
        foreach (var (raw, expected) in new[] { ("reach4","four_riichi"), ("kan4","four_kans"),
            ("ron3","triple_ron"), ("fanpai","exhaustive"), ("untrusted_private_data","unknown") })
        {
            File.WriteAllText(path,"");
            await using var session = new Session(path,"east_only",folder,new Clock());
            File.AppendAllLines(path,source.Select(x => x.Replace("sufonrenta",raw)));
            await session.Poll(default);
            var game = PracticeJournal.Open(folder,cases + ++markers);
            Check(game?.Operations?.Last().Outcome==expected,expected);
        }
        Console.WriteLine($"PASS operation cases={cases} checks={checks} markers={markers}");
    }
}
