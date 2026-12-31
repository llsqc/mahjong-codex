using System.Diagnostics;
using MahjongCodex.Domain.Validation;

const string Key = "MAHJONG_VALIDATION_TITLE", Title = "Synthetic tile table";
static void Authorize(string? value) => Environment.SetEnvironmentVariable(Key, value, EnvironmentVariableTarget.Process);
int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new InvalidOperationException(name);
    checks++;
}

var target = new Target(23, 701, 45501, -1600, 82, 3, 2, 144, 1920, 1080);
var valid = new WindowInfo(target, @"D:\Library\steamapps\common\Test\Jantama_MahjongSoul.exe",
    Title, "UnityWndClass", true, false, false, 8, 123);
var area = new NativeWindows.Rect { Left = -1920, Top = 0, Right = 0, Bottom = 1080 };
Check(NativeWindows.Fits(area, -1920, 0, 1920, 1080), "negative monitor exact edges");
Check(!NativeWindows.Fits(area, -1919, 0, 1920, 1080), "straddles monitors");
Check(!NativeWindows.Fits(area, -1920, 1, 1920, 1080), "partly outside bottom");
Check(!NativeWindows.Fits(area, int.MaxValue, 0, 2, 2), "overflow");
Check(!NativeWindows.Overlaps(target, new() { Left = -1597, Right = 0, Top = 81, Bottom = 85 }), "touch");
Check(NativeWindows.Overlaps(target, new() { Left = -1598, Right = 0, Top = 83, Bottom = 85 }), "one pixel cover");
var mock = new Synthetic(valid);
var feed = new WindowFeed(mock);
Pixels? Grab() => feed.Grab(target, default);
void Discover() => Check(feed.Find().SequenceEqual([target]), "find expected target");

foreach (string? rejected in new string?[] { null, "", " ", "?\n", "table*", "table?", "[x]", " title",
    "title ", "ti\ttle", new('a', 511) })
{
    Authorize(rejected);
    Check(feed.Find().Length == 0 && mock.Lists == 0 && mock.Inspections == 0, "zero probes");
}
Authorize(Title);
Check(Grab() == null && mock.Inspections == 0, "explicit discovery");
Discover();
Check(feed.Grab(target with { X = -1500 }, default) == null && mock.Reads == 0, "forged");
var image = Grab();
Check(image is { Width: 3, Height: 2 } &&
    image.Bgr.SequenceEqual(Enumerable.Range(1, 18).Select(x => (byte)x)), "packed top-down BGR");
image!.Bgr[0] = 100;
Check(Grab()?.Bgr[0] == 1 && mock.Last == target && mock.Inspections == 5, "owned copy and both checks");
var second = valid with { Target = target with { Handle = 24, Pid = 702 } };
mock.Other = second;
Check(feed.Find().SequenceEqual([target, second.Target]) && feed.Grab(second.Target, default) != null &&
      mock.Last == second.Target, "explicit second choice");
mock.Other = null;
Discover();
Check(feed.Grab(second.Target, default) == null, "old selection removed");
Console.WriteLine($"authorization and packing PASS {checks}");

