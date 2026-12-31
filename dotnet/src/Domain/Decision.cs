using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using static MahjongCodex.Domain.Check;

namespace MahjongCodex.Domain;

public sealed class Fact : V1Value
{
    public string Text { get; }
    public string? Precision { get; }
    public int? Actor { get; }
    public string? ActionId { get; }

    public static Fact FromJson(string json) => new(Parse(json));
    internal Fact(JsonElement data) : base(data)
    {
        if (data.ValueKind == JsonValueKind.String)
        {
            Text = data.Label();
            return;
        }
        data.Fields("text precision actor action_id");
        Text = data.Get("text").Label();
        Precision = data.Get("precision").Label();
        Require(Precision is "exact" or "estimate", "precision");
        if (!data.Get("actor").Missing()) Actor = data.Get("actor").Int(0, 3);
        if (!data.Get("action_id").Missing()) ActionId = data.Get("action_id").Label();
    }
}

public sealed class Reference : V1Value
{
    public string DecisionId { get; }
    public string ActionId { get; }
    public ImmutableArray<string> Ranked { get; }
    public ImmutableDictionary<string, double>? Probabilities { get; }

    public static Reference FromJson(string json) => new(Parse(json));
    internal Reference(JsonElement data) : base(data)
    {
        data.Fields("decision_id action_id ranked", "probabilities");
        DecisionId = data.Get("decision_id").DecisionId();
        ActionId = data.Get("action_id").Label();
        Ranked = data.Get("ranked").Ids();
        Require(Ranked.Length > 0 && Ranked[0] == ActionId, "first");
        if (!data.TryGetProperty("probabilities", out var probs)) return;
        Require(probs.ValueKind == JsonValueKind.Object, "probabilities");
        var values = ImmutableDictionary.CreateBuilder<string, double>();
        double sum = 0;
        foreach (var p in probs.EnumerateObject())
        {
            Require(Ranked.Contains(p.Name) && p.Value.ValueKind == JsonValueKind.Number, "probabilities");
            var value = p.Value.GetDouble();
            Require(value is >= 0 and <= 1, "probability");
            values.Add(p.Name, value);
            sum += value;
        }
        Require(sum <= 1 + 1e-6, "probability_sum");
        Probabilities = values.ToImmutable();
    }
}

public sealed class Answer : V1Value
{
    public string DecisionId { get; }
    public string ActionId { get; }
    public ImmutableArray<string> FactIds { get; }
    public string Reason { get; }

    public static Answer FromJson(string json) => new(Parse(json));
    private Answer(JsonElement data) : base(data)
    {
        data.Fields("decision_id action_id fact_ids reason");
        DecisionId = data.Get("decision_id").DecisionId();
        ActionId = data.Get("action_id").Label();
        FactIds = data.Get("fact_ids").Ids();
        Reason = data.Get("reason").Label();
        Require(Reason.EnumerateRunes().Count() <= 80, "reason");
    }
}

[System.Text.Json.Serialization.JsonConverter(typeof(RequestConverter))]
public sealed class Request : V1Value
{
    public int SchemaVersion => 1;
    public string Mode => "deep";
    public string DecisionId { get; }
    public string PlayStyle { get; }
    public State State { get; }
    public ImmutableArray<Action> Actions { get; }
    public ImmutableDictionary<string, Fact> Facts { get; }
    public Reference Akagi { get; }

    public static Request FromJson(string json) => new(Normalize(Parse(json), false));
    public static Request FromFixture(string json) => new(Normalize(Parse(json), true));

    public static Request Create(string decisionId, State state, IEnumerable<Action> actions,
        IReadOnlyDictionary<string, Fact> facts, Reference reference, string playStyle = "balanced") =>
        new(Normalize(JsonSerializer.SerializeToElement(new
        {
            schema_version = 1,
            decision_id = decisionId,
            mode = "deep",
            play_style = playStyle,
            state = state.Json,
            actions = actions.Select(a => a.Json),
            facts = facts.ToDictionary(p => p.Key, p => p.Value.Json),
            akagi = reference.Json
        }), false));

    private static JsonElement Normalize(JsonElement data, bool fixture)
    {
        data.Fields("schema_version decision_id mode state actions facts akagi",
            fixture ? "play_style answer deadline_ms" : "play_style");
        var fields = data.EnumerateObject().Where(p => p.Name is not ("answer" or "deadline_ms"))
            .ToDictionary(p => p.Name, p => p.Value);
        var style = data.Get("play_style");
        Require(style.Missing() || style.ValueKind == JsonValueKind.String, "play_style");
        if (style.Missing() || style.GetString() is not ("safe" or "high_value" or "balanced"))
            fields["play_style"] = JsonSerializer.SerializeToElement("balanced");
        return JsonSerializer.SerializeToElement(fields);
    }

    private Request(JsonElement data) : base(data)
    {
        data.Get("schema_version").Int(1, 1);
        Require(data.Get("mode").Label() == Mode, "mode");
        DecisionId = data.Get("decision_id").DecisionId();
        PlayStyle = data.Get("play_style").Label();
        State = new(data.Get("state"));
        Actions = data.Get("actions").Items().Select(e => new Action(e)).ToImmutableArray();
        var indexed = Index(Actions);
        var facts = data.Get("facts");
        Require(facts.ValueKind == JsonValueKind.Object, "facts");
        var builder = ImmutableDictionary.CreateBuilder<string, Fact>();
        foreach (var p in facts.EnumerateObject())
        {
            Require(!string.IsNullOrWhiteSpace(p.Name), "text");
            var fact = new Fact(p.Value);
            Require(fact.ActionId == null || indexed.ContainsKey(fact.ActionId), "fact_action");
            builder.Add(p.Name, fact);
        }
        Facts = builder.ToImmutable();
        Akagi = new(data.Get("akagi"));
        Require(Akagi.DecisionId == DecisionId && Akagi.Ranked.All(indexed.ContainsKey), "reference");
    }

    private Dictionary<string, Action> Index(IEnumerable<Action> actions)
    {
        var index = new Dictionary<string, Action>();
        foreach (var a in actions)
        {
            State.ValidateAction(a);
            Require(index.TryAdd(a.Id, a), "duplicate_action_id");
        }
        Require(index.Count > 0 && index.Values.Select(a => a.Move.Key).Distinct().Count() == index.Count,
            "action_set");
        return index;
    }

    // The caller supplies a separate enumeration from the rules engine.
    public void ValidateComplete(IEnumerable<Action> legalActions, bool requireFullRanking = false)
    {
        Require(!State.Hand.Contains(null), "unknown_hand");
        var legal = Index(legalActions);
        Require(legal.Count == Actions.Length && Actions.All(a =>
            legal.TryGetValue(a.Id, out var other) && a.Move.Key == other.Move.Key), "legal_set");
        Require(!requireFullRanking || Akagi.Ranked.Length == legal.Count, "partial_ranking");
    }

    public void ValidateAnswer(Answer answer)
    {
        Require(answer.DecisionId == DecisionId, "decision");
        Require(Actions.Any(a => a.Id == answer.ActionId), "answer_action");
        Require(answer.FactIds.All(Facts.ContainsKey), "answer_fact");
    }
}

public sealed class RequestConverter : System.Text.Json.Serialization.JsonConverter<Request>
{
    public override bool HandleNull => true;

    public override Request Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        Request.FromJson(JsonElement.ParseValue(ref reader).GetRawText());

    public override void Write(Utf8JsonWriter writer, Request value, JsonSerializerOptions options) =>
        value.Json.WriteTo(writer);
}
