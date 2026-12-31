using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Codex;

public static class CompactRequest
{
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly string[] Fields = ["schema_version", "decision_id", "mode", "play_style", "state", "actions", "facts", "akagi"];
    private static readonly string[] FactKeys = ["text", "precision", "actor", "action_id"];
    private static readonly string[] ActionKeys = ["id", "kind", "tile", "tsumogiri", "target", "consumed"];

    public static string Serialize(Request request, IEnumerable<Action> legal, bool compact = false)
    {
        request.ValidateComplete(legal);
        return Encode(request, compact);
    }

    // ICodexClient receives a request already checked against the independent rules enumeration.
    internal static string Encode(Request request, bool compact)
    {
        var data = Fields.ToDictionary(k => k, k => (object)request.Json.GetProperty(k));
        string original = JsonSerializer.Serialize(data, Options);
        if (!compact) return original;

        var actions = request.Actions.Select(a => a.Json).ToArray();
        var facts = request.Json.GetProperty("facts").EnumerateObject().ToArray();
        var structured = facts.Where(f => f.Value.ValueKind == JsonValueKind.Object).ToArray();
        var columns = actions.SelectMany(Keys).Distinct().ToArray();
        var keys = structured.Length == 0 ? FactKeys : Keys(structured[0].Value).ToArray();
        if (actions.Any(a => !Keys(a).SequenceEqual(columns.Where(k => a.TryGetProperty(k, out _)))) ||
            structured.Any(f => !Keys(f.Value).SequenceEqual(keys))) return original;

        data["actions"] = new { columns, rows = actions.Select(a =>
            columns.Select(k => a.TryGetProperty(k, out var v) ? (JsonElement?)v : null)) };
        data["facts"] = new { columns = keys, rows = facts.ToDictionary(f => f.Name, f =>
            f.Value.ValueKind == JsonValueKind.String ? (object)f.Value : keys.Select(f.Value.GetProperty)) };
        string candidate = JsonSerializer.Serialize(new { compact = 1, request = data }, Options);
        return Encoding.UTF8.GetByteCount(candidate) < Encoding.UTF8.GetByteCount(original) ? candidate : original;
    }

    private static IEnumerable<string> Keys(JsonElement obj) => obj.EnumerateObject().Select(p => p.Name);

    public static Request Restore(string text, IEnumerable<Action> legal)
    {
        try
        {
            var data = JsonElement.Parse(text, new JsonDocumentOptions { AllowDuplicateProperties = false });
            if (data.TryGetProperty("compact", out var version))
            {
                if (version.GetInt32() != 1 || data.GetPropertyCount() != 2) throw new ContractException("compact_version");
                data = data.GetProperty("request");
                if (data.ValueKind != JsonValueKind.Object) throw new ContractException("request");
                var expanded = JsonNode.Parse(data.GetRawText())!.AsObject();
                expanded["actions"] = Expand(data.GetProperty("actions"), false);
                expanded["facts"] = Expand(data.GetProperty("facts"), true);
                data = JsonSerializer.SerializeToElement(expanded);
            }
            if (data.GetProperty("play_style").GetString() is not ("safe" or "balanced" or "high_value"))
                throw new ContractException("play_style");
            var result = Request.FromJson(data.GetRawText());
            result.ValidateComplete(legal);
            return result;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException ||
                                  e is FormatException and not ContractException)
        {
            throw new ContractException("compact");
        }
    }

    public static Request Verify(string text, Request expected, IEnumerable<Action> legal)
    {
        var restored = Restore(text, legal);
        if (Encode(restored, false) != Encode(expected, false))
            throw new ContractException("round_trip_mismatch");
        return restored;
    }

    private static JsonNode Expand(JsonElement table, bool facts)
    {
        var columns = table.GetProperty("columns").EnumerateArray().Select(k => k.GetString()).ToArray();
        var allowed = facts ? FactKeys : ActionKeys;
        if (table.GetPropertyCount() != 2 || columns.Distinct().Count() != columns.Length ||
            columns.Any(k => !allowed.Contains(k)) || (facts && columns.Length != allowed.Length))
            throw new ContractException("columns");
        JsonNode Row(JsonElement row)
        {
            if (facts && row.ValueKind == JsonValueKind.String) return JsonValue.Create(row.GetString())!;
            if (row.GetArrayLength() != columns.Length) throw new ContractException("row");
            var obj = new JsonObject();
            for (int i = 0; i < columns.Length; i++)
                if (facts || row[i].ValueKind != JsonValueKind.Null) obj.Add(columns[i]!, JsonNode.Parse(row[i].GetRawText()));
            return obj;
        }
        var rows = table.GetProperty("rows");
        if (!facts) return new JsonArray(rows.EnumerateArray().Select(Row).ToArray());
        var result = new JsonObject();
        foreach (var p in rows.EnumerateObject()) result.Add(p.Name, Row(p.Value));
        return result;
    }
}
