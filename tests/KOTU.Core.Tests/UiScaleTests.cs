using KOTU.App;
using Xunit;

namespace KOTU.Core.Tests;

public sealed class UiScaleTests
{
    [Theory]
    [InlineData(100, 1.0)]
    [InlineData(100, 1.5)]
    [InlineData(100, 2.0)]
    [InlineData(150, 1.0)]
    [InlineData(150, 2.0)]
    [InlineData(200, 1.0)]
    [InlineData(200, 1.5)]
    [InlineData(350, 2.0)]
    public void Explicit_scale_has_the_same_physical_size_after_monitor_dpi_changes(int percent, double system)
    {
        Assert.Equal(percent / 100.0, UiScale.RelativeFactor(percent, system) * system, 10);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void Returning_to_system_default_removes_app_compensation(double system)
    {
        Assert.Equal(1, UiScale.RelativeFactor(0, system));
    }

    [Theory]
    [InlineData(100, 10.0, 0.25)]
    [InlineData(350, 0.5, 4.0)]
    [InlineData(200, 0.0, 2.0)]
    [InlineData(150, double.NaN, 1.5)]
    [InlineData(150, double.PositiveInfinity, 1.5)]
    public void Invalid_or_extreme_inputs_cannot_create_invalid_layout(int percent, double system, double expected)
    {
        Assert.Equal(expected, UiScale.RelativeFactor(percent, system), 10);
    }

    [Theory]
    [InlineData(160, 4, 4, 0.5)]
    [InlineData(160, 4, 4, 1.0)]
    [InlineData(160, 4, 4, 1.75)]
    [InlineData(160, 4, 4, 3.5)]
    [InlineData(32, 2, 2, 0.5)]
    [InlineData(32, 2, 2, 1.75)]
    [InlineData(240, 4, 4, 1.75)]
    public void Submenu_owner_extent_matches_scaled_ink_and_preserves_edge_insets(
        double logicalExtent, double leading, double trailing, double factor)
    {
        var physicalExtent = logicalExtent * factor;
        var margins = UiScale.TemplateAxisMargins(physicalExtent, leading, trailing, factor);
        var arrangedInk = physicalExtent - margins.Leading - margins.Trailing;
        Assert.Equal(logicalExtent - leading - trailing, arrangedInk, 10);
        Assert.Equal(leading * factor, margins.Leading, 10);
        Assert.Equal(physicalExtent, margins.Leading + arrangedInk * factor + trailing * factor, 10);
    }
}
