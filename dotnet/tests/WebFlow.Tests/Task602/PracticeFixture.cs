using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebFlow.Tests.Task602;

public sealed class PracticeFixture : IClock
{
    public TimeSpan Now { get; set; }
    public long Seq { get; set; }
    public int Self { get; init; }
    public WebRow Event(object e, bool live = true) =>
        new(RowKind.MjaiEvent, 1, ++Seq, Now, live,
            JsonSerializer.SerializeToElement(new { kind = "mjai_event", ts_ms = Seq * 10, @event = e }));
    public WebRow Start(bool live = true) => Event(new { type = "start_game", id = Self }, live);
    public WebRow Hand(int number = 1)
    {
        string[] tiles = ["1m","2m","4m","5mr","8m","3p","4p","6p","9p","6s","7s","P","P"];
        var unknown = Enumerable.Repeat("?",13).ToArray();
        return Event(new { type = "start_kyoku", oya = Self, bakaze = "E", kyoku = number,
            honba = 0, kyotaku = 0, scores = new[] {25000,25000,25000,25000}, dora_marker = "9p",
            tehais = Enumerable.Range(0,4).Select(i => i == Self ? tiles : unknown) });
    }
    public WebRow Draw() => Event(new { type = "tsumo", actor = Self, pai = "1m" });
    public WebRow Reply(string tile = "5mr", bool drawn = false, long? stamp = null) =>
        new(RowKind.BotReaction, 1, ++Seq, Now, true, JsonSerializer.SerializeToElement(new {
            kind = "bot_reaction", ts_ms = stamp ?? Seq * 10, actor_id = Self,
            trigger = new { type = "tsumo", actor = Self, pai = "1m" },
            action = new { type = "dahai", actor = Self, pai = tile, tsumogiri = drawn } }));
    public WebRow Cut() => Event(new { type = "dahai", actor = Self, pai = "1m", tsumogiri = true });
    public IEnumerable<WebRow> FinishHand()
    {
        yield return Event(new { type = "ryukyoku" });
        yield return Event(new { type = "end_kyoku" });
    }
    public WebRow End() => Event(new { type = "end_game" });
    public IEnumerable<WebRow> Game()
    {
        yield return Start();
        yield return Hand();
        yield return Draw();
        yield return Reply();
        yield return Cut();
        foreach (var row in FinishHand()) yield return row;
        yield return End();
    }
}
