using System.Globalization;
using System.Xml.Linq;

namespace KOTU.DocumentModel;

/// <summary>미리보기 좌표는 인치당 96 DIP. 원본 XML과 패키지 경로는 UI로 보내지 않는다.</summary>
public sealed record OfficeGraphicPage(double Width, double Height, IReadOnlyList<OfficeFrame> Frames);
public sealed record OfficeFrame(double X, double Y, double Width, double Height, string Text, OfficeChart? Chart);
public sealed record OfficeChartSeries(string Name, IReadOnlyList<double> Values);
public sealed record OfficeChart(string Title, bool Line, IReadOnlyList<string> Labels, IReadOnlyList<OfficeChartSeries> Series)
{
    public bool Pie { get; init; }
    // 0을 포함한 선형 축. 음수 막대도 기준선 아래로 표시한다.
    public double Minimum { get; } = Math.Min(0, Series.Min(s => s.Values.Min()));
    public double Maximum { get; } = Math.Max(0, Series.Max(s => s.Values.Max()));
    public double FromTop(double value) => Maximum == Minimum ? 1 : (Maximum - value) / (Maximum - Minimum);
}

public static partial class OfficeTextReader
{
    private static XElement? SlideOwner(XElement frame)
    {
        XNamespace draw = Draw;
        if (frame.Name != draw + "frame" || frame.Attribute(draw + "transform") is not null) return null;
        var owner = frame.Parent;
        while (owner?.Name == draw + "g")
        {
            if (owner.Attributes().Any(a => a.Name.LocalName is "transform" or "x" or "y")) return null;
            owner = owner.Parent;
        }
        return owner?.Name == draw + "page" ? owner : null;
    }

    private static IReadOnlyList<OfficeGraphicPage> ReadSlides(XElement body, XDocument styles,
        PreviewText output, CancellationToken cancel)
    {
        XNamespace office = Office, draw = Draw;
        XNamespace style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
        XNamespace fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
        XNamespace svg = "urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0";
        if (styles.Root is not { } root || root.Name != office + "document-styles" ||
            root.Element(office + "automatic-styles") is not { } layouts ||
            root.Element(office + "master-styles") is not { } masters) return [];
        var sizes = new Dictionary<string, (double Width, double Height)>(StringComparer.Ordinal);
        foreach (var layout in layouts.Elements(style + "page-layout"))
        {
            cancel.ThrowIfCancellationRequested();
            if (layout.Attribute(style + "name") is not { Value.Length: > 0 } name ||
                layout.Element(style + "page-layout-properties") is not { } properties) continue;
            var width = Length(properties.Attribute(fo + "page-width"));
            var height = Length(properties.Attribute(fo + "page-height"));
            if (width is < 96 or > 4096 || height is < 96 or > 4096) continue;
            if (sizes.Count >= 256 || !sizes.TryAdd(name.Value, (width, height))) return [];
        }
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var master in masters.Elements(style + "master-page"))
        {
            cancel.ThrowIfCancellationRequested();
            if (master.Attribute(style + "name") is not { Value.Length: > 0 } name ||
                master.Attribute(style + "page-layout-name") is not { } layout) continue;
            if (map.Count >= 256 || !map.TryAdd(name.Value, layout.Value)) return [];
        }

