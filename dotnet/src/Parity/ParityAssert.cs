using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace MahjongCodex.Parity;

public sealed record Difference(string Path, string Expected, string Actual);

public sealed class ParityException(string caseId, Difference difference)
    : Exception($"{caseId} {difference.Path}: expected {difference.Expected}, actual {difference.Actual}")
{
    public string CaseId => caseId;
    public Difference Difference => difference;
}

public static class ParityAssert
{
    public static void Equal(string caseId, JsonElement expected, JsonElement actual)
    {
        if (FirstDifference(expected, actual) is { } difference)
            throw new ParityException(caseId, difference);
    }

    public static Difference? FirstDifference(JsonElement expected, JsonElement actual) =>
        Compare(JsonElement.Parse(Normalize(expected)), JsonElement.Parse(Normalize(actual)), "$");

    // Only explicitly declared sets are sorted. Project enums to their wire values before serialization.
    public static T[] SortedSetValues<T>(IReadOnlySet<T> values) =>
        values.Order(typeof(T) == typeof(string)
            ? (IComparer<T>)(object)StringComparer.Ordinal : Comparer<T>.Default).ToArray();

    public static string Normalize(JsonElement value) => Normalize(value, "$");

    private static string Normalize(JsonElement value, string path)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                var fields = new SortedDictionary<string, string>(StringComparer.Ordinal);
                foreach (var field in value.EnumerateObject())
                {
                    var child = Child(path, field.Name);
                    if (!fields.TryAdd(field.Name, Normalize(field.Value, child)))
                        throw new JsonException($"Duplicate property at {child}");
                }
                return "{" + string.Join(",", fields.Select(p => JsonSerializer.Serialize(p.Key) + ":" + p.Value)) + "}";
            case JsonValueKind.Array:
                return "[" + string.Join(",", value.EnumerateArray().Select((v, i) =>
                    Normalize(v, FormattableString.Invariant($"{path}[{i}]")))) + "]";
            case JsonValueKind.String:
                return JsonSerializer.Serialize(value.GetString());
            case JsonValueKind.Number:
                return Number(value.GetRawText());
            case JsonValueKind.Undefined:
                throw new JsonException($"Undefined value at {path}");
            default:
                return value.GetRawText();
        }
    }

    // Exact decimal coefficient and exponent. Never round through double or expand a huge exponent.
    private static string Number(string raw)
    {
        var parts = raw.Split('e', 'E');
        var mantissa = parts[0].TrimStart('-');
        var point = mantissa.IndexOf('.');
        var digits = mantissa.Replace(".", "").TrimStart('0');
        if (digits.Length == 0) return "0";
        var coefficient = digits.TrimEnd('0');
        var exponent = parts.Length == 1 ? BigInteger.Zero : BigInteger.Parse(parts[1], CultureInfo.InvariantCulture);
        if (point >= 0) exponent -= mantissa.Length - point - 1;
        exponent += digits.Length - coefficient.Length;
        var sign = raw[0] == '-' ? "-" : "";
        if (exponent >= 0 && exponent <= 20)
            return sign + coefficient + new string('0', (int)exponent);
        return sign + coefficient + "e" + exponent.ToString(CultureInfo.InvariantCulture);
    }

    private static string Child(string path, string key) =>
        key.Length > 0 && !char.IsAsciiDigit(key[0]) && key.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
            ? path + "." + key : path + "[" + JsonSerializer.Serialize(key) + "]";

    private static string Display(JsonElement value) =>
        value.ValueKind == JsonValueKind.Undefined ? "<missing>" : value.GetRawText();

    private static Difference? Compare(JsonElement left, JsonElement right, string path)
    {
        if (left.ValueKind == right.ValueKind)
        {
            if (left.ValueKind == JsonValueKind.Object)
            {
                var keys = left.EnumerateObject().Select(p => p.Name)
                    .Union(right.EnumerateObject().Select(p => p.Name), StringComparer.Ordinal);
                foreach (var key in keys.Order(StringComparer.Ordinal))
                {
                    left.TryGetProperty(key, out var a);
                    right.TryGetProperty(key, out var b);
                    if (Compare(a, b, Child(path, key)) is { } diff) return diff;
                }
                return null;
            }
            if (left.ValueKind == JsonValueKind.Array)
            {
                var a = left.EnumerateArray();
                var b = right.EnumerateArray();
                for (int i = 0; ; i++)
                {
                    bool hasLeft = a.MoveNext(), hasRight = b.MoveNext();
                    if (!hasLeft && !hasRight) return null;
                    if (Compare(hasLeft ? a.Current : default, hasRight ? b.Current : default,
                        FormattableString.Invariant($"{path}[{i}]")) is { } diff) return diff;
                }
            }
            if (left.GetRawText() == right.GetRawText()) return null;
        }
        return new(path, Display(left), Display(right));
    }
}
