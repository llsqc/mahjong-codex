using System.Security.Cryptography;
using System.Text.Json;
using static Verify;

record Game(string Id, string Format, int Events, long[][] Hands, int[] Scores)
{
    public IEnumerable<long> Sequences => Hands.SelectMany(h => h);
    public IEnumerable<(int hand, int turn)> Positions =>
        Hands.SelectMany((h, i) => h.Select((_, j) => (i, j)));

    public bool Matches(string id, string format, int count, IReadOnlyList<long> seq, IReadOnlyList<int> scores) =>
        id == Id && format == Format && count == Events &&
        Sequences.SequenceEqual(seq) && Scores.SequenceEqual(scores);

    public static Game[] Stage(string directory, string dest)
    {
        Local(directory);
        var files = Directory.GetFileSystemEntries(directory).Select(Path.GetFileName).Order(StringComparer.Ordinal);
        var ids = Enumerable.Range(1, 20).Select(i => $"demo-{i:00}").ToArray();
        Need(files.SequenceEqual(ids.Select(id => id + ".json")), "demo-v1 inventory");
        var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "expected.txt"));
        Need(lines.Length == ids.Length, "expected inventory");
        Directory.CreateDirectory(dest);
        return ids.Select((id, i) =>
        {
            var fields = lines[i].Split(' ');
            var file = Path.Combine(directory, id + ".json");
            Local(file);
            Need(new FileInfo(file).Length is > 0 and <= 100000, id + " size");
            var bytes = File.ReadAllBytes(file);
            Need(fields[0] == id && Convert.ToHexString(SHA256.HashData(bytes)) == fields[1], id + " SHA");
            using var doc = JsonDocument.Parse(bytes);
            var data = doc.RootElement;
            var events = data.GetProperty("events");
            var hands = fields[3].Split('|').Select(h => h.Split(',').Select(long.Parse).ToArray()).ToArray();
            Need(data.GetProperty("synthetic").GetBoolean() && data.GetProperty("match_id").GetString() == id &&
                 events.GetArrayLength() == int.Parse(fields[2]) &&
                 events[0].GetProperty("type").GetString() == "start_game" &&
                 events[events.GetArrayLength()-1].GetProperty("type").GetString() == "end_game", id + " events");

            int[] scores = [25000, 25000, 25000, 25000];
            int hand = 0, begin = 0, seq = 0;
            foreach (var e in events.EnumerateArray())
            {
                seq++;
                switch (e.GetProperty("type").GetString())
                {
                    case "start_kyoku":
                        begin = seq;
                        Need(Values(e,"scores").SequenceEqual(scores), id + " initial scores");
                        break;
                    case "reach_accepted":
                        scores[e.GetProperty("actor").GetInt32()] -= 1000;
                        break;
                    case "hora":
                        scores = scores.Zip(Values(e,"deltas"), (a,b) => a+b).ToArray();
                        break;
                    case "end_kyoku":
                        var turns = hands[hand++];
                        Need(turns.First() > begin && turns.Last() < seq &&
                             turns.SequenceEqual(turns.Distinct().Order()) && scores.Sum() == 100000, id + " hand");
                        break;
                }
            }
            Need(hand == hands.Length && scores.Length == 4 && scores.SequenceEqual(Values(data,"final_scores")), id + " scores");
            File.WriteAllBytes(Path.Combine(dest, id + ".json"), bytes);
            return new Game(id, data.GetProperty("format").GetString()!, seq, hands, scores);
        }).ToArray();
    }

    static IEnumerable<int> Values(JsonElement obj, string name) =>
        obj.GetProperty(name).EnumerateArray().Select(x => x.GetInt32());
}
