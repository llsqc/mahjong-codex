using System.Windows.Input;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.Desktop.Preferences;

// UI-thread only. A null lease means the key was unavailable.
public interface IHotkeyRegistrar
{
    IDisposable? Register(string key, System.Action invoke);
}

public sealed class PreferenceHotkeys : IDisposable
{
    private readonly List<IDisposable> leases = [];
    private bool active;

    public PreferenceHotkeys(IHotkeyRegistrar registrar, DisplayPreferences preferences,
        DisplayCommands commands, Func<bool> isCurrent)
    {
        ArgumentNullException.ThrowIfNull(isCurrent);
        var keys = PreferenceRules.Keys(preferences);
        try
        {
            Bind(keys.ToggleLayoutKey, commands.ToggleLayout);
            Bind(keys.ToggleVisibilityKey, commands.ToggleVisibility);
            Bind(keys.HideKey, commands.Hide);
            active = true;
        }
        catch
        {
            Dispose();
            throw;
        }

        void Bind(string key, ICommand? command)
        {
            if (command == null) return;
            var lease = registrar.Register(key, () =>
            {
                if (active && isCurrent() && command.CanExecute(null)) command.Execute(null);
            });
            leases.Add(lease ?? throw new SettingsException("key_conflict"));
        }
    }

    public void Dispose()
    {
        active = false;
        List<Exception>? failures = null;
        foreach (var lease in leases)
        {
            try { lease.Dispose(); }
            catch (Exception e) { (failures ??= []).Add(e); }
        }
        leases.Clear();
        if (failures != null) throw new AggregateException(failures);
    }
}
