using System.Collections.Immutable;
using System.Text.Json;

namespace MahjongCodex.Domain;

public sealed record Shanten(int Regular, int Chiitoitsu, int Kokushi)
{
    public int Minimum => Math.Min(Regular, Math.Min(Chiitoitsu, Kokushi));
}

public sealed record Efficiency(Shanten Shanten, ImmutableArray<(Tile Tile, int Unseen)> Improvements);

public interface ITileMath
{
    Shanten Calculate(ImmutableArray<Tile> hand, int meldCount);
    Efficiency Ukeire(State state);
}

public sealed record ActionWindow(string Phase, int? Target, Tile? Tile, ImmutableArray<string> Buttons);
public sealed record Score(int Han, int Fu, int Yakuman, ImmutableArray<int> Deltas);

public interface IRules
{
    LegalActions Enumerate(State state, ActionWindow window, ImmutableArray<Event> prefix);
    Score? Evaluate(State state, Action win, ImmutableArray<Event> prefix);
}

public sealed record Candidate(Action Action, ImmutableDictionary<string, Fact> Facts);
public interface ISearch
{
    ImmutableArray<Candidate> Rank(TableSnapshot turn, TimeSpan deadline, CancellationToken cancellationToken);
}

// Only sanitized web rows belong on these ports. Preserve the producer's event timestamps in Data.
public enum RowKind { MjaiEvent, BotReaction, Reset }
public readonly record struct WebRow(RowKind Kind, long Epoch, long Seq, TimeSpan Seen, bool Live, JsonElement Data);
public enum GuardOperation { Reset, Drop, Apply }
public sealed record GuardResult(GuardOperation Operation, bool Allow, string Reason);

public interface IWebTail : IAsyncDisposable
{
    ValueTask<ImmutableArray<WebRow>> PollAsync(TimeSpan now, CancellationToken cancellationToken);
}

public interface ISyncGuard
{
    GuardResult Feed(WebRow row, TimeSpan now);
    void Desync();
    void Reset();
}

public interface ITracker
{
    TableSnapshot Feed(WebRow row);
}

public interface IMatcher
{
    BoundReference? Feed(WebRow row, TableSnapshot? turn, TimeSpan now);
    void Cancel();
    void Reset();
}

public interface ILocalWorker : IAsyncDisposable
{
    ValueTask<BoundReference?> AnalyzeAsync(TableSnapshot turn, CancellationToken cancellationToken);
}

public interface ICodexClient
{
    ValueTask<Answer> AskAsync(Request request, CancellationToken cancellationToken);
}

public interface IDecision
{
    ValueTask<Advice?> DecideAsync(TableSnapshot turn, BoundReference? reference, CancellationToken cancellationToken);
}

public interface IReplay
{
    IAsyncEnumerable<Advice> RunAsync(ITableSource source, CancellationToken cancellationToken);
}

public interface IAdviceView
{
    void Show(Advice advice);
    void Clear();
}

public readonly record struct PixelRect(int Left, int Top, int Width, int Height);
public sealed class Frame
{
    public long Seq { get; }
    public TimeSpan Captured { get; }
    public PixelRect Rect { get; }
    public int Dpi { get; }
    public bool Valid => Pixels.HasValue;
    public ImmutableArray<byte>? Pixels { get; }

    public Frame(long seq, TimeSpan captured, PixelRect rect, int dpi, ImmutableArray<byte>? pixels)
    {
        Check.Require(seq >= 0 && captured >= TimeSpan.Zero && rect.Width > 0 && rect.Height > 0 && dpi > 0, "frame");
        if (pixels is { } data)
            Check.Require(!data.IsDefault && (long)rect.Width * rect.Height == data.Length / 3 &&
                data.Length % 3 == 0, "bgr");
        (Seq, Captured, Rect, Dpi, Pixels) = (seq, captured, rect, dpi, pixels);
    }
}

public sealed class Observation : V1Value
{
    public long FrameSeq { get; }
    public string Region { get; }
    public JsonElement Value => Json.Get("value");
    public double Confidence { get; }
    public string CalibrationId { get; }

    public static Observation FromJson(string json) => new(Check.Parse(json));
    private Observation(JsonElement data) : base(data)
    {
        data.Fields("frame_seq region value confidence calibration_id");
        var seq = data.Get("frame_seq");
        if (seq.ValueKind != JsonValueKind.Number || !seq.TryGetInt64(out var number) || number < 0)
            throw new ContractException("integer");
        FrameSeq = number;
        Region = data.Get("region").Label();
        CalibrationId = data.Get("calibration_id").Label();
        var confidence = data.Get("confidence");
        Check.Require(confidence.ValueKind == JsonValueKind.Number, "probability");
        Confidence = confidence.GetDouble();
        Check.Require(Confidence is >= 0 and <= 1, "probability");
    }
}

public interface IFrameSource : IAsyncDisposable
{
    ValueTask<Frame?> ReadAsync(CancellationToken cancellationToken);
}
