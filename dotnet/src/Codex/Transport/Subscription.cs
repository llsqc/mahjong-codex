using System.Diagnostics;
using MahjongCodex.Domain;

namespace MahjongCodex.Codex.Transport;

public static class Subscription
{
    // Per-client overrides only. Never import the host environment or copy login files.
    public static DecisionClient Create(CodexLaunch launch, IClock clock, Func<Request,TimeSpan> deadline,
        bool authorized = false)
    {
        if (!authorized) throw new CodexFailure(AdapterFailure.Unsupported,"launch_denied");
        HashSet<string> disabled = new(StringComparer.Ordinal);
        void Disable(string[] servers)
        {
            foreach (var name in servers)
            {
                if (name.Length is 0 or > 128 || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')))
                    throw new CodexFailure(AdapterFailure.Unsupported,"mcp_enabled");
                disabled.Add(name);
            }
        }
        ISimulatedTransport Start()
        {
            var info = launch.CreateStartInfo(true);
            info.ArgumentList.Add("--forced-login-method");
            info.ArgumentList.Add("chatgpt");
            foreach (var name in disabled)
            {
                info.ArgumentList.Add("-c");
                info.ArgumentList.Add($"mcp_servers.{name}.enabled=false");
            }
            var child = Process.Start(info) ?? throw new IOException("launch_failed");
            try { return new StdioTransport(child); }
            catch
            {
                using (child) if (!child.HasExited) child.Kill();
                throw;
            }
        }
        return new(Start,clock,TimeProvider.System,deadline,compact:true) { DisableServers = Disable };
    }
}
