using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace KOTU.App;

/// <summary>
/// A vertical panel whose desired size and child input bounds use the same scale.
/// MenuFlyout keeps its native item containers and ScrollViewer; a plain Flyout
/// uses one ContentPresenter child, leaving the authored content's transform alone.
/// </summary>
public sealed class PopupScalePanel : Panel
{
    // An item can move between presenters. Keep one transform owner per element,
    // so a second panel can never capture and scale the first panel's group again.
    private static readonly ConditionalWeakTable<UIElement, ChildTransform> Transforms = new();
    private static readonly ConditionalWeakTable<MenuFlyoutSubItem, SubItemLayout> SubItems = new();
    private PopupScale.RootScale? _root;

    public PopupScalePanel()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private double Factor => PopupScale.ForRoot(XamlRoot)?.Factor ?? 1;

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_root is not null) _root.Changed -= ScaleChanged;
        _root = PopupScale.ForRoot(XamlRoot);
        if (_root is not null) _root.Changed += ScaleChanged;
        InvalidateMeasure();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (_root is not null) _root.Changed -= ScaleChanged;
        _root = null;
        foreach (var child in Children)
        {
            if (child is MenuFlyoutSubItem subItem && SubItems.TryGetValue(subItem, out var layout)) layout.Restore();
            if (Transforms.TryGetValue(child, out var transform)) transform.Restore(child);
        }
    }

    private void ScaleChanged() => InvalidateMeasure();

    protected override Size MeasureOverride(Size availableSize)
    {
        var factor = Factor;
        var width = 0.0;
        var height = 0.0;
        foreach (var child in Children)
        {
            // Native cascading-menu placement transforms the row's origin but adds
            // its raw ActualWidth. Its owner must therefore have physical bounds.
            if (child is MenuFlyoutSubItem subItem &&
                SubItems.GetValue(subItem, item => new SubItemLayout(item)).Measure(availableSize.Width, factor) is { } physical)
            {
                if (Transforms.TryGetValue(child, out var previous)) previous.Restore(child);
                width = Math.Max(width, physical.Width / factor);
                height += physical.Height / factor;
                continue;
            }
            child.Measure(new Size(availableSize.Width / factor, double.PositiveInfinity));
            width = Math.Max(width, child.DesiredSize.Width);
            height += child.DesiredSize.Height;
        }
        return new Size(width * factor, height * factor);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var factor = Factor;
        var offset = 0.0;
        foreach (var child in Children)
        {
            if (child is MenuFlyoutSubItem subItem && SubItems.TryGetValue(subItem, out var layout) && layout.Active)
            {
                layout.Arrange(new Rect(0, offset, finalSize.Width, layout.DesiredSize.Height), factor);
                offset += layout.DesiredSize.Height;
                continue;
            }
            var height = child.DesiredSize.Height;
            var size = new Size(finalSize.Width / factor, height);
            child.Arrange(new Rect(0, offset, size.Width, size.Height));
            Transforms.GetValue(child, _ => new ChildTransform()).Apply(child, factor, child.RenderSize);
            offset += height * factor;
        }
        return finalSize;
    }

    private sealed class SubItemLayout
    {
        private readonly MenuFlyoutSubItem _item;
        private Grid? _root;
        private UIElement? _content;
        private object? _originalMargin;
        private Thickness _margin;
        internal bool Active => _root is not null;
        internal Size DesiredSize { get; private set; }

        internal SubItemLayout(MenuFlyoutSubItem item) => _item = item;

        internal Size? Measure(double physicalWidth, double factor)
        {
            if (factor == 1 || _item.Visibility == Visibility.Collapsed)
            {
                Restore();
                return null;
            }
            _item.ApplyTemplate();
            var root = VisualTreeHelper.GetChildrenCount(_item) == 1
                ? VisualTreeHelper.GetChild(_item, 0) as Grid : null;
            // This is the installed native template's immediate layout root, not
            // a subtree search or a replacement template. Preserve its named parts
            // and all visual states, including native narrow-padding transitions.
            if (root is not { Name: "LayoutRoot" } || root.Children.Count != 1)
            {
                Restore();
                return null;
            }
            if (!ReferenceEquals(root, _root))
            {
                Restore();
                _root = root;
                _content = root.Children[0];
                _originalMargin = root.ReadLocalValue(FrameworkElement.MarginProperty);
                _margin = root.Margin;
                _item.Unloaded += OnUnloaded;
            }
            var insetWidth = root.Padding.Left + root.Padding.Right + root.BorderThickness.Left + root.BorderThickness.Right;
            var insetHeight = root.Padding.Top + root.Padding.Bottom + root.BorderThickness.Top + root.BorderThickness.Bottom;
            var logicalWidth = Math.Max(0, physicalWidth / factor - _margin.Left - _margin.Right - insetWidth);
            _content!.Measure(new Size(logicalWidth, double.PositiveInfinity));
            DesiredSize = new Size(
                (_content.DesiredSize.Width + insetWidth + _margin.Left + _margin.Right) * factor,
                (_content.DesiredSize.Height + insetHeight + _margin.Top + _margin.Bottom) * factor);
            return DesiredSize;
        }

        internal void Arrange(Rect bounds, double factor)
        {
            if (_root is not { } root) return;
            var horizontal = UiScale.TemplateAxisMargins(bounds.Width, _margin.Left, _margin.Right, factor);
            var vertical = UiScale.TemplateAxisMargins(bounds.Height, _margin.Top, _margin.Bottom, factor);
            var margin = new Thickness(horizontal.Leading, vertical.Leading, horizontal.Trailing, vertical.Trailing);
            if (!root.Margin.Equals(margin)) root.Margin = margin;
            // Settle the owner's desired size before Arrange. In particular, WinUI
            // cannot arrange below its unclipped desired size at relative scales <1.
            // The compensation stays inside this owner; the popup/row itself has no
            // transform and native placement, focus and hit testing see real bounds.
            _item.Measure(new Size(bounds.Width, bounds.Height));
            _item.Arrange(bounds);
            Transforms.GetValue(root, _ => new ChildTransform()).Apply(root, factor, root.RenderSize);
        }

        private void OnUnloaded(object sender, RoutedEventArgs args) => Restore();

        internal void Restore()
        {
            if (_root is not { } root) return;
            _item.Unloaded -= OnUnloaded;
            if (Transforms.TryGetValue(root, out var transform)) transform.Restore(root);
            if (ReferenceEquals(_originalMargin, DependencyProperty.UnsetValue)) root.ClearValue(FrameworkElement.MarginProperty);
            else root.SetValue(FrameworkElement.MarginProperty, _originalMargin);
            _root = null;
            _content = null;
        }
    }

    private sealed class ChildTransform
    {
        private TransformGroup? _group;
        private ScaleTransform? _scale;
        private TranslateTransform? _before, _after;
        private object? _originalTransform, _originalOrigin;
        private Point _origin;

        internal void Apply(UIElement child, double factor, Size size)
        {
            if (factor == 1) { Restore(child); return; }
            if (_group is null || !ReferenceEquals(child.RenderTransform, _group))
            {
                _group?.Children.Clear();
                _originalTransform = child.ReadLocalValue(UIElement.RenderTransformProperty);
                _originalOrigin = child.ReadLocalValue(UIElement.RenderTransformOriginProperty);
                _origin = child.RenderTransformOrigin;
                var original = child.RenderTransform;
                // Detach before putting an authored transform inside the scaling group.
                child.RenderTransform = null;
                _before = new TranslateTransform();
                _after = new TranslateTransform();
                _scale = new ScaleTransform();
                _group = new TransformGroup();
                _group.Children.Add(_before);
                if (original is not null) _group.Children.Add(original);
                _group.Children.Add(_after);
                _group.Children.Add(_scale);
                child.RenderTransformOrigin = new Point(0, 0);
                child.RenderTransform = _group;
                if (child is FrameworkElement element)
                {
                    element.Unloaded -= OnChildUnloaded;
                    element.Unloaded += OnChildUnloaded;
                }
            }
            _before!.X = -_origin.X * size.Width;
            _before.Y = -_origin.Y * size.Height;
            _after!.X = -_before.X;
            _after.Y = -_before.Y;
            _scale!.ScaleX = factor;
            _scale.ScaleY = factor;
        }

        internal void Restore(UIElement child)
        {
            if (child is FrameworkElement element) element.Unloaded -= OnChildUnloaded;
            if (_group is null) return;
            if (ReferenceEquals(child.RenderTransform, _group))
            {
                child.RenderTransform = null;
                _group.Children.Clear();
                RestoreValue(child, UIElement.RenderTransformProperty, _originalTransform);
                RestoreValue(child, UIElement.RenderTransformOriginProperty, _originalOrigin);
            }
            _group = null;
        }

        private void OnChildUnloaded(object sender, RoutedEventArgs args) => Restore((UIElement)sender);

        private static void RestoreValue(UIElement child, DependencyProperty property, object? value)
        {
            if (ReferenceEquals(value, DependencyProperty.UnsetValue)) child.ClearValue(property);
            else child.SetValue(property, value);
        }
    }
}
