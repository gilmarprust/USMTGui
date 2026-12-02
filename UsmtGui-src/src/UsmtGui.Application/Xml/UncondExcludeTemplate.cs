using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using UsmtGui.Domain.Migration;

namespace UsmtGui.Application.Xml;

/// <summary>
/// Usa o MigUncondExclude.xml do técnico como modelo: mantém tudo (contexto User, outras
/// unidades, caminhos profundos) e troca apenas as entradas da RAIZ da unidade do sistema
/// pelos itens escolhidos na tela. O arquivo original nunca é alterado.
/// </summary>
public sealed partial class UncondExcludeTemplate
{
    private readonly XDocument _document;
    private readonly string _systemRoot;

    private UncondExcludeTemplate(XDocument document, string systemRoot)
    {
        _document = document;
        _systemRoot = systemRoot.TrimEnd('\\') + "\\";
        RootPatterns = RootPatternElements().Select(e => RootSegment(e.Value.Trim())!).ToList();
    }

    /// <summary>Segmentos da raiz presentes no modelo (ex.: "Intel", "Drive*", "OneDrive*").</summary>
    public IReadOnlyList<string> RootPatterns { get; }

    public static UncondExcludeTemplate Parse(string xml, string systemRoot = @"C:\") =>
        new(XDocument.Parse(xml, LoadOptions.PreserveWhitespace), systemRoot);

    /// <summary>Modelo vazio, usado quando não existe MigUncondExclude.xml.</summary>
    public static UncondExcludeTemplate Empty(string systemRoot = @"C:\") =>
        Parse(UncondExcludeXmlBuilder.Build([]), systemRoot);

    /// <summary>Verdadeiro se o item já é excluído pelo modelo (vira marcado por padrão na tela).</summary>
    public bool IsExcludedByDefault(RootItem item) =>
        RootPatterns.Any(p => WildcardToRegex(p).IsMatch(item.Name));

    public string Render(IEnumerable<RootItem> selected)
    {
        var document = new XDocument(_document);
        var copy = new UncondExcludeTemplate(document, _systemRoot);
        var target = copy.RootPatternElements().FirstOrDefault()?.Parent ?? copy.SystemObjectSet();

        foreach (var element in copy.RootPatternElements().ToList())
        {
            element.Remove();
        }

        foreach (var item in selected.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase))
        {
            target.Add(new XElement("pattern", new XAttribute("type", "File"), UncondExcludeXmlBuilder.ToPattern(item)));
        }

        var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, settings))
        {
            document.Save(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private IEnumerable<XElement> RootPatternElements() =>
        _document.Descendants("unconditionalExclude")
            .Where(u => IsSystemContext(u))
            .Descendants("pattern")
            .Where(p => RootSegment(p.Value.Trim()) is not null);

    private XElement SystemObjectSet()
    {
        var exclude = _document.Descendants("unconditionalExclude").FirstOrDefault(IsSystemContext)
            ?? throw new FormatException("O modelo não tem <unconditionalExclude> em um componente context=\"System\".");
        var objectSet = exclude.Elements("objectSet").FirstOrDefault();
        if (objectSet is null)
        {
            objectSet = new XElement("objectSet");
            exclude.Add(objectSet);
        }

        return objectSet;
    }

    private static bool IsSystemContext(XElement element) =>
        element.Ancestors("component").FirstOrDefault() is { } component
        && ((string?)component.Attribute("context") ?? "UserAndSystem") is "System" or "UserAndSystem";

    /// <summary>"C:\Intel\* [*]" → "Intel"; "C:\Drive* [*]" → "Drive*"; "C:\ [a.txt]" → "a.txt"; demais → nulo.</summary>
    private string? RootSegment(string pattern)
    {
        if (!pattern.StartsWith(_systemRoot, StringComparison.OrdinalIgnoreCase)) return null;

        var match = RootPatternRegex().Match(pattern[_systemRoot.Length..]);
        if (!match.Success) return null;

        return match.Groups["file"].Success ? match.Groups["file"].Value : match.Groups["dir"].Value;
    }

    private static Regex WildcardToRegex(string pattern) =>
        new("^" + Regex.Escape(pattern.Replace("^[", "[").Replace("^]", "]")).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // dir: "Pasta\* [*]" ou "Pasta* [*]" (um segmento só). file: " [arquivo]".
    [GeneratedRegex(@"^(?:(?<dir>[^\\]+?)(?:\\\*)?\s+\[\*\]|\s*\[(?<file>[^\]\*]+)\])$")]
    private static partial Regex RootPatternRegex();
}
