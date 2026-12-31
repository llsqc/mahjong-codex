using System.Windows;

namespace MahjongCodex.Desktop;

public partial class SettingsWindow : Window
{
    public StartSelection? Selection { get; private set; }

    public SettingsWindow(SettingsViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }

    private void Confirm(object sender, RoutedEventArgs e)
    {
        try
        {
            Selection = ((SettingsViewModel)DataContext).Confirm();
            DialogResult = true;
        }
        catch (SettingsException ex)
        {
            Error.Text = ex.Message switch
            {
                "select_source" => "请选择牌局来源",
                "select_format" => "请选择赛制",
                "invalid_timeout" => "时限应为 1 到 5000 的整数",
                _ => "请检查本地路径及偏好设置"
            };
        }
    }
}
