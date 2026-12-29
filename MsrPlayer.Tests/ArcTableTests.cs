using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MsrPlayer.Views.Controls;
using TKCode.Arc;

namespace MsrPlayer.Tests;

public class ArcTableTests
{
    [AvaloniaFact]
    public void ArcTable_DisablesHorizontalScrollingAfterTemplateApplied()
    {
        var table = new ArcTable();
        var window = new Window { Width = 900, Height = 500, Content = table };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var scroller = table.GetVisualDescendants().OfType<ScrollViewer>()
            .SingleOrDefault(viewer => viewer.Name == Table.ScrollViewerPart);

        Assert.NotNull(scroller);
        Assert.Equal(ScrollBarVisibility.Disabled, scroller!.HorizontalScrollBarVisibility);
        window.Close();
    }
}
