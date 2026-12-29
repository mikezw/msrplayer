using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace MsrPlayer.Styles;

public partial class TrayMenuTheme : ResourceDictionary
{
    public TrayMenuTheme()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
