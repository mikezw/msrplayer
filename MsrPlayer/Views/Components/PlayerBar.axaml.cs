using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MsrPlayer.ViewModels;
using TKCode.Arc;

namespace MsrPlayer.Views.Components;

public partial class PlayerBar : UserControl
{
    private bool _isPointerSeeking;
    private bool _seekCommitted;

    public PlayerBar()
    {
        InitializeComponent();
    }

    private void OnProgressPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            _isPointerSeeking = true;
            _seekCommitted = false;
            viewModel.BeginUserSeek();
        }
    }

    private void OnProgressPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isPointerSeeking || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        _isPointerSeeking = false;
        if (!_seekCommitted)
        {
            _seekCommitted = true;
            viewModel.EndUserSeek(ProgressSlider.Value);
        }
    }

    private void OnProgressPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_isPointerSeeking && DataContext is MainWindowViewModel viewModel)
        {
            _isPointerSeeking = false;
            _seekCommitted = true;
            viewModel.EndUserSeek(ProgressSlider.Value);
        }
    }

    private void OnProgressValueCommitted(object? sender, SliderValueCommittedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            _seekCommitted = true;
            viewModel.EndUserSeek(e.Value);
            if (!_isPointerSeeking)
            {
                _isPointerSeeking = false;
            }
        }
    }
}
