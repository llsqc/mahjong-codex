namespace MahjongCodex.App.Demo;

public static class DemoStartup
{
    public static string? DirectoryFor(string baseDirectory)
    {
        var path = System.IO.Path.Combine(baseDirectory, "demo-v1");
        return System.IO.Directory.Exists(path) ? path : null;
    }
}
