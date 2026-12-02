using UsmtGui.Application.Validation;
using UsmtGui.Domain.Options;

namespace UsmtGui.Tests;

public class ValidatorTests
{
    private static ScanStateOptions Valid() => new()
    {
        Common = new CommonOptions { MigrationXmlFiles = ["MigDocs.xml"], Users = UserSelection.AllUsers },
    };

    [Fact]
    public void Valid_options_have_no_issues() => Assert.Empty(OptionsValidator.Validate(Valid()));

    [Fact]
    public void Encrypt_with_nocompress_is_rejected()
    {
        var options = Valid() with
        {
            Common = Valid().Common with
            {
                StoreType = StoreType.Uncompressed,
                Encryption = new EncryptionOptions { Enabled = true, Key = "12345678" },
            },
        };

        Assert.Contains(OptionsValidator.Validate(options), i => i.Message.Contains("/encrypt"));
    }

    [Fact]
    public void Vsc_with_hardlink_is_rejected()
    {
        var options = Valid() with
        {
            UseVolumeShadowCopy = true,
            Common = Valid().Common with { StoreType = StoreType.Hardlink },
        };

        Assert.Contains(OptionsValidator.Validate(options), i => i.Message.Contains("/vsc"));
    }

    [Fact]
    public void Selected_mode_without_users_is_rejected()
    {
        var options = Valid() with { Common = Valid().Common with { Users = new UserSelection() } };

        Assert.Contains(OptionsValidator.Validate(options), i => i.Message.Contains("usuário"));
    }

    [Fact]
    public void Key_and_keyfile_together_are_rejected()
    {
        var options = Valid() with
        {
            Common = Valid().Common with
            {
                Encryption = new EncryptionOptions { Enabled = true, Key = "12345678", KeyFile = "k.txt" },
            },
        };

        Assert.Contains(OptionsValidator.Validate(options), i => i.Message.Contains("/keyfile"));
    }
    [Fact]
    public void MigDocs_and_MigUser_together_are_rejected()
    {
        var options = Valid() with { Common = Valid().Common with { MigrationXmlFiles = ["MigDocs.xml", "migUser.xml"] } };
        Assert.Contains(OptionsValidator.Validate(options), i => i.Message.Contains("MigUser.xml") && i.Severity == IssueSeverity.Error);
    }

    private static MigrationPreset Preset(IReadOnlyList<string> scanXml, IReadOnlyList<string> loadXml) => new()
    {
        Name = "t",
        ScanState = new ScanStateOptions { Common = new CommonOptions { MigrationXmlFiles = scanXml, Users = UserSelection.AllUsers } },
        LoadState = new LoadStateOptions { Common = new CommonOptions { MigrationXmlFiles = loadXml, Users = UserSelection.AllUsers }, EnableLocalAccounts = false },
    };

    [Fact]
    public void Matching_xml_lists_with_MigApp_have_no_recommendations()
    {
        var preset = Preset(["MigDocs.xml", "MigApp.xml", "MigUncondExclude.xml"], ["MigDocs.xml", "MigApp.xml"]);
        Assert.Empty(OptionsValidator.Recommend(preset));
    }

    [Fact]
    public void Different_xml_lists_are_recommended_against()
    {
        var preset = Preset(["MigDocs.xml", "MigApp.xml", "Extra.xml"], ["MigDocs.xml", "MigApp.xml"]);
        Assert.Contains(OptionsValidator.Recommend(preset), i => i.Message.Contains("Extra.xml") && i.Severity == IssueSeverity.Recommendation);
    }

    [Fact]
    public void Missing_MigApp_is_recommended()
    {
        var preset = Preset(["MigDocs.xml"], ["MigDocs.xml"]);
        Assert.Contains(OptionsValidator.Recommend(preset), i => i.Message.Contains("MigApp.xml"));
    }

    [Fact]
    public void Custom_applications_xml_replaces_MigApp()
    {
        var preset = Preset(["MigDocs.xml", "MigApplications.xml", "MigAppData.xml"], ["MigDocs.xml", "MigApplications.xml", "MigAppData.xml"]);
        Assert.Empty(OptionsValidator.Recommend(preset));
    }

    [Fact]
    public void AppData_xml_alone_does_not_count_as_applications_xml()
    {
        var preset = Preset(["MigDocs.xml", "MigAppData.xml"], ["MigDocs.xml", "MigAppData.xml"]);
        Assert.Contains(OptionsValidator.Recommend(preset), i => i.Message.Contains("MigApp.xml"));
    }

    [Fact]
    public void Mismatch_message_says_original_or_custom()
    {
        var preset = Preset(["MigDocs.xml", "MigApp.xml", "Extra.xml"], ["MigApp.xml"]);
        var tip = Assert.Single(OptionsValidator.Recommend(preset));
        Assert.Contains("MigDocs.xml (original)", tip.Message);
        Assert.Contains("Extra.xml (personalizado)", tip.Message);
    }
}
