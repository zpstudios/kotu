using KOTU.Input;
using KOTU.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace KOTU.Module.Document;

public sealed partial class DocumentFitControls : UserControl
{
    private const VirtualKey FitKey = VirtualKey.F;
    private const VirtualKey OriginalKey = VirtualKey.A;
    internal event Action<PdfFitMode>? Selected;
    internal event Action? Reapplied;
    private Action? _pointerCommand;
    private bool _pointerChoice;

    public DocumentFitControls()
    {
        InitializeComponent();
        FitIcons.ConfigureMenu(OriginalItem, ContainItem, WidthItem, HeightItem);
        Show(null, allowHeight: false);
    }

    internal void RegisterPointerCommand(Action command)
    {
        _pointerCommand = command;
        if (FitOptionsButton.Flyout is not { } flyout) return;
        flyout.Closed += (_, _) =>
        {
            if (!_pointerChoice) return;
            _pointerChoice = false;
            if (XamlRoot is { } root && ReferenceEquals(FocusManager.GetFocusedElement(root), FitOptionsButton))
                command();
        };
    }

    internal void RegisterHotkeys(UIElement scope)
    {
        HotkeySupport.Register(scope, FitButton, FitKey, () => Reapplied?.Invoke());
        HotkeySupport.Register(scope, FitButton, OriginalKey, () => Selected?.Invoke(PdfFitMode.ActualSize));
    }

    internal void Show(PdfFitMode? mode, bool allowHeight)
    {
        FitButton.IsEnabled = FitOptionsButton.IsEnabled = mode.HasValue;
        HeightItem.IsEnabled = allowHeight;
        var (kind, tip) = mode switch
        {
            PdfFitMode.ActualSize => (ToolbarIconKind.OriginalRatio, "Original size"),
            PdfFitMode.FitWidth => (ToolbarIconKind.FitWidth, "Fit width"),
            PdfFitMode.FitHeight => (ToolbarIconKind.FitHeight, "Fit height"),
            _ => (ToolbarIconKind.FitContain, "Contain - the whole page fits, never enlarged"),
        };
        FitButton.Content = ToolbarIcons.Build(kind);
        ToolTipService.SetToolTip(FitButton, mode.HasValue
            ? $"{HotkeySupport.Tip(tip, FitKey)} · {HotkeySupport.Tip("Original", OriginalKey)}"
            : "No document open");
        ToolTipService.SetToolTip(FitOptionsButton, mode.HasValue ? "Fit options" : "No document open");
    }

    private void Reapply(object sender, RoutedEventArgs e)
    {
        Reapplied?.Invoke();
        if (FitButton.FocusState == FocusState.Pointer) _pointerCommand?.Invoke();
    }

    private void Choose(object sender, RoutedEventArgs e)
    {
        _pointerChoice = _pointerCommand is not null && sender is Control { FocusState: FocusState.Pointer };
        Selected?.Invoke(ReferenceEquals(sender, OriginalItem) ? PdfFitMode.ActualSize :
            ReferenceEquals(sender, WidthItem) ? PdfFitMode.FitWidth :
            ReferenceEquals(sender, HeightItem) ? PdfFitMode.FitHeight : PdfFitMode.Contain);
    }
}
