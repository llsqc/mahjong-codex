using System.Diagnostics;
using System.Text;
using MahjongCodex.Domain;

namespace MahjongCodex.Codex.Transport;

// Describes the command only. The trusted host supplies verified local paths and
// owns authorization, startup and failure cleanup until StdioTransport takes over.
public sealed record CodexLaunch(string Executable, string WorkingDirectory)
{
    private static bool LocalPath(string path) =>
        !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path) &&
        char.IsAsciiLetter(path[0]) && path[1] == ':' && !path.AsSpan(2).Contains(':') &&
        path.IndexOfAny(Path.GetInvalidPathChars()) < 0;

    public ProcessStartInfo CreateStartInfo(bool authorized = false)
    {
        if (!authorized || !LocalPath(Executable) || !LocalPath(WorkingDirectory) ||
            !string.Equals(Path.GetFileName(Executable), "codex.exe", StringComparison.OrdinalIgnoreCase))
            throw new CodexFailure(AdapterFailure.Unsupported, "launch_denied");

        var info = new ProcessStartInfo(Executable)
        {
            WorkingDirectory = WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            ArgumentList =
            {
                "app-server", "--stdio",
                "-c", "model_provider=\"openai\"",
                "-c", "web_search=\"disabled\"",
                "-c", "project_doc_max_bytes=0",
                "-c", "mcp_servers={}"
            }
        };
        info.Environment.Clear();
        info.Environment["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        foreach (var feature in new[] { "apps", "plugins", "hooks", "shell_tool", "unified_exec",
            "multi_agent", "shell_snapshot", "browser_use", "browser_use_external", "computer_use" })
        {
            info.ArgumentList.Add("--disable");
            info.ArgumentList.Add(feature);
        }
        return info;
    }
}
