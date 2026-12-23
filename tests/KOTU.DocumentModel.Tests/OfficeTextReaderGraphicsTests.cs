using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed partial class OfficeTextReaderTests
{
    private const string PresentationStyles = """
        <office:document-styles xmlns:office="urn:oasis:names:tc:opendocument:xmlns:office:1.0"
          xmlns:style="urn:oasis:names:tc:opendocument:xmlns:style:1.0"
          xmlns:fo="urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0">
          <office:automatic-styles>
            <style:page-layout style:name="wide"><style:page-layout-properties fo:page-width="28cm" fo:page-height="157.5mm"/></style:page-layout>
            <style:page-layout style:name="tall"><style:page-layout-properties fo:page-width="6in" fo:page-height="576pt"/></style:page-layout>
          </office:automatic-styles>
          <office:master-styles>
            <style:master-page style:name="Default" style:page-layout-name="wide"/>
            <style:master-page style:name="Other" style:page-layout-name="tall"/>
          </office:master-styles>
        </office:document-styles>
        """;

    private const string Headline = """
        <draw:frame svg:x="1in" svg:y="36pt" svg:width="9cm" svg:height="2cm">
          <draw:text-box><text:p>월별 <text:span>보고</text:span><text:line-break/>Sales</text:p></draw:text-box>
        </draw:frame>
        """;
    private const string PlotFrame = """
        <draw:frame svg:x="1cm" svg:y="4cm" svg:width="24cm" svg:height="10cm">
          <draw:object xlink:href="./Object 1"/>
        </draw:frame>
        """;
    private const string SeriesB = """
        <chart:series chart:class="chart:bar" chart:values-cell-range-address="local-table.$B$2:.$B$3"
                      chart:label-cell-address="local-table.$B$1"/>
        """;
    private const string PlotData = """
        <table:table table:name="local-table">
          <table:table-header-rows><table:table-row>
            <table:table-cell/><table:table-cell><text:p>East</text:p></table:table-cell>
            <table:table-cell><text:p>West</text:p></table:table-cell><table:table-cell><text:p>North</text:p></table:table-cell>
          </table:table-row></table:table-header-rows>
          <table:table-rows>
            <table:table-row>
              <table:table-cell><text:p>Jan</text:p></table:table-cell>
              <table:table-cell table:formula="unsafe()" office:value-type="float" office:value="-3.5"/>
              <table:table-cell office:value-type="float" office:value="0"/>
              <table:table-cell office:value-type="float" office:value="10.5"/>
            </table:table-row>
            <table:table-row>
              <table:table-cell><text:p>Feb</text:p></table:table-cell>
              <table:table-cell office:value-type="float" office:value="5"/>
              <table:table-cell office:value-type="float" office:value="7"/>
              <table:table-cell office:value-type="float" office:value="8"/>
            </table:table-row>
          </table:table-rows>
        </table:table>
        """;

    private static string SalesChart(string series = SeriesB) => $"""
        <office:document-content {OdfNamespaces} xmlns:chart="urn:oasis:names:tc:opendocument:xmlns:chart:1.0"
          xmlns:style="urn:oasis:names:tc:opendocument:xmlns:style:1.0">
          <office:body><office:chart><chart:chart chart:class="chart:bar">
            <chart:title><text:p>Sales</text:p></chart:title>
            <chart:plot-area>
              <chart:axis chart:dimension="x"><chart:categories table:cell-range-address="local-table.A2:A3"/></chart:axis>
              {series}
            </chart:plot-area>
            {PlotData}
          </chart:chart></office:chart></office:body>
        </office:document-content>
        """;

    private static MemoryStream GraphicFile(string body, string? chart = null, string styles = PresentationStyles,
        string type = "presentation", bool register = true)
    {
        var manifest = !register ? Manifest : Manifest.Replace("/>", "><manifest:file-entry manifest:full-path='Object 1/' manifest:media-type='application/vnd.oasis.opendocument.chart'/></manifest:manifest>");
        return Package(("mimetype", "application/vnd.oasis.opendocument." + type), ("META-INF/manifest.xml", manifest),
            ("styles.xml", styles), ("Object 1/content.xml", chart ?? SalesChart()),
            ("content.xml", $"""
             <office:document-content {OdfNamespaces} xmlns:svg="urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0"
                    xmlns:xlink="http://www.w3.org/1999/xlink">
               <office:body><office:{type}>{body}</office:{type}></office:body>
             </office:document-content>
             """));
    }

    private static string Slide(string frames, string master = "Default") =>
        $"<draw:page draw:master-page-name='{master}'>{frames}</draw:page>";

    [Fact]
    public void SlideMastersKeepOriginalPageRatiosFrameCoordinatesAndSearchableText()
    {
        using var stream = GraphicFile(Slide(Headline + PlotFrame) + Slide(Headline, "Other"));
        var preview = OfficeTextReader.Read(stream, ".odp");
        Assert.Equal(2, preview.Graphics.Count);
        Assert.Equal(2, preview.PageStarts.Count);
        Assert.Contains("월별 보고\nSales", preview.Text);
        Assert.DoesNotContain("unsafe", preview.Text);
        var wide = preview.Graphics[0];
        Assert.Equal(16d / 9, wide.Width / wide.Height, 7);
        Assert.Equal(2, wide.Frames.Count);
        var text = wide.Frames[0];
        Assert.Equal(96d, text.X);
        Assert.Equal(48d, text.Y);
        Assert.Equal(9 * 96 / 2.54, text.Width, 7);
        Assert.Equal("월별 보고\nSales", text.Text);
        Assert.Equal(576d, preview.Graphics[1].Width);
        Assert.Equal(768d, preview.Graphics[1].Height);
        Assert.Equal(24 * 96 / 2.54, wide.Frames[1].Width, 7);
    }

    [Fact]
    public void ExplicitGroupedSeriesUseTheirOwnHeadersAndSignedSavedValues()
    {
        var series = SeriesB + SeriesB.Replace("$B", "$C") + SeriesB.Replace("$B", "$D");
        using var stream = GraphicFile(Slide(PlotFrame), SalesChart(series));
        var chart = Assert.Single(Assert.Single(OfficeTextReader.Read(stream, ".odp").Graphics).Frames).Chart;
        Assert.NotNull(chart);
        Assert.False(chart.Line);
        Assert.Equal("Sales", chart.Title);
        Assert.Equal(new[] { "Jan", "Feb" }, chart.Labels);
        Assert.Equal(new[] { "East", "West", "North" }, chart.Series.Select(s => s.Name));
        Assert.Equal(new[] { -3.5, 5d }, chart.Series[0].Values);
        Assert.Equal(new[] { 0d, 7d }, chart.Series[1].Values);
        Assert.Equal(new[] { 10.5, 8d }, chart.Series[2].Values);
        Assert.Equal(.75, chart.FromTop(0));
        Assert.Equal(1d, chart.FromTop(-3.5));
        Assert.Equal(0d, chart.FromTop(10.5));
    }

    [Theory]
    [InlineData(".ods", "spreadsheet")]
    [InlineData(".odt", "text")]
    public void LineChartCanBeViewedSeparatelyWithoutInventingDocumentPagination(string extension, string type)
    {
        using var stream = GraphicFile(PlotFrame, SalesChart().Replace("chart:bar", "chart:line"), type: type);
        var result = OfficeTextReader.Read(stream, extension);
        Assert.Empty(result.PageStarts);
        var chart = Assert.Single(Assert.Single(result.Graphics).Frames).Chart;
        Assert.NotNull(chart);
        Assert.True(chart.Line);
        Assert.Equal(2, chart.Labels.Count);
        Assert.Contains("[Chart]", result.Text);
    }

    [Theory]
    [InlineData("chart:bar", "chart:pie")]
    [InlineData("local-table.$B$2", "http://example.invalid/data.$B$2")]
    [InlineData("local-table.A2:A3", "local-table.A2:A4")]
    [InlineData("office:value=\"-3.5\"", "office:value=\"NaN\"")]
    [InlineData("office:value=\"-3.5\"", "")]
    [InlineData("chart:series ", "chart:series chart:attached-axis=\"secondary-y\" ")]
    [InlineData("<chart:plot-area>", "<style:chart-properties chart:stacked=\"true\"/><chart:plot-area>")]
    [InlineData("<chart:plot-area>", "<chart:plot-area><chart:axis chart:dimension=\"y\"/><chart:axis chart:dimension=\"y\"/>")]
    [InlineData("<table:table-row>", "<table:table-row table:number-rows-repeated=\"2\">")]
    public void UnsupportedChartsNeverReplaceTheBodyOrRunAFormula(string from, string to)
    {
        using var stream = GraphicFile(Slide(PlotFrame), SalesChart().Replace(from, to));
        var preview = OfficeTextReader.Read(stream, ".odp");
        Assert.Empty(preview.Graphics);
        Assert.Contains("Sales", preview.Text);
        Assert.DoesNotContain("unsafe", preview.Text);
    }

    [Theory]
    [InlineData("28cm", "NaNcm")]
    [InlineData("28cm", "2800000cm")]
    [InlineData("28cm", "100%")]
    [InlineData("28cm", "-1cm")]
    [InlineData("Default", "Missing")]
    public void UnsupportedDimensionsOrMasterKeepText(string from, string to)
    {
        using var stream = GraphicFile(Slide(Headline), styles: PresentationStyles.Replace(from, to));
        var result = OfficeTextReader.Read(stream, ".odp");
        Assert.Empty(result.Graphics);
        Assert.Contains("월별 보고", result.Text);
    }

    [Fact]
    public void OptionalStylesCannotLoadADtdOrBreakTheTextPreview()
    {
        using var stream = GraphicFile(Slide(Headline), styles: "<!DOCTYPE test SYSTEM 'file:///private'>" + PresentationStyles);
        var result = OfficeTextReader.Read(stream, ".odp");
        Assert.Empty(result.Graphics);
        Assert.Contains("월별 보고", result.Text);
    }

    [Fact]
    public void UnsupportedGeometryAndUnregisteredChartAreNotInvented()
    {
        var rotated = Headline.Replace("<draw:frame ", "<draw:frame draw:transform='rotate(1)' ");
        using var stream = GraphicFile(Slide(rotated + PlotFrame), register: false);
        var result = OfficeTextReader.Read(stream, ".odp");
        Assert.Empty(result.Graphics);
        Assert.Contains("월별 보고", result.Text);
        Assert.DoesNotContain("[Chart]", result.Text);
    }

    [Fact]
    public void SingleCategoryAbsoluteAddressesKeepThreeOrderedBars()
    {
        var series = SeriesB + SeriesB.Replace("$B", "$C") + SeriesB.Replace("$B", "$D");
        var graphic = SalesChart(series).Replace("local-table.A2:A3", "local-table.$A$2:.$A$2")
            .Replace("$3", "$2").Replace("Jan", new string('x', 78));
        using var stream = GraphicFile(Slide(PlotFrame), graphic);
        var chart = Assert.Single(Assert.Single(OfficeTextReader.Read(stream, ".odp").Graphics).Frames).Chart;
        Assert.NotNull(chart);
        Assert.Equal(78, Assert.Single(chart.Labels).Length);
        Assert.Equal(new[] { -3.5, 0, 10.5 }, chart.Series.Select(s => Assert.Single(s.Values)));
    }

    [Fact]
    public void MixedSeriesAndCancelledPreviewsDoNotProduceGraphics()
    {
        var mixed = SeriesB + SeriesB.Replace("$B", "$C").Replace("chart:bar", "chart:line");
        using var stream = GraphicFile(Slide(PlotFrame), SalesChart(mixed));
        Assert.Empty(OfficeTextReader.Read(stream, ".odp").Graphics);
        stream.Position = 0;
        Assert.Throws<OperationCanceledException>(() => OfficeTextReader.Read(stream, ".odp", new(true)));
    }

    [Fact]
    public void ExcessiveFrameCountPreservesVirtualizedText()
    {
        using var stream = GraphicFile(Slide(string.Concat(Enumerable.Repeat(Headline, 49))));
        var result = OfficeTextReader.Read(stream, ".odp");
        Assert.Empty(result.Graphics);
        Assert.Equal(49, result.Text.Split("Sales").Length - 1);
    }
}
