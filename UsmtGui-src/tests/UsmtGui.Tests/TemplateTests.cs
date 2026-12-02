using System.Xml.Linq;
using UsmtGui.Application.Xml;
using UsmtGui.Domain.Migration;

namespace UsmtGui.Tests;

public class TemplateTests
{
    // Trecho do MigUncondExclude.xml do técnico.
    private const string Template = """
        <?xml version="1.0" encoding="UTF-8"?>
        <migration urlid="http://www.microsoft.com/migration/1.0/migxmlext/MigUncondExclude">
          <component type="Documents" context="System">
            <displayName>Exclude</displayName>
            <role role="Data">
              <rules>
                <unconditionalExclude>
                  <objectSet>
                    <pattern type="File">C:\ProgramData\Microsoft\Windows Defender\* [*]</pattern>
                    <pattern type="File">C:\Intel\* [*]</pattern>
                    <pattern type="File">C:\Drive* [*]</pattern>
                    <pattern type="File">C:\Offline\* [*]</pattern>
                    <pattern type="File">D:\* [*]</pattern>
                  </objectSet>
                </unconditionalExclude>
              </rules>
            </role>
          </component>
          <component type="Documents" context="User">
            <displayName>Exclude_User</displayName>
            <role role="Data">
              <rules>
                <unconditionalExclude>
                  <objectSet>
                    <pattern type="File">%CSIDL_LOCAL_APPDATA%\Temp\* [*]</pattern>
                  </objectSet>
                </unconditionalExclude>
              </rules>
            </role>
          </component>
        </migration>
        """;

    private static RootItem Dir(string name) => new(name, $@"C:\{name}", IsDirectory: true, false, false);

    [Fact]
    public void Detects_root_patterns_only()
    {
        var template = UncondExcludeTemplate.Parse(Template);

        Assert.Equal(["Intel", "Drive*", "Offline"], template.RootPatterns);
        Assert.True(template.IsExcludedByDefault(Dir("Drivers")));
        Assert.True(template.IsExcludedByDefault(Dir("intel")));
        Assert.False(template.IsExcludedByDefault(Dir("Dados")));
    }

    [Fact]
    public void Render_replaces_root_entries_and_keeps_the_rest()
    {
        var template = UncondExcludeTemplate.Parse(Template);

        var xml = template.Render([Dir("Intel"), Dir("Dados")]);
        var patterns = XDocument.Parse(xml).Descendants("pattern").Select(p => p.Value).ToList();

        Assert.Contains(@"C:\ProgramData\Microsoft\Windows Defender\* [*]", patterns);
        Assert.Contains(@"D:\* [*]", patterns);
        Assert.Contains(@"%CSIDL_LOCAL_APPDATA%\Temp\* [*]", patterns);
        Assert.Contains(@"C:\Intel\* [*]", patterns);
        Assert.Contains(@"C:\Dados\* [*]", patterns);
        Assert.DoesNotContain(@"C:\Drive* [*]", patterns);
        Assert.DoesNotContain(@"C:\Offline\* [*]", patterns);

        // O modelo original não muda.
        Assert.Contains("Drive*", template.RootPatterns);
    }

    [Fact]
    public void Empty_template_renders_selected_items() =>
        Assert.Contains(@"C:\Temp\* [*]", UncondExcludeTemplate.Empty().Render([Dir("Temp")]));
}
