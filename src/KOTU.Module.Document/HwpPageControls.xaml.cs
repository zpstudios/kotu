using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KOTU.Module.Document;

internal interface IOfficePageNavigation
{
    event Action? StateChanged;
    int PageCount { get; }
    int PageIndex { get; }
    bool IsPagePending { get; }
    PdfFitMode FitMode { get; }
    void ApplyFit(PdfFitMode mode);
    void ReapplyFit();
    void MovePage(int step);
}

public sealed partial class HwpPageControls : UserControl
{
    private IOfficePageNavigation? _pane;
    private Action? _pointerCommand;

    public HwpPageControls()
    {
        InitializeComponent();
        Fit.Selected += mode => _pane?.ApplyFit(mode);
        Fit.Reapplied += () => _pane?.ReapplyFit();
        Fit.RegisterHotkeys(this);
        RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => Refresh());
    }

    internal void RegisterPointerCommand(Action command)
    {
        _pointerCommand = command;
        Fit.RegisterPointerCommand(command);
    }

    internal void Attach(IOfficePageNavigation pane)
    {
        Detach();
        _pane = pane;
        pane.StateChanged += Refresh;
        Refresh();
    }

    internal void Detach()
    {
        if (_pane is { } pane) pane.StateChanged -= Refresh;
        _pane = null;
        Refresh();
    }

    private void Refresh()
    {
        var pane = _pane;
        var ready = pane is { PageCount: > 0 } && Visibility == Visibility.Visible;
        Fit.Show(ready ? pane!.FitMode : null, allowHeight: ready);
        Position.Text = ready ? $"{pane!.PageIndex + 1} / {pane.PageCount}" : "";
        Previous.IsEnabled = ready && !pane!.IsPagePending && pane.PageIndex > 0;
        Next.IsEnabled = ready && !pane!.IsPagePending && pane.PageIndex + 1 < pane.PageCount;
    }

    private void PreviousClicked(object sender, RoutedEventArgs e) => MovePage(Previous, -1);
    private void NextClicked(object sender, RoutedEventArgs e) => MovePage(Next, 1);

    private void MovePage(Button button, int step)
    {
        // 이동 중 두 버튼이 꺼지면서 Fit으로 초점이 옮겨지기 전에 클릭 방식을 기억한다.
        var pointer = button.FocusState == FocusState.Pointer;
        _pane?.MovePage(step);
        if (pointer) _pointerCommand?.Invoke();
    }
}
