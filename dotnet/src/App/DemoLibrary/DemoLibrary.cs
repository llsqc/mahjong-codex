using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using MahjongCodex.App.UI;

namespace MahjongCodex.App.Demo;

/// <summary>Only the frozen, synthetic offline showcase. Never a live table source.</summary>
public static partial class DemoLibrary
{
    public static async Task<ImmutableArray<DemoMatch>> LoadAsync(string directory, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var root = new DirectoryInfo(directory);
        var ids = Enumerable.Range(1, Sha256.Length).Select(i => FormattableString.Invariant($"demo-{i:00}")).ToArray();
        Require(!root.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
            root.EnumerateFileSystemInfos().Select(f => f.Name).Order(StringComparer.Ordinal)
                .SequenceEqual(ids.Select(id => id + ".json")), "demo_directory");

        var matches = ImmutableArray.CreateBuilder<DemoMatch>(ids.Length);
        for (int i = 0; i < ids.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var file = new FileInfo(Path.Combine(root.FullName, ids[i] + ".json"));
            Require((file.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0 &&
                file.Length is > 0 and <= 100_000, ids[i]);
            var bytes = await File.ReadAllBytesAsync(file.FullName, token).ConfigureAwait(false);
            Require(Convert.ToHexString(SHA256.HashData(bytes)) == Sha256[i], ids[i]);
            using var doc = JsonDocument.Parse(bytes, new() { AllowDuplicateProperties = false });
            matches.Add(await ProjectAsync(doc.RootElement, ids[i], i + 1, token).ConfigureAwait(false));
        }
        token.ThrowIfCancellationRequested();
        return matches.MoveToImmutable();
    }

    private static async Task<DemoMatch> ProjectAsync(JsonElement record, string id, int number, CancellationToken token)
    {
        string format = number <= 5 || (number > 10 && number % 2 == 1) ? "east_only" : "hanchan";
        string theme = number switch
        {
            <= 10 => "ordinary", <= 12 => "defense", <= 14 => "meld",
            <= 16 => "placement", <= 18 => "disagreement", _ => "special"
        };
        var title = record.GetProperty("title").GetString();
        Require(record.EnumerateObject().Count() == 9 && record.GetProperty("schema_version").GetInt32() == 1 &&
            record.GetProperty("synthetic").GetBoolean() && record.GetProperty("match_id").GetString() == id &&
            record.GetProperty("format").GetString() == format && record.GetProperty("theme").GetString() == theme &&
            !string.IsNullOrWhiteSpace(title), id);

        var events = record.GetProperty("events").EnumerateArray().ToArray();
        var final = Four(record, "final_scores");
        // ReplayIndex owns the Simulation session, clock, legality and actual-move evidence.
        var index = await ReplayIndex.ReadAsync(id, format, events, token).ConfigureAwait(false);
        var notes = record.GetProperty("annotations").EnumerateArray().Select(ReadNote).ToLookup(n => n.Seq);
        Require(notes.All(g => g.Key > 1 && g.Key < events.Length), id);

        var hands = ImmutableArray.CreateBuilder<DemoHand>();
        var turns = ImmutableArray.CreateBuilder<DemoTurn>();
        var handNotes = ImmutableArray.CreateBuilder<DemoNote>();
        int[] scores = [25000, 25000, 25000, 25000];
        string? label = null, settlement = null;
        int entry = 0;
        for (int seq = 2; seq < events.Length; seq++)
        {
            token.ThrowIfCancellationRequested();
            var e = events[seq - 1];
            var type = e.GetProperty("type").GetString();
            if (type == "start_kyoku")
            {
                Require(label == null && Four(e, "scores").SequenceEqual(scores) &&
                    Int(e, "kyotaku") == 0, id);
                var wind = e.GetProperty("bakaze").GetString() switch
                {
                    "E" => "东", "S" => "南", _ => throw new InvalidDataException(id)
                };
                label = $"{wind}{Int(e, "kyoku")}局 {Int(e, "honba")}本场";
            }
            Require(label != null && (settlement == null || type == "end_kyoku"), id);
            var sameSeq = notes[seq].ToImmutableArray();
            handNotes.AddRange(sameSeq);
            if (index.ByTrigger.TryGetValue((id, seq), out var key))
            {
                var history = index.Entries[entry++];
                Require(history.Key == key && key.HandInstance == (hands.Count + 1).ToString(CultureInfo.InvariantCulture)
                    && history.Position is { Self: 0, Hand.Length: > 0 }, id);
                turns.Add(new(seq, history, sameSeq));
            }

            // All v1 hands end in tsumo. Accepted deposits return in the winner's deltas.
            switch (type)
            {
                case "reach_accepted":
                    scores[Int(e, "actor")] -= 1000;
                    break;
                case "hora":
                    int winner = Int(e, "actor");
                    Require(winner == Int(e, "target"), id);
                    var deltas = Four(e, "deltas");
                    for (int seat = 0; seat < 4; seat++) scores[seat] += deltas[seat];
                    string[] seats = ["本人", "下家", "对家", "上家"];
                    settlement = $"{seats[winner]}自摸 · 本人 {deltas[0]:+0;-0;0} 点";
                    break;
                case "end_kyoku":
                    Require(settlement != null && turns.Count > 0 && scores.Sum() == 100000, id);
                    hands.Add(new(label!, turns.ToImmutable(), settlement!, [.. scores], handNotes.ToImmutable()));
                    turns.Clear();
                    handNotes.Clear();
                    label = settlement = null;
                    break;
            }
        }
        Require(label == null && hands.Count >= (format == "east_only" ? 4 : 8) &&
            entry == index.Entries.Length && final.SequenceEqual(scores), id);
        return new(id, title!, format, theme, hands.ToImmutable(), final, events.Length);
    }

    private static DemoNote ReadNote(JsonElement note)
    {
        string? Optional(string key) => note.TryGetProperty(key, out var value) ? value.GetString() : null;
        var kind = Optional("kind");
        var text = Optional("text");
        Require(kind is "highlight" or "decision" or "fault" && !string.IsNullOrWhiteSpace(text) &&
            note.EnumerateObject().All(p => p.Name is "seq" or "kind" or "text" or "akagi" or "codex" or "actual"),
            "demo_note");
        return new(Int(note, "seq"), kind!, text!, Optional("akagi"), Optional("codex"), Optional("actual"));
    }

    private static int Int(JsonElement e, string key) => e.GetProperty(key).GetInt32();

    private static ImmutableArray<int> Four(JsonElement e, string key)
    {
        var values = e.GetProperty(key).EnumerateArray().Select(v => v.GetInt32()).ToImmutableArray();
        Require(values.Length == 4, key);
        return values;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}
