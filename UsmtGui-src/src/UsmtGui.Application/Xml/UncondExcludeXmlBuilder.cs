using System.Text;
using System.Xml;
using System.Xml.Linq;
using UsmtGui.Domain.Migration;

namespace UsmtGui.Application.Xml;

/// <summary>
/// Gera em runtime o UncondExclude.xml com os itens da raiz do C: escolhidos pelo técnico.
/// unconditionalExclude vence qualquer regra de inclusão dos outros XMLs.
/// </summary>
public static class UncondExcludeXmlBuilder
{
    public const string UrlId = "http://www.microsoft.com/migration/1.0/migxmlext/UncondExclude";

    public static string Build(IEnumerable<RootItem> items)
    {
        var patterns = items
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .Select(i => new XElement("pattern", new XAttribute("type", "File"), ToPattern(i)));

        var document = new XDocument(
            new XDeclaration("1.0", "UTF-8", null),
            new XElement("migration",
                new XAttribute("urlid", UrlId),
                new XElement("component",
                    new XAttribute("type", "Documents"),
                    new XAttribute("context", "System"),
                    new XElement("displayName", "Exclusões da raiz (gerado pelo USMT Gui)"),
                    new XElement("role",
                        new XAttribute("role", "Data"),
                        new XElement("rules",
                            new XElement("unconditionalExclude",
                                new XElement("objectSet", patterns)))))));

        var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, settings))
        {
            document.Save(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Pasta: "C:\Pasta\* [*]" (todo o conteúdo, recursivo).
    /// Arquivo: "C:\ [arquivo.ext]".
    /// </summary>
    public static string ToPattern(RootItem item)
    {
        // Caminhos Windows tratados como texto, sem depender do Path do sistema em execução.
        var fullPath = item.FullPath.Replace('/', '\\');
        if (fullPath.Length < 3 || fullPath[1] != ':' || fullPath[2] != '\\')
        {
            throw new ArgumentException($"Caminho sem unidade: {item.FullPath}", nameof(item));
        }

        var root = fullPath[..3];

        if (item.IsDirectory)
        {
            var folder = Escape(fullPath.TrimEnd('\\'));
            return $@"{folder}\* [*]";
        }

        return $"{Escape(root)} [{Escape(fullPath[(fullPath.LastIndexOf('\\') + 1)..])}]";
    }

    /// <summary>No padrão de objetos do USMT, [ ] e ^ precisam ser escapados com ^.</summary>
    private static string Escape(string value) =>
        value.Replace("^", "^^").Replace("[", "^[").Replace("]", "^]");
}
