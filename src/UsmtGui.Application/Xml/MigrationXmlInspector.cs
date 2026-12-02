using System.Xml;
using System.Xml.Linq;

namespace UsmtGui.Application.Xml;

public enum XmlCheckSeverity
{
    Info,
    Warning,
    Error,
}

public sealed record XmlCheckResult(string File, XmlCheckSeverity Severity, string Message);

/// <summary>
/// Verificação estrutural dos XMLs de migração personalizados (não substitui
/// um teste real com scanstate, mas pega os erros mais comuns antes de executar).
/// </summary>
public static class MigrationXmlInspector
{
    public static IReadOnlyList<XmlCheckResult> Inspect(string fileName, string content)
    {
        var results = new List<XmlCheckResult>();
        XDocument document;
        try
        {
            document = XDocument.Parse(content, LoadOptions.SetLineInfo);
        }
        catch (XmlException ex)
        {
            results.Add(new(fileName, XmlCheckSeverity.Error, $"XML inválido (linha {ex.LineNumber}): {ex.Message}"));
            return results;
        }

        var root = document.Root!;
        if (root.Name.LocalName == "Configuration")
        {
            results.Add(new(fileName, XmlCheckSeverity.Info, "Arquivo Config.xml: use com /config, não com /i."));
            return results;
        }

        if (root.Name.LocalName != "migration")
        {
            results.Add(new(fileName, XmlCheckSeverity.Error, $"Raiz deve ser <migration>, encontrado <{root.Name.LocalName}>."));
            return results;
        }

        if (string.IsNullOrWhiteSpace((string?)root.Attribute("urlid")))
            results.Add(new(fileName, XmlCheckSeverity.Error, "<migration> sem atributo urlid."));

        var components = root.Descendants("component").ToList();
        if (components.Count == 0)
            results.Add(new(fileName, XmlCheckSeverity.Warning, "Nenhum <component> encontrado."));

        foreach (var component in components)
        {
            var line = ((IXmlLineInfo)component).LineNumber;
            var type = (string?)component.Attribute("type");
            if (string.IsNullOrWhiteSpace(type))
                results.Add(new(fileName, XmlCheckSeverity.Error, $"Linha {line}: <component> sem atributo type."));

            var context = (string?)component.Attribute("context");
            if (context is not null and not ("User" or "System" or "UserAndSystem"))
                results.Add(new(fileName, XmlCheckSeverity.Error, $"Linha {line}: context inválido \"{context}\" (User, System ou UserAndSystem)."));

            if (component.Element("displayName") is null && component.Parent?.Name.LocalName == "migration")
                results.Add(new(fileName, XmlCheckSeverity.Warning, $"Linha {line}: <component> sem <displayName>."));
        }

        foreach (var pattern in root.Descendants("pattern"))
        {
            var line = ((IXmlLineInfo)pattern).LineNumber;
            var type = (string?)pattern.Attribute("type");
            if (type is not ("File" or "Registry" or "Ini"))
                results.Add(new(fileName, XmlCheckSeverity.Error, $"Linha {line}: <pattern> com type inválido \"{type}\"."));

            var value = pattern.Value.Trim();
            if (type == "File" && !value.Contains('[') && !value.Contains("%", StringComparison.Ordinal))
                results.Add(new(fileName, XmlCheckSeverity.Warning, $"Linha {line}: padrão de arquivo sem [ ]: \"{value}\". O formato é \"Pasta [arquivo]\"."));

            if (type == "File" && value.Contains(" [", StringComparison.Ordinal) is false && value.Contains('['))
                results.Add(new(fileName, XmlCheckSeverity.Warning, $"Linha {line}: falta o espaço antes de [ em \"{value}\"."));
        }

        if (results.Count == 0)
            results.Add(new(fileName, XmlCheckSeverity.Info, $"Estrutura válida ({components.Count} componentes)."));

        return results;
    }
}
