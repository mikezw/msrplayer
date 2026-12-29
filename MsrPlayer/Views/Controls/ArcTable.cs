using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using TKCode.Arc;

namespace MsrPlayer.Views.Controls;

/// <summary>
/// Arc Table with horizontal scrolling disabled. The app's responsive layout keeps
/// the table above Arc's 620px compact breakpoint, so a horizontal bar only steals
 /// vertical space and makes the row template jitter when the vertical bar appears.
/// </summary>
public class ArcTable : Table
{
    protected override Type StyleKeyOverride => typeof(Table);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<ScrollViewer>(ScrollViewerPart) is { } scrollViewer)
        {
            scrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        }
    }

}
