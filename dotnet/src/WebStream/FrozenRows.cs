using System.Security.Cryptography;
using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebStream;

/// <summary>Reads just one authenticated synthetic game. No discovery or live fallback.</summary>
public static class FrozenRows
{
    // Frozen in demo-01..20 order from App/DemoLibrary/Manifest.cs. WebStream cannot reference App.
    private static readonly string[] Sha256 =
    [
        "E4EE2E7917F60495C111C02983F7BAD19A0C0C1F90C056943C34830F23B42141",
        "FBB73B630C74E774CA91455A0E58293F255CBDCF57D51C05A158249B48068C83",
        "590F11EDBF1D31364F7E9F9E2576BAFC352E8455A21A989747A1D805B79E4476",
        "4EAFC705D86CC3761182FD8202ADB1FE9A70C59DC3085BDF7DC8E9CC4CF203B9",
        "ED855D432B9C2AB773BAB8691FDFBAE2E691F395574FE4AC9182E3BF737B8041",
        "B56D99243C5DD6431997D3FC117B1652FE29D976D96BFC0780E467A992B7DFC2",
        "FF098C9876A81C4F89605BB93F8C85FF5FAC41A0762A5DCDE09C7332CD6499AF",
        "A1AFF4BBAACD94B1EDF374EEDAD9F7EF1C2ECEEE294B13E4791C6DA451999804",
        "BDAE5661B58926A8C1FF370FE8DA950F1FF76C875A676AD03928A1C9A39D507A",
        "437F8EE9EC0A85203D5B766CE8A40BFE6F0D2F36C90A8CE49DC2EAA8AAC3208C",
        "AF083F18D2F2DDB314A25FD161F0A59ED7DBC5A9C89DD1CC7C4C198FDF404062",
        "B9AB5AACFB442CF5B0A06FE937F838B2088FD708AC7C3AAE38B3A9DB9CD8709E",
        "010DBA740C1B3CF58A8B9650EFA025ECF4122A9DE008FC3BDB3A177179DA1AAD",
        "190541D3208B3E7C5E7DD221E564F1742153E349C0EC51A820E8F02C071011E2",
        "E407D44FCF44C904CB7E3342AAB1AE9E31AF4EAC0A874C783D3B11346F90EAC8",
        "CECB30AA26359502F12E397DF05C7C1F9F57276514C5CE562974B75D0662691A",
        "5D3D7F7538946EDA0DAFBA7B7786BCF364544924B1A81364605122111B596B5D",
        "B35D7DB2ABA90826964BBD0F2FDAD367511D45EBE19419AD05A6F52921C55DF6",
        "03F091ED3A24C5116C8C2314CF54F6202C38180719AE582F8762054CF06712ED",
        "261A601EFEAC7596BE5A3B98F44D847736957B5B540661C2849AB74E6E2C271C",
    ];

    public static IEnumerable<WebRow> Read(string directory, string matchId, IClock clock, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(clock);
        if (matchId is not ['d', 'e', 'm', 'o', '-', >= '0' and <= '9', >= '0' and <= '9'])
            throw new ArgumentException("demo_id");
        int number = (matchId[5] - '0') * 10 + matchId[6] - '0';
        if (number < 1 || number > Sha256.Length) throw new ArgumentException("demo_id");

        byte[] bytes = SessionFile.ReadDemo(directory, number, token);
        token.ThrowIfCancellationRequested();
        if (Convert.ToHexString(SHA256.HashData(bytes)) != Sha256[number - 1])
            throw new InvalidDataException("demo_hash");

        using var doc = JsonDocument.Parse(bytes);
        long seq = 0;
        foreach (var e in doc.RootElement.GetProperty("events").EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            if (e.TryGetProperty("annotations", out _)) throw new InvalidDataException("record_sidecar");
            yield return new(RowKind.MjaiEvent, 1, ++seq, clock.Now, true,
                JsonSerializer.SerializeToElement(new { kind = "mjai_event", @event = e }));
        }
        token.ThrowIfCancellationRequested();
    }
}

internal sealed partial class SessionFile
{
    // Reuse Selection's no-follow handles and pinned parents, without scanning any siblings.
    internal static byte[] ReadDemo(string directory, int number, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (number is < 1 or > 20 || string.IsNullOrWhiteSpace(directory) ||
            !Path.IsPathFullyQualified(directory) || !char.IsAsciiLetter(directory[0]) || directory[1] != ':')
            throw new ArgumentException("demo_directory");
        string root = Path.TrimEndingDirectorySeparator(directory.Replace('/', '\\'));
        if (!root[3..].Split('\\').All(Safe) || Path.GetFileName(root) != "demo-v1")
            throw new ArgumentException("demo_directory");

        using var parents = new Parents();
        parents.Pin(root, null, token);
        string path = Path.Combine(root, FormattableString.Invariant($"demo-{number:00}.json"));
        using var handle = Inspect(path, false, true, out _);
        using var stream = new FileStream(handle, FileAccess.Read);
        long length = stream.Length;
        if (length is <= 0 or > 100_000) throw new InvalidDataException("demo_size");
        byte[] bytes = new byte[length];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new InvalidDataException("demo_size");
        return bytes;
    }
}
