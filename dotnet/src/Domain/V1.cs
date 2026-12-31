using System.Collections.Immutable;
using System.Text.Json;

namespace MahjongCodex.Domain;

public sealed class ContractException(string code) : FormatException(code)
{
    public string Code => Message;
}

// Retain the validated wire shape, including omitted fields and explicit nulls.
public abstract class V1Value
{
    private protected V1Value(JsonElement data) => Json = data.Clone();
    public JsonElement Json { get; }
    public string ToJson() => Json.GetRawText();
}

internal static class Check
{
    internal static void Require(bool ok, string code)
    {
        if (!ok) throw new ContractException(code);
    }

    internal static JsonElement Parse(string json)
    {
        try
        {
            return JsonElement.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
        }
        catch (JsonException) { throw new ContractException("json"); }
    }

    internal static JsonElement Get(this JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v) ? v : default;

    internal static bool Missing(this JsonElement v) =>
        v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;

    internal static void Fields(this JsonElement obj, string required, string optional = "")
    {
        Require(obj.ValueKind == JsonValueKind.Object, "fields");
        var keys = required.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var allowed = keys.Concat(optional.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Require(keys.All(k => obj.TryGetProperty(k, out _)) &&
            obj.EnumerateObject().All(p => allowed.Contains(p.Name)), "fields");
    }

    internal static string Label(this JsonElement v)
    {
        Require(v.ValueKind == JsonValueKind.String, "text");
        var s = v.GetString();
        Require(!string.IsNullOrWhiteSpace(s), "text");
        return s!;
    }

    internal static int Int(this JsonElement v, int min = int.MinValue, int max = int.MaxValue)
    {
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out int n) || n < min || n > max)
            throw new ContractException("integer");
        return n;
    }

    internal static bool Flag(this JsonElement v)
    {
        Require(v.ValueKind is JsonValueKind.True or JsonValueKind.False, "boolean");
        return v.GetBoolean();
    }

    internal static JsonElement.ArrayEnumerator Items(this JsonElement v, int? count = null)
    {
        Require(v.ValueKind == JsonValueKind.Array && (count == null || v.GetArrayLength() == count), "array");
        return v.EnumerateArray();
    }

    internal static ImmutableArray<string> Ids(this JsonElement v)
    {
        var ids = v.Items().Select(x => x.Label()).ToImmutableArray();
        Require(ids.Distinct().Count() == ids.Length, "duplicate_id");
        return ids;
    }

    internal static string DecisionId(this JsonElement v) => ValidDecisionId(v.Label());

    internal static string ValidDecisionId(string id)
    {
        var parts = id.Split('/');
        Require(parts.Length == 3 && !parts.Any(string.IsNullOrWhiteSpace) &&
            parts[2].All(char.IsAsciiDigit), "decision_id");
        return id;
    }
}

public sealed record Tile
{
    public Tile(string code)
    {
        Check.Require(code is [>= '0' and <= '9', 'm' or 'p' or 's'] or [>= '1' and <= '7', 'z'], "tile");
        Code = code;
    }
    public string Code { get; }
    public string Base => Code.Replace('0', '5');
    internal static Tile? Optional(JsonElement v) => v.Missing() ? null : new(v.Label());
}
