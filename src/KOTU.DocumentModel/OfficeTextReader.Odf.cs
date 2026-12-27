using System.Xml.Linq;

namespace KOTU.DocumentModel;

public static partial class OfficeTextReader
{
    // content.xml에 저장된 본문 직속 문단·제목·표의 명시적인 경계만 읽는다.
    // 쪽 높이, 글꼴 또는 상속 관계로 페이지를 추정하지 않는다.
    private static HashSet<XElement> WriterBreaks(XElement body, CancellationToken cancel)
    {
        XNamespace office = Office, text = TextNs, table = Table;
        XNamespace style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
        XNamespace fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
        if (body.Document?.Root?.Element(office + "automatic-styles") is not { } styles) return [];
        var rules = new Dictionary<(string Family, string Name), (bool Before, bool After)>();
        foreach (var item in styles.Elements(style + "style"))
        {
            cancel.ThrowIfCancellationRequested();
            var family = (string?)item.Attribute(style + "family");
            if (family is not ("paragraph" or "table") ||
                item.Attribute(style + "name") is not { Value.Length: > 0 and <= 256 } name) continue;
            var properties = item.Element(style + (family + "-properties"));
            var before = (string?)properties?.Attribute(fo + "break-before") == "page";
            var after = (string?)properties?.Attribute(fo + "break-after") == "page";
            if (rules.Count >= 4096) return [];
            if (!rules.TryAdd((family, name.Value), (before, after))) rules[(family, name.Value)] = default;
        }
        var starts = new HashSet<XElement>();
        var soft = text + "soft-page-break";
        XElement? previous = null;
        var pending = false;
        foreach (var block in body.Elements())
        {
            cancel.ThrowIfCancellationRequested();
            if (block.Name == soft) { previous = null; pending = false; continue; }
            var isTable = block.Name == table + "table";
            var paragraph = block.Name == text + "p" || block.Name == text + "h";
            if (!isTable && !paragraph && block.Name != text + "list" && block.Name != text + "section") continue;
            var key = (string?)block.Attribute((isTable ? table : text) + "style-name") ?? "";
            var rule = isTable || paragraph ? rules.GetValueOrDefault((isTable ? "table" : "paragraph", key)) : default;
            if ((pending || rule.Before) && previous is not null &&
                !IsSoft(previous.DescendantNodes().LastOrDefault(Content)) &&
                !IsSoft(block.DescendantNodes().FirstOrDefault(Content)))
                starts.Add(block);
            previous = block;
            pending = rule.After;
        }
        return starts;

        bool IsSoft(XNode? node) => node is XElement element && element.Name == soft;
        bool Content(XNode node) => IsSoft(node) || node is XText value && !string.IsNullOrWhiteSpace(value.Value);
    }

    // 수식 엔진·외부 개체를 열지 않고, MathML semantics에 포함된 짧은 원문 표현만 표시한다.
    private static string? SavedFormula(XDocument document)
    {
        XNamespace math = "http://www.w3.org/1998/Math/MathML", office = Office;
        var root = document.Root;
        if (root?.Name == office + "document-content")
            root = root.Element(office + "body")?.Element(office + "formula")?.Element(math + "math");
        if (root?.Name != math + "math" || root.Element(math + "semantics") is not { } semantics) return null;
        var annotations = semantics.Elements(math + "annotation").Where(a =>
            !a.HasElements && a.Attribute(XName.Get("href", "http://www.w3.org/1999/xlink")) is null &&
            !a.Attributes().Any(attr => attr.Name.LocalName is "src" or "href") &&
            ((string?)a.Attribute(math + "encoding") ?? (string?)a.Attribute("encoding"))
                is "StarMath 5.0" or "StarMath 6.0" or "text/plain").Take(2).ToArray();
        if (annotations.Length != 1 || annotations[0].Value is not { Length: > 0 and <= 4096 } text) return null;
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
