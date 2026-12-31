using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.Desktop.Preferences;

public partial class PreferencesView : UserControl, IDisplaySink
{
    private readonly PreferenceEditor editor;

    public PreferencesView(DisplayCommands commands)
    {
        InitializeComponent();
        DataContext = editor = new(commands);
    }

    public void Present(DisplaySnapshot snapshot)
    {
        Dispatcher.VerifyAccess();
        editor.Present(snapshot);
    }

    private void Home(object sender, RoutedEventArgs e)
    {
        editor.Cancel();
        editor.Home();
    }

    private void Reset(object sender, RoutedEventArgs e) => editor.Reset();
    private void Cancel(object sender, RoutedEventArgs e) => editor.Cancel();

    private void Save(object sender, RoutedEventArgs e)
    {
        if (!editor.CanApply) return;
        if (editor.Save())
        {
            editor.Home();
            return;
        }
        if (editor.FirstError is { } field &&
            FindName("Input" + field) is FrameworkElement input)
        {
            Advanced.IsChecked = true;
            input.Focus();
            input.BringIntoView();
        }
    }

    private void OnKeyDownInPage(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) editor.Cancel();
        else if (e.Key == Key.Enter && e.OriginalSource is TextBox && editor.HasSave) Save(sender, e);
        else return;
        e.Handled = true;
    }
}
