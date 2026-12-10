using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KOTU.App;

/// <summary>
/// Flyouts are separate visual trees, so they do not inherit RootLayout's transform.
/// This opt-in keeps the native presenter template and scales its content in layout.
/// ComboBox popups already inherit their owner's transform and never opt in here.
/// </summary>
public sealed class PopupScale : DependencyObject
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(PopupScale), new PropertyMetadata(false, OnEnabledChanged));

    public static bool GetEnabled(DependencyObject target) => (bool)target.GetValue(EnabledProperty);
    public static void SetEnabled(DependencyObject target, bool value) => target.SetValue(EnabledProperty, value);

    // Window.Content is held for the window lifetime. Keying on that element also
    // avoids depending on the lifetime of a temporary native XamlRoot projection.
    private static readonly ConditionalWeakTable<UIElement, RootScale> Roots = new();
    private static readonly ConditionalWeakTable<Control, PresenterState> Presenters = new();

    internal sealed class RootScale
    {
        internal double Factor = 1;
        internal event Action? Changed;
        internal void Set(double factor)
        {
            if (Math.Abs(Factor - factor) < 0.000001) return;
            Factor = factor;
            Changed?.Invoke();
        }
    }

    internal static RootScale? ForRoot(XamlRoot? root) => root?.Content is { } content
        ? Roots.GetValue(content, _ => new RootScale()) : null;
    internal static void SetRootFactor(XamlRoot root, double factor) => ForRoot(root)?.Set(factor);

    private static void OnEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not (FlyoutPresenter or MenuFlyoutPresenter)) return;
        var presenter = (Control)sender;
        if ((bool)args.NewValue) Presenters.GetValue(presenter, element => new PresenterState(element)).Enable();
        else if (Presenters.TryGetValue(presenter, out var state)) state.Disable();
    }

    private sealed class PresenterState
    {
        private readonly Control _presenter;
        private readonly List<Metric> _metrics = [];
        private RootScale? _root;
        private PopupScalePanel? _contentPanel;
        private ContentPresenter? _contentHost;
        private long? _contentToken;
        private bool _enabled, _wrapping;

        internal PresenterState(Control presenter) => _presenter = presenter;

        internal void Enable()
        {
            if (_enabled) return;
            _enabled = true;
            _presenter.Loaded += Loaded;
            _presenter.Unloaded += Unloaded;
            if (_presenter is FlyoutPresenter flyout)
            {
                _contentToken = flyout.RegisterPropertyChangedCallback(ContentControl.ContentProperty, (_, _) => WrapContent());
                WrapContent();
            }
            if (_presenter.IsLoaded) Attach();
        }

        internal void Disable()
        {
            if (!_enabled) return;
            _enabled = false;
            Detach();
            _presenter.Loaded -= Loaded;
            _presenter.Unloaded -= Unloaded;
            if (_contentToken is { } token)
            {
                _presenter.UnregisterPropertyChangedCallback(ContentControl.ContentProperty, token);
                _contentToken = null;
            }
            if (_presenter is FlyoutPresenter flyout && ReferenceEquals(flyout.Content, _contentPanel))
            {
                var content = _contentHost?.Content;
                flyout.Content = null;
                if (_contentHost is not null) _contentHost.Content = null;
                flyout.Content = content;
            }
            _contentPanel = null;
            _contentHost = null;
        }

        private void WrapContent()
        {
            if (_wrapping || !_enabled || _presenter is not FlyoutPresenter flyout ||
                ReferenceEquals(flyout.Content, _contentPanel)) return;
            _wrapping = true;
            try
            {
                var content = flyout.Content;
                // Release both possible old parents before reusing caller-owned content.
                flyout.Content = null;
                if (_contentHost is not null) _contentHost.Content = null;
                _contentPanel = null;
                _contentHost = null;
                if (content is null) return;
                _contentHost = new ContentPresenter { Content = content };
                _contentPanel = new PopupScalePanel();
                _contentPanel.Children.Add(_contentHost);
                flyout.Content = _contentPanel;
            }
            finally { _wrapping = false; }
        }

        private void Loaded(object sender, RoutedEventArgs args) => Attach();
        private void Unloaded(object sender, RoutedEventArgs args) => Detach();

        private void Attach()
        {
            Detach();
            _root = ForRoot(_presenter.XamlRoot);
            Capture(FrameworkElement.MinWidthProperty);
            Capture(FrameworkElement.MinHeightProperty);
            // Native placement can constrain these to the available viewport. Keep
            // MaxWidth/MaxHeight in physical layout units and let its ScrollViewer
            // consume our scaled content extent rather than enlarging the limit.
            Capture(FrameworkElement.MarginProperty);
            Capture(Control.PaddingProperty);
            Capture(Control.BorderThicknessProperty);
            Capture(Control.CornerRadiusProperty);
            if (_root is not null) _root.Changed += Apply;
            Apply();
        }

        private void Capture(DependencyProperty property) => _metrics.Add(new Metric(
            property, _presenter.ReadLocalValue(property), _presenter.GetValue(property)));

        private void Apply()
        {
            var factor = _root?.Factor ?? 1;
            foreach (var metric in _metrics)
            {
                if (factor == 1) Restore(metric);
                else _presenter.SetValue(metric.Property, metric.Value switch
                {
                    double value => value * factor,
                    Thickness value => new Thickness(value.Left * factor, value.Top * factor, value.Right * factor, value.Bottom * factor),
                    CornerRadius value => new CornerRadius(value.TopLeft * factor, value.TopRight * factor, value.BottomRight * factor, value.BottomLeft * factor),
                    _ => metric.Value
                });
            }
        }

        private void Detach()
        {
            if (_root is not null) _root.Changed -= Apply;
            _root = null;
            foreach (var metric in _metrics) Restore(metric);
            _metrics.Clear();
        }

        private void Restore(Metric metric)
        {
            if (ReferenceEquals(metric.LocalValue, DependencyProperty.UnsetValue)) _presenter.ClearValue(metric.Property);
            else _presenter.SetValue(metric.Property, metric.LocalValue);
        }

        private sealed record Metric(DependencyProperty Property, object LocalValue, object Value);
    }
}
