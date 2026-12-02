using System.Xml.Linq;
using UsmtGui.Application.Progress;
using UsmtGui.Application.Xml;
using UsmtGui.Domain.Migration;

namespace UsmtGui.Tests;

public class XmlTests
{
    [Fact]
    public void UncondExclude_has_folder_and_file_patterns()
    {
        var xml = UncondExcludeXmlBuilder.Build(
        [
            new RootItem("Drivers", @"C:\Drivers", IsDirectory: true, false, false),
            new RootItem("setup.log", @"C:\setup.log", IsDirectory: false, false, false),
            new RootItem("Pasta [1]", @"C:\Pasta [1]", IsDirectory: true, false, false),
        ]);

        var document = XDocument.Parse(xml);
        var patterns = document.Descendants("pattern").Select(p => p.Value).ToList();

        Assert.Equal(UncondExcludeXmlBuilder.UrlId, (string?)document.Root!.Attribute("urlid"));
        Assert.Equal([@"C:\Drivers\* [*]", @"C:\Pasta ^[1^]\* [*]", @"C:\ [setup.log]"], patterns);
        Assert.Single(document.Descendants("unconditionalExclude"));
        Assert.Contains(MigrationXmlInspector.Inspect("UncondExclude.xml", xml), r => r.Severity == XmlCheckSeverity.Info);
    }

    [Fact]
    public void ConfigXml_toggles_component_and_keeps_policies()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <Configuration>
              <Applications>
                <component displayname="Microsoft Office" migrate="yes" ID="office">
                  <component displayname="Word" migrate="yes" ID="word" />
                </component>
              </Applications>
              <Documents>
                <component displayname="Documents" migrate="yes" ID="docs" />
              </Documents>
              <Policies>
                <ErrorControl />
              </Policies>
            </Configuration>
            """;

        var document = ConfigXmlDocument.Parse(xml);
        Assert.Equal(3, document.Flatten().Count());

        document.Flatten().Single(c => c.Id == "word").Migrate = false;
        var saved = document.ToString();

        Assert.Contains("migrate=\"no\" ID=\"word\"", saved);
        Assert.Contains("<ErrorControl />", saved);
        Assert.StartsWith("<?xml", saved);
    }

    [Fact]
    public void Inspector_reports_invalid_context_and_pattern()
    {
        const string xml = """
            <migration urlid="http://test">
              <component type="Documents" context="Users">
                <displayName>Teste</displayName>
                <role role="Data"><rules><include><objectSet>
                  <pattern type="File">C:\Dados\*</pattern>
                </objectSet></include></rules></role>
              </component>
            </migration>
            """;

        var results = MigrationXmlInspector.Inspect("teste.xml", xml);

        Assert.Contains(results, r => r.Severity == XmlCheckSeverity.Error && r.Message.Contains("context"));
        Assert.Contains(results, r => r.Severity == XmlCheckSeverity.Warning && r.Message.Contains("[ ]"));
    }

    [Fact]
    public void Inspector_reports_malformed_xml() =>
        Assert.Contains(MigrationXmlInspector.Inspect("x.xml", "<migration>"), r => r.Severity == XmlCheckSeverity.Error);

    [Theory]
    [InlineData("01 Dec 2026, 14:00:00 -03:00, 00:00:12, PC01, totalPercentageCompleted, 45", 45)]
    [InlineData("01 Dec 2026, 14:00:00 -03:00, 00:00:01, PC01, PHASE, Initializing", null)]
    public void Progress_parser_reads_percentage(string line, int? expected) =>
        Assert.Equal(expected, ProgressLogParser.Parse(line)!.Percentage);
}
