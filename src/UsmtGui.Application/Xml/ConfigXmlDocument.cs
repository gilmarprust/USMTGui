using System.Xml.Linq;

namespace UsmtGui.Application.Xml;

/// <summary>Um componente do Config.xml (atributo migrate="yes|no"), com seus filhos.</summary>
public sealed class ConfigComponent
{
    private readonly XElement _element;

    internal ConfigComponent(XElement element, string section)
    {
        _element = element;
        Section = section;
        Children = element.Elements("component").Select(e => new ConfigComponent(e, section)).ToList();
    }

    public string Section { get; }

    public string DisplayName => (string?)_element.Attribute("displayname") ?? (string?)_element.Attribute("ID") ?? "(sem nome)";

    public string? Id => (string?)_element.Attribute("ID");

    public IReadOnlyList<ConfigComponent> Children { get; }

    public bool Migrate
    {
        get => !string.Equals((string?)_element.Attribute("migrate"), "no", StringComparison.OrdinalIgnoreCase);
        set => _element.SetAttributeValue("migrate", value ? "yes" : "no");
    }
}

/// <summary>
/// Lê e altera o Config.xml gerado por "scanstate /genconfig". Mantém o restante do
/// arquivo intacto (Policies, ProfileControl etc.).
/// </summary>
public sealed class ConfigXmlDocument
{
    public static readonly string[] ComponentSections = ["Applications", "Documents", "WindowsComponents"];

    private readonly XDocument _document;

    private ConfigXmlDocument(XDocument document)
    {
        _document = document;
        var root = document.Root ?? throw new FormatException("Config.xml sem elemento raiz.");
        if (root.Name.LocalName != "Configuration")
        {
            throw new FormatException($"Elemento raiz esperado <Configuration>, encontrado <{root.Name.LocalName}>.");
        }

        Components = ComponentSections
            .SelectMany(section => root.Elements(section)
                .SelectMany(s => s.Elements("component"))
                .Select(e => new ConfigComponent(e, section)))
            .ToList();
    }

    public IReadOnlyList<ConfigComponent> Components { get; }

    public static ConfigXmlDocument Parse(string xml) => new(XDocument.Parse(xml, LoadOptions.PreserveWhitespace));

    public IEnumerable<ConfigComponent> Flatten() => Components.SelectMany(Flatten);

    public override string ToString() =>
        _document.Declaration is { } declaration
            ? declaration + Environment.NewLine + _document.Root
            : _document.ToString();

    private static IEnumerable<ConfigComponent> Flatten(ConfigComponent component) =>
        component.Children.SelectMany(Flatten).Prepend(component);
}
