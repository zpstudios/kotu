using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed partial class OfficeTextReaderTests
{
    private static MemoryStream WriterFile(string body) => Package(
        ("mimetype", "application/vnd.oasis.opendocument.text"), ("META-INF/manifest.xml", Manifest),
        ("content.xml", $"""
        <office:document-content {OdfNamespaces}
          xmlns:style="urn:oasis:names:tc:opendocument:xmlns:style:1.0"
          xmlns:fo="urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0">
          <office:automatic-styles>
            <style:style style:name="next" style:family="paragraph">
              <style:paragraph-properties fo:break-before="page"/>
            </style:style>
            <style:style style:name="end" style:family="paragraph">
              <style:paragraph-properties fo:break-after="page"/>
            </style:style>
            <style:style style:name="next" style:family="table">
              <style:table-properties fo:break-before="page"/>
            </style:style>
          </office:automatic-styles>
          <office:body><office:text>{body}</office:text></office:body>
        </office:document-content>
        """));

    [Fact]
    public void ExplicitWriterBreaksUseParagraphHeadingAndTableStylesWithoutEmptyEdgePages()
    {
        using var stream = WriterFile("""
            <text:h text:style-name="next">첫 제목</text:h>
            <text:p text:style-name="end">one</text:p>
            <text:h text:style-name="next">둘째</text:h>
            <table:table table:name="세번째" table:style-name="next">
              <table:table-row><table:table-cell table:formula="never()" office:value="42">
                <text:p text:style-name="next"/>
              </table:table-cell></table:table-row>
            </table:table>
            <text:p text:style-name="end">끝</text:p>
            """);
        var result = OfficeTextReader.Read(stream, ".odt");
        Assert.Equal(3, result.PageStarts.Count);
        Assert.StartsWith("[Page 1]\n첫 제목", result.Text);
        Assert.StartsWith("[Page 2]\n둘째", result.Text[result.PageStarts[1]..]);
        Assert.StartsWith("[Page 3]\n\n[세번째]", result.Text[result.PageStarts[2]..]);
        Assert.Contains("42", result.Text);
        Assert.DoesNotContain("never()", result.Text);
    }

    [Theory]
    [InlineData("<text:p text:style-name='end'>A</text:p><text:soft-page-break/><text:h text:style-name='next'>B</text:h>")]
    [InlineData("<text:p>A</text:p><text:h text:style-name='next'><text:span><text:soft-page-break/></text:span>B</text:h>")]
    [InlineData("<text:p text:style-name='end'>A</text:p><text:p>B</text:p>")]
    public void ExistingWriterPageMarkerIsNotDuplicated(string body)
    {
        using var stream = WriterFile(body);
        var result = OfficeTextReader.Read(stream, ".odt");
        Assert.Equal(2, result.PageStarts.Count);
        Assert.EndsWith("[Page 2]\nB", result.Text);
    }

    [Fact]
    public void GroupedSlideFramesKeepAbsoluteCoordinatesAndSkipTransformedParents()
    {
        using var file = GraphicFile(Slide("<draw:g><draw:g>" + Headline + PlotFrame +
            "</draw:g><draw:g draw:transform='rotate(1)'>" + Headline + "</draw:g></draw:g>"));
        var page = Assert.Single(OfficeTextReader.Read(file, ".odp").Graphics);
        Assert.Equal(2, page.Frames.Count);
        Assert.Equal(96, page.Frames[0].X);
        Assert.Contains("월별 보고", page.Frames[0].Text);
        Assert.NotNull(page.Frames[1].Chart);
    }

    [Theory]
    [InlineData("0", "5", true)]
    [InlineData("3.5", "5", true)]
    [InlineData("-3.5", "5", false)]
    [InlineData("0", "0", false)]
    [InlineData("NaN", "5", false)]
    public void CircleNeedsOneExplicitFiniteNonnegativeSeriesWithPositiveTotal(string first, string second, bool supported)
    {
        var chart = SalesChart().Replace("chart:bar", "chart:circle")
            .Replace("office:value=\"-3.5\"", $"office:value=\"{first}\"")
            .Replace("office:value=\"5\"", $"office:value=\"{second}\"");
        using var file = GraphicFile(Slide(PlotFrame), chart);
        var result = OfficeTextReader.Read(file, ".odp");
        Assert.Contains("Sales", result.Text);
        Assert.DoesNotContain("unsafe", result.Text);
        if (!supported) { Assert.Empty(result.Graphics); return; }
        var pie = Assert.Single(Assert.Single(result.Graphics).Frames).Chart;
        Assert.NotNull(pie);
        Assert.True(pie.Pie);
        Assert.Equal(new[] { "Jan", "Feb" }, pie.Labels);
        var values = Assert.Single(pie.Series).Values;
        Assert.Equal(first == "0" ? 0 : 3.5, values[0]);
        Assert.Equal(5, values[1]);
    }

    [Fact]
    public void CircleRejectsMultipleSeriesAndExternalCategoryData()
    {
        var valid = SalesChart().Replace("chart:bar", "chart:circle").Replace("-3.5", "3.5");
        foreach (var xml in new[] { valid.Replace("local-table.A2", "https://example.invalid/A2"),
            SalesChart(SeriesB + SeriesB.Replace("$B", "$C")).Replace("chart:bar", "chart:circle").Replace("-3.5", "3.5") })
        {
            using var file = GraphicFile(Slide(PlotFrame), xml);
            Assert.Empty(OfficeTextReader.Read(file, ".odp").Graphics);
        }
    }

    private static MemoryStream FormulaFile(string annotation, string href = "./Object%201", bool register = true)
    {
        var manifest = !register ? Manifest : Manifest.Replace("/>",
            "><manifest:file-entry manifest:full-path='Object 1/' manifest:media-type='application/vnd.oasis.opendocument.formula'/></manifest:manifest>");
        return Package(("mimetype", "application/vnd.oasis.opendocument.text"), ("META-INF/manifest.xml", manifest),
            ("content.xml", $"""
            <office:document-content {OdfNamespaces} xmlns:xlink="http://www.w3.org/1999/xlink">
              <office:body><office:text><text:p>앞<draw:frame><draw:object xlink:href="{href}"/></draw:frame>뒤</text:p></office:text></office:body>
            </office:document-content>
            """),
            ("Object 1/content.xml", $"""
            <math:math xmlns:math="http://www.w3.org/1998/Math/MathML">
              <math:semantics><math:mrow><math:mi>not evaluated</math:mi></math:mrow>{annotation}</math:semantics>
            </math:math>
            """));
    }

    [Theory]
    [InlineData("math:encoding='StarMath 5.0'")]
    [InlineData("encoding='text/plain'")]
    public void RegisteredMathObjectUsesOnlySavedPlainAnnotation(string encoding)
    {
        using var file = FormulaFile($"<math:annotation {encoding}>분자 over 분모</math:annotation>");
        Assert.Equal("앞[Formula: 분자 over 분모]뒤", OfficeTextReader.Read(file, ".odt").Text);
    }

    [Fact]
    public void FormulaDoesNotResolveExternalObjectsOrInterpretComplexOrOversizedAnnotations()
    {
        const string valid = "<math:annotation encoding='StarMath 5.0'>private</math:annotation>";
        foreach (var file in new[] { FormulaFile(valid, "https://example.invalid/Object%201"),
            FormulaFile(valid, register: false), FormulaFile(valid + valid), FormulaFile(valid.Replace("5.0", "unknown")),
            FormulaFile(valid.Replace("private", "<math:mi>private</math:mi>")),
            FormulaFile(valid.Replace("private", "private" + new string('x', 4096))) })
        {
            using (file)
            {
                var result = OfficeTextReader.Read(file, ".odt");
                Assert.StartsWith("앞", result.Text);
                Assert.EndsWith("뒤", result.Text);
                Assert.DoesNotContain("private", result.Text);
                Assert.DoesNotContain("not evaluated", result.Text);
            }
        }
    }
}
