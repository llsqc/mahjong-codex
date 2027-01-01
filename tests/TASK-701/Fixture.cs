using MahjongCodex.Domain.Validation;
using System.Text.Json;
using static Local;

static class Fixture
{
    public static string Create()
    {
        string scratch = Path.GetFullPath("scratch");
        if (!Directory.Exists(scratch)) Directory.CreateDirectory(scratch);
        var dir = Directory.CreateDirectory(Path.Combine(DirectoryPath(scratch), "qa701-" + Guid.NewGuid().ToString("N")));
        string root = DirectoryPath(dir.FullName);
        var keys = Directory.CreateDirectory(Path.Combine(root, "keyframes"));
        var clips = Directory.CreateDirectory(Path.Combine(root, "clips"));
        var png = Png.Fixture();
        foreach (int k in new[] { 1, 4, 5, 7, 9 }) File.WriteAllBytes(Path.Combine(keys.FullName, Session.Image(k)), png);
        foreach (int c in Enumerable.Range(2, 5)) File.WriteAllBytes(Path.Combine(clips.FullName, Session.Image(c)), png);

        using var r = File.CreateText(Path.Combine(root, "recognition.jsonl"));
        using var e = File.CreateText(Path.Combine(root, "events.jsonl"));
        using var p = File.CreateText(Path.Combine(root, "performance.jsonl"));
        for (int i = 0; i < 10; i++)
        {
            Reading hand = new("hand", new Box(5, 8, 400, 60), ["m0","p0","s0",i < 7 ? "z7" : "p1"], 0.99);
            Reading score = new("score_0", new Box(0,0,50,10), ["25000"], 1);
            var o = new Observation(i != 0, i == 9, i == 0 ? [] : [hand, score], i == 4 ? ["uncertain"] : []);
            var sample = new Sample(i, 100 + i * 1000, 1280, 720, 96, 1 + i, o);
            string[] events = i switch
            {
                0 => ["等待牌桌"],
                1 => ["进入牌桌", "手牌变化", "积分变化"],
                4 => ["识别异常"],
                5 => ["识别恢复"],
                7 => ["手牌变化"],
                9 => ["对局结束"],
                _ => []
            };
            r.WriteLine(JsonSerializer.Serialize(sample));
            e.WriteLine(JsonSerializer.Serialize(new EventRow(i, sample.Millis, events)));
            p.WriteLine(JsonSerializer.Serialize(new Performance(i, sample.Millis, sample.LatencyMs)));
        }
        File.WriteAllText(Path.Combine(root, "summary.json"), JsonSerializer.Serialize(new Summary(10,5,1,9000,5.5,10)));
        return root;
    }

    public static void Test()
    {
        string root = Create();
        Session.Inspect(root);
        int count = 0;
        void Reject(string name)
        {
            try { Session.Inspect(root, false); }
            catch (Exception ex) when (ex is Rejected or JsonException or IOException)
            {
                Console.WriteLine("rejected " + name);
                count++;
                return;
            }
            throw new Rejected("negative_accepted");
        }
        void Change(string name, string from, string to, string file = "recognition.jsonl")
        {
            string path = Path.Combine(root, file);
            var text = Text(path);
            Require(text.Contains(from), "fixture");
            File.WriteAllText(path, text.Replace(from, to));
            try { Reject(name); }
            finally { File.WriteAllText(path, text); }
        }
        Change("duplicate_seq", "\"Seq\":4", "\"Seq\":3");
        Change("clock", "\"Millis\":4100", "\"Millis\":1000");
        Change("duplicate_property", "\"Seq\":4", "\"Seq\":4,\"Seq\":4");
        Change("unknown_field", "\"Table\":true", "\"Table\":true,\"Bgr\":[]");
        Change("region", "\"hand\"", "\"raw\"");
        Change("overflow", "\"X\":5", "\"X\":2147483647");
        Change("confidence", "0.99", "1.1");
        Change("tile", "z7", "z8");
        Change("issue", "uncertain", "private");
        Change("score", "25000", "025000");
        Change("raw_value", "m0", "PRIVATE_MARKER");
        Change("event", "\"Events\":[]", "\"Events\":[\"raw\"]", "events.jsonl");
        Change("latency", "\"LatencyMs\":3", "\"LatencyMs\":4", "performance.jsonl");
        Change("average", "5.5", "5.4", "summary.json");
        Change("fault_count", "\"Faults\":1", "\"Faults\":0", "summary.json");
        string key = Path.Combine(root,"keyframes",Session.Image(1));
        string clip = Path.Combine(root,"clips",Session.Image(2));
        var png = Png.Fixture();
        File.WriteAllBytes(key, Png.Fixture(true));
        Reject("png_metadata");
        File.WriteAllBytes(key, png[..^1]);
        Reject("png_truncated");
        File.Delete(key);
        Reject("missing_key");
        File.WriteAllBytes(key, png);
        File.Delete(clip);
        Reject("missing_clip_boundary");
        File.WriteAllBytes(clip, png);
        var extra = Path.Combine(root,"clips",Session.Image(7));
        File.WriteAllBytes(extra, png);
        Reject("outside_clip");
        File.Delete(extra);
        string wrong = Path.Combine(root,"keyframes",Session.Image(0));
        File.WriteAllBytes(wrong, png);
        Reject("unconfirmed_image");
        File.Delete(wrong);
        var different = Path.Combine(root,"clips",Session.Image(4));
        File.WriteAllBytes(different, [0]);
        Reject("different_image");
        File.WriteAllBytes(different, png);
        var damaged = png.ToArray();
        damaged[16] ^= 1;
        File.WriteAllBytes(key, damaged);
        Reject("crc");
        File.WriteAllBytes(key, png);
        Session.Inspect(root, false);
        Console.WriteLine($"PASS selftest negatives={count}");
    }
}