WindowInfo?[] invalid = [
    null, valid with { Visible = false }, valid with { Minimized = true }, valid with { Obscured = true },
    valid with { Target = target with { Handle = 88 } }, valid with { Target = target with { Pid = 0 } },
    valid with { Target = target with { Revision = 0 } }, valid with { Monitor = 0 }, valid with { ThreadId = 0 },
    valid with { Title = Title.ToLowerInvariant() }, valid with { Title = Title + "!" },
    valid with { Title = "" }, valid with { ClassName = "Other" },
    valid with { Path = @"\\host\steamapps\common\Test\Jantama_MahjongSoul.exe" },
    valid with { Path = @"D:\steamapps\common\..\Jantama_MahjongSoul.exe" },
    valid with { Path = @"D:\steamapps\common\Test\Other.exe" },
    valid with { Path = @"D:\steamapps\common\Test\Jantama_MahjongSoul.exe.old" },
    valid with { Path = @"D:\Game\Jantama_MahjongSoul.exe" },
    valid with { Target = target with { Dpi = 0 } }, valid with { Target = target with { Width = 0 } },
    valid with { Target = target with { Height = -1 } }, valid with { Target = target with { MonitorWidth = 2 } },
    valid with { Target = target with { Width = int.MaxValue, Height = int.MaxValue } }
];
foreach (var info in invalid)
{
    mock.Current = info;
    Check(feed.Find().Length == 0, "invalid candidate");
}
WindowInfo[] changed = [
    valid with { Monitor = 99 }, valid with { ThreadId = 456 },
    valid with { Path = @"E:\steamapps\common\Test\Jantama_MahjongSoul.exe" },
    valid with { Target = target with { Pid = 704 } }, valid with { Target = target with { Revision = 45502 } },
    valid with { Target = target with { X = 0 } }, valid with { Target = target with { Y = 0 } },
    valid with { Target = target with { Width = 4 } }, valid with { Target = target with { Height = 3 } },
    valid with { Target = target with { Dpi = 120 } }, valid with { Target = target with { MonitorHeight = 1200 } }
];
mock.Current = valid;
Discover();
foreach (var info in invalid.Concat(changed))
{
    int reads = mock.Reads;
    mock.Current = info;
    Check(Grab() == null && mock.Reads == reads, "reject before capture");
    mock.Current = valid;
    mock.During = () => mock.Current = info;
    Check(Grab() == null && mock.Reads == reads + 1, "reject after capture");
    mock.Current = valid;
}
mock.During = null;
foreach (var title in new[] { null, "another" })
{
    int calls = mock.Inspections;
    Authorize(title);
    Check(Grab() == null && mock.Inspections == calls, "revocation before capture");
    Authorize(Title);
    mock.During = () => Authorize(title);
    Check(Grab() == null, "revocation during capture");
    Authorize(Title);
}
mock.During = () => feed.Find();
Check(Grab() == null, "concurrent rediscovery");
mock.During = null;
Console.WriteLine($"rejected {invalid.Length} discovery cases, {invalid.Length + changed.Length} pre/post pairs");

var original = mock.Bytes;
foreach (var data in new byte[]?[] { null, [], new byte[23], new byte[24], new byte[25],
    [.. Enumerable.Repeat((byte)4, 24)], [.. Enumerable.Range(0, 24).Select(i => (byte)(i % 4 == 3 ? i : 0))] })
{
    mock.Bytes = data;
    Check(Grab() == null, "invalid frame");
}
mock.Bytes = original;
mock.During = () => throw new IOException();
Check(Grab() == null, "capture fault");
mock.During = null;
mock.Fault = true;
Check(Grab() == null && feed.Find().Length == 0, "inspection fault");
mock.Fault = false;
Check(Grab() == null, "no old choices after failed discovery");
Discover();

using var cancel = new CancellationTokenSource();
mock.During = cancel.Cancel;
try { feed.Grab(target, cancel.Token); throw new Exception("missed cancellation"); }
catch (OperationCanceledException) { checks++; }
try { feed.Grab(target, cancel.Token); throw new Exception("missed pre-cancellation"); }
catch (OperationCanceledException) { checks++; }
mock.During = null;
Check(SpinWait.SpinUntil(() => Grab() != null, 2000), "recovery after cancellation");

using var release = new ManualResetEventSlim(false);
mock.During = () => release.Wait(5000);
var watch = Stopwatch.StartNew();
int before = mock.Reads;
try
{
    Check(Grab() == null && watch.ElapsedMilliseconds is >= 800 and < 4000, "bounded wait");
    Check(Grab() == null && mock.Reads == before + 1, "no second pending capture");
}
finally { mock.During = null; release.Set(); }
Check(SpinWait.SpinUntil(() => Grab() != null, 2000), "recovery after timeout");
Authorize(null);
Console.WriteLine($"PASS {checks} synthetic checks, no native API calls");

sealed class Synthetic(WindowInfo seed) : IWindowApi
{
    private readonly nint handleId = seed.Target.Handle;
    public WindowInfo? Current = seed, Other;
    public int Lists, Reads, Inspections;
    public Target? Last;
    public bool Fault;
    public Action? During;
    public byte[]? Bytes = [1,2,3,255,4,5,6,255,7,8,9,255,10,11,12,0,13,14,15,0,16,17,18,0];
    public nint[] Enumerate()
    {
        Lists++;
        return Other is null ? [0, handleId, handleId] : [handleId, Other.Target.Handle];
    }
    public WindowInfo? Inspect(nint handle)
    {
        Inspections++;
        if (Fault) throw new IOException();
        return handle == handleId ? Current : Other;
    }
    public byte[]? Capture(Target target, CancellationToken token)
    {
        Last = target;
        Reads++;
        During?.Invoke();
        return Bytes;
    }
}