        var pages = new List<OfficeGraphicPage>();
        foreach (var page in body.Elements(draw + "page"))
        {
            cancel.ThrowIfCancellationRequested();
            if (pages.Count >= 128 || !map.TryGetValue((string?)page.Attribute(draw + "master-page-name") ?? "", out var layout)
                || !sizes.TryGetValue(layout, out var size)) return [];
            var frames = new List<OfficeFrame>();
            var points = 0;
            var characters = 0;
            foreach (var frame in page.Descendants(draw + "frame"))
            {
                cancel.ThrowIfCancellationRequested();
                if (SlideOwner(frame) != page) continue;
                var x = Length(frame.Attribute(svg + "x"));
                var y = Length(frame.Attribute(svg + "y"));
                var w = Length(frame.Attribute(svg + "width"));
                var h = Length(frame.Attribute(svg + "height"));
                if (x < 0 || y < 0 || w < 1 || h < 1 || x + w > size.Width + .1 || y + h > size.Height + .1) continue;
                var content = frame.Element(draw + "text-box") ?? frame.Element(draw + "object");
                if (content is not null && output.FrameText.TryGetValue(content, out var text)
                    && !string.IsNullOrWhiteSpace(text))
                {
                    characters += text.Length;
                    frames.Add(new(x, y, w, h, text, null));
                }
                else if (frame.Element(draw + "object") is { } obj && output.Charts.TryGetValue(obj, out var chart)
                    && w >= 160 && h >= 116)
                {
                    points += chart.Labels.Count * chart.Series.Count;
                    frames.Add(new(x, y, w, h, "", chart));
                }
                if (frames.Count > 48 || points > 64 || characters > 16_384) return [];
            }
            // 쪽이 사라지거나 빈 화면을 정상 슬라이드처럼 보이지 않게 전체 텍스트로 돌아간다.
            if (frames.Count == 0) return [];
            pages.Add(new(size.Width, size.Height, frames));
        }
        return pages.Count == output.PageStarts.Count ? pages : [];
    }

    private static double Length(XAttribute? attribute)
    {
        if (attribute?.Value is not { Length: >= 3 and <= 32 } value ||
            !double.TryParse(value.AsSpan(0, value.Length - 2), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number) || number > 100_000) return -1;
        return value[^2..] switch
        {
            "cm" => number * 96 / 2.54, "mm" => number * 96 / 25.4,
            "in" => number * 96, "pt" => number * 96 / 72, "px" => number,
            _ => -1,
        };
    }

    private static OfficeChart? ReadChart(XElement chart, CancellationToken cancel)
    {
        XNamespace c = Chart, table = Table, office = Office, text = TextNs;
        // 한 축의 명시적 범주·계열만 지원한다. 표 순서로 계열을 추정하지 않는다.
        var kind = (string?)chart.Attribute(c + "class");
        var pie = kind == "chart:circle";
        if (kind is not ("chart:bar" or "chart:line" or "chart:circle") || chart.GetNamespaceOfPrefix("chart") != c ||
            chart.Elements(c + "plot-area").Take(2).Count() != 1 ||
            chart.Elements(table + "table").Take(2).Count() != 1) return null;
        var plot = chart.Element(c + "plot-area")!;
        var data = chart.Element(table + "table")!;
        var series = plot.Elements(c + "series").Take(4).ToArray();
        bool Unsupported(XElement element) => element.Attributes().Any(a => a.Name.Namespace == c &&
            (a.Name.LocalName is "stacked" or "percentage" or "three-dimensional" or "vertical" or "logarithmic" or "reverse-direction")
            && a.Value is not ("false" or "0"));
        if ((string?)data.Attribute(table + "name") != "local-table" || series.Length is 0 or > 3 ||
            pie && series.Length != 1 ||
            Unsupported(chart) || Unsupported(plot) ||
            chart.Attribute(XName.Get("href", "http://www.w3.org/1999/xlink"))?.Value is not (null or ".") ||
            plot.Elements(c + "axis").Count(a => (string?)a.Attribute(c + "dimension") == "x") != 1 ||
            plot.Elements(c + "axis").Count(a => (string?)a.Attribute(c + "dimension") == "y") > 1 ||
            plot.Elements(c + "axis").Any(a => (string?)a.Attribute(c + "dimension") is not ("x" or "y"))) return null;
        foreach (var properties in chart.Document!.Descendants(XName.Get("chart-properties", "urn:oasis:names:tc:opendocument:xmlns:style:1.0")))
        {
            cancel.ThrowIfCancellationRequested();
            if (Unsupported(properties)) return null;
        }
        var categories = plot.Elements(c + "axis").Where(a => (string?)a.Attribute(c + "dimension") == "x")
            .SelectMany(axis => axis.Elements(c + "categories")).Take(2).ToArray();
        if (categories.Length != 1 ||
            Range((string?)categories[0].Attribute(table + "cell-range-address")) is not { } labels ||
            pie && labels.Last - labels.First >= 8 ||
            (kind == "chart:line" && labels.First == labels.Last)) return null;
        var rows = data.Descendants(table + "table-row").Take(65).ToArray();
        if (rows.Length > 64 || rows.Length < labels.Last) return null;
        var matrix = new List<XElement[]>();
        foreach (var row in rows)
        {
            cancel.ThrowIfCancellationRequested();
            if (row.Parent is not { } parent || (parent != data && !(parent.Parent == data &&
                (parent.Name == table + "table-header-rows" || parent.Name == table + "table-rows")))) return null;
            if (row.Attribute(table + "number-rows-repeated") is not null) return null;
            var cells = row.Elements().Take(27).ToArray();
            if (cells.Length > 26 ||
                cells.Any(cell => cell.Name != table + "table-cell" || cell.Attribute(table + "number-columns-repeated") is not null ||
                    cell.Attribute(table + "number-columns-spanned") is not null || cell.Attribute(table + "number-rows-spanned") is not null)) return null;
            matrix.Add(cells);
        }
        var names = new List<string>();
        for (var i = labels.First; i <= labels.Last; i++)
        {
            if (Label(i, labels.Column) is not { } label) return null;
            names.Add(label);
        }
        var plots = new List<OfficeChartSeries>();
        var seen = new HashSet<int> { labels.Column };
        foreach (var item in series)
        {
            cancel.ThrowIfCancellationRequested();
            if (item.Attribute(c + "class") is { } type && type.Value != kind ||
                item.Attribute(c + "attached-axis") is not null || item.Element(c + "domain") is not null ||
                Range((string?)item.Attribute(c + "values-cell-range-address")) is not { } values ||
                values.First != labels.First || values.Last != labels.Last || !seen.Add(values.Column)) return null;
            var name = "";
            if ((string?)item.Attribute(c + "label-cell-address") is { } address)
            {
                if (Range(address, single: true) is not { } header || header.Column != values.Column ||
                    Label(header.First, header.Column) is not { } titleCell) return null;
                name = titleCell;
            }
            else if (series.Length > 1) return null;
            var numbers = new List<double>();
            for (var i = values.First; i <= values.Last; i++)
            {
                var cell = matrix[i - 1].ElementAtOrDefault(values.Column);
                if (cell is null || (string?)cell.Attribute(office + "value-type") != "float" ||
                    !double.TryParse((string?)cell.Attribute(office + "value"), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number) || Math.Abs(number) > 1e100) return null;
                if (pie && number < 0) return null;
                numbers.Add(number);
            }
            if (pie && !numbers.Any(n => n > 0)) return null;
            plots.Add(new(name, numbers));
        }
        var title = Plain(chart.Element(c + "title")?.Element(text + "p"));
        return new(title is { Length: <= 160 } ? title : "", kind == "chart:line", names, plots) { Pie = pie };

        string? Label(int row, int column)
        {
            if (row > matrix.Count || matrix[row - 1].ElementAtOrDefault(column) is not { } cell) return null;
            var label = Plain(cell.Element(text + "p")) ?? (string?)cell.Attribute(office + "string-value");
            return !string.IsNullOrWhiteSpace(label) && label.Length <= 160 ? label : null;
        }

        static string? Plain(XElement? p) => p is { HasElements: false } ? p.Value.Trim() : null;
    }

    private static (int Column, int First, int Last)? Range(string? reference, bool single = false)
    {
        const string prefix = "local-table.";
        if (reference is not { Length: > 0 and <= 80 } || !reference.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var pair = reference[prefix.Length..].Split(':');
        if (pair.Length != (single ? 1 : 2)) return null;
        var end = pair[^1].StartsWith(prefix, StringComparison.Ordinal) ? pair[^1][prefix.Length..] : pair[^1];
        if (end.StartsWith('.')) end = end[1..];
        if (!Address(pair[0], out var a, out var first) || !Address(end, out var b, out var last) ||
            a != b || first < 1 || last < first || last > 64 || last - first >= 24) return null;
        return (a, first, last);

        static bool Address(ReadOnlySpan<char> value, out int column, out int row)
        {
            column = row = 0;
            if (value.StartsWith("$")) value = value[1..];
            if (value.Length < 2 || value[0] is < 'A' or > 'Z') return false;
            column = value[0] - 'A';
            value = value[1..];
            if (value.StartsWith("$")) value = value[1..];
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out row);
        }
    }
}
