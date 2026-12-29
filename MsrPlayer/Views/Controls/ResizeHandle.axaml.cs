using System;
using Avalonia.Controls;
using Avalonia.Input;

namespace MsrPlayer.Views.Controls;

public partial class ResizeHandle : UserControl
{
    private PointerPoint? _lastPoint;
    private bool _isDragging;

    public ResizeHandle()
    {
        InitializeComponent();
    }

    public event EventHandler<double>? Resized;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _isDragging = true;
        _lastPoint = e.GetCurrentPoint(this);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        if (!_isDragging || _lastPoint is not { } lastPoint)
        {
            return;
        }

        var currentPoint = e.GetCurrentPoint(this);
        var delta = currentPoint.Position.X - lastPoint.Position.X;
        if (Math.Abs(delta) < 0.5)
        {
            return;
        }

        _lastPoint = currentPoint;
        Resized?.Invoke(this, delta);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (!_isDragging)
        {
            return;
        }

        _isDragging = false;
        _lastPoint = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _isDragging = false;
        _lastPoint = null;
    }
}
