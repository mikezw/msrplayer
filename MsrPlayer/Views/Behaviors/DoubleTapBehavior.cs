using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace MsrPlayer.Views.Behaviors;

/// <summary>
/// Bridges Avalonia's DoubleTapped event to an ICommand so row interactions stay in view models.
/// </summary>
public class DoubleTapBehavior
{
    public static readonly AttachedProperty<ICommand?> DoubleTapCommandProperty =
        AvaloniaProperty.RegisterAttached<DoubleTapBehavior, Control, ICommand?>(
            "DoubleTapCommand",
            defaultValue: null);

    static DoubleTapBehavior()
    {
        DoubleTapCommandProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            control.DoubleTapped -= OnDoubleTapped;

            if (change.NewValue is ICommand)
            {
                control.DoubleTapped += OnDoubleTapped;
            }
        });
    }

    public static void SetDoubleTapCommand(Control control, ICommand? value)
    {
        control.SetValue(DoubleTapCommandProperty, value);
    }

    public static ICommand? GetDoubleTapCommand(Control control)
    {
        return control.GetValue(DoubleTapCommandProperty);
    }

    private static void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Handled ||
            sender is not Control control ||
            GetDoubleTapCommand(control) is not { } command ||
            !command.CanExecute(control.DataContext))
        {
            return;
        }

        command.Execute(control.DataContext);
        e.Handled = true;
    }
}
