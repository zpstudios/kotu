using KOTU.Core.Content;
using Xunit;

namespace KOTU.Core.Tests;

public sealed class WindowPlacementTests
{
    private static readonly WindowPlacement Main = new(0, 0, 1920, 1040);

    [Fact]
    public void Upper_display_can_hold_the_title_even_when_the_body_is_on_the_main_display()
    {
        var upper = new WindowPlacement(0, -1080, 1920, 1040);
        var saved = new WindowPlacement(100, -120, 1280, 900);
        Assert.Equal(saved, saved.Restore(Main, [Main, upper]));
        Assert.Equal(saved with { Y = 0 }, saved.Restore(Main, [Main]));
    }

    [Theory]
    [InlineData(-88, -88)]
    [InlineData(-87, 0)]
    public void Title_must_clear_the_upper_taskbar_by_48_physical_pixels(int top, int expected)
    {
        var upper = new WindowPlacement(0, -1080, 1920, 1040);
        var saved = new WindowPlacement(220, top, 960, 540);
        Assert.Equal(saved with { Y = expected }, saved.Restore(Main, [upper]));
    }

    [Theory]
    [InlineData(-912, -912)]
    [InlineData(-913, 0)]
    public void Horizontal_overlap_is_checked_on_the_same_display_as_the_title(int left, int expected)
    {
        var lowerLeft = new WindowPlacement(-1280, 300, 1280, 960);
        var saved = new WindowPlacement(left, 80, 960, 720);
        Assert.Equal(saved with { X = expected }, saved.Restore(Main, [lowerLeft]));
    }

    [Fact]
    public void Visible_title_does_not_request_other_displays()
    {
        var saved = new WindowPlacement(1872, 992, 2400, 1400);
        var unavailable = new[] { Main }.Where(_ => throw new InvalidOperationException());
        Assert.Equal(saved, saved.Restore(Main, unavailable));
    }

    [Fact]
    public void Disconnected_display_uses_negative_work_area_origin_without_shrinking()
    {
        var left = new WindowPlacement(-1920, 40, 1920, 1040);
        var saved = new WindowPlacement(2800, 600, 2200, 1280);
        Assert.Equal(saved with { X = -1920, Y = 40 }, saved.Restore(left, []));
    }
}
