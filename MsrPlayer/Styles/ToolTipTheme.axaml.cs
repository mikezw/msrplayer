using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace MsrPlayer.Styles;

public partial class ToolTipTheme : ResourceDictionary
{
    public ToolTipTheme()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
