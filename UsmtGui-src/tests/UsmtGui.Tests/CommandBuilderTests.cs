using UsmtGui.Application.Commands;
using UsmtGui.Domain.Options;

namespace UsmtGui.Tests;

public class CommandBuilderTests
{
    private const string AliceSid = "S-1-5-21-1-2-3-1001";

    private static CommandContext Context(params (string Sid, string Account)[] accounts) => new()
    {
        StorePath = @"E:\USMT\Store\PC01\",
        LogFile = @"E:\USMT\Logs\PC01\scan.log",
        ProgressFile = @"E:\USMT\Logs\PC01\progress.log",
        GeneratedExcludeXml = @"E:\USMT\Logs\PC01\UncondExclude.xml",
        ResolvedAccounts = accounts.ToDictionary(a => a.Sid, a => a.Account),
        ResolveXml = f => Path.IsPathRooted(f) ? f : @"E:\USMT\amd64\" + f,
    };

    private static ScanStateOptions Scan(UserSelection users) => new()
    {
        Common = new CommonOptions { MigrationXmlFiles = ["MigDocs.xml", "MigApp.xml"], Users = users },
    };

    [Fact]
    public void ScanState_selected_users_passes_sid_by_default()
    {
        var options = Scan(new UserSelection { IncludedSids = [AliceSid] });

        var command = UsmtCommandBuilder.BuildScanState("scanstate.exe", options, Context());

        Assert.Equal(
            @"E:\USMT\Store\PC01 /i:E:\USMT\amd64\MigDocs.xml /i:E:\USMT\amd64\MigApp.xml /i:E:\USMT\Logs\PC01\UncondExclude.xml " +
            $@"/o /localonly /tel:off /ue:* /ui:{AliceSid} /v:13 /l:E:\USMT\Logs\PC01\scan.log /progress:E:\USMT\Logs\PC01\progress.log /c",
            command.ArgumentString);
    }

    [Fact]
    public void ScanState_account_mode_uses_resolved_account()
    {
        var options = Scan(new UserSelection { IncludedSids = [AliceSid], UseSidInCommand = false });

        var args = UsmtCommandBuilder.BuildScanState("scanstate.exe", options, Context((AliceSid, @"CORP\Alice Silva"))).ArgumentString;

        Assert.Contains(@"/ue:* /ui:""CORP\Alice Silva""", args);
    }

    [Fact]
    public void ScanState_account_mode_with_unresolved_sid_throws()
    {
        var options = Scan(new UserSelection { IncludedSids = [AliceSid], UseSidInCommand = false });

        Assert.Throws<InvalidOperationException>(() => UsmtCommandBuilder.BuildScanState("scanstate.exe", options, Context()));
    }

    [Fact]
    public void ScanState_hardlink_adds_nocompress_and_efs()
    {
        var options = Scan(UserSelection.AllUsers) with
        {
            Common = Scan(UserSelection.AllUsers).Common with { StoreType = StoreType.Hardlink },
            Efs = EfsMode.Hardlink,
        };

        var args = UsmtCommandBuilder.BuildScanState("scanstate.exe", options, Context()).ArgumentString;

        Assert.Contains("/hardlink /nocompress", args);
        Assert.Contains("/efs:hardlink", args);
        Assert.Contains("/all", args);
        Assert.DoesNotContain("/ue:", args);
    }

    [Fact]
    public void Encryption_key_is_masked_in_display()
    {
        var options = Scan(UserSelection.AllUsers) with
        {
            Common = Scan(UserSelection.AllUsers).Common with
            {
                Encryption = new EncryptionOptions { Enabled = true, Strength = "AES_256", Key = "segredo123" },
            },
        };

        var command = UsmtCommandBuilder.BuildScanState("scanstate.exe", options, Context());

        Assert.Contains("/encrypt:AES_256 /key:segredo123", command.ArgumentString);
        Assert.Contains("/key:********", command.DisplayString);
        Assert.DoesNotContain("segredo123", command.DisplayString);
    }

    [Fact]
    public void LoadState_adds_lac_lae_and_mappings()
    {
        var options = new LoadStateOptions
        {
            Common = new CommonOptions { MigrationXmlFiles = ["MigDocs.xml"], Users = UserSelection.AllUsers },
            MoveUsers = [new(@"PC01\joao", @"PC02\joao")],
        };

        var args = UsmtCommandBuilder.BuildLoadState("loadstate.exe", options, Context()).ArgumentString;

        Assert.Contains("/all", args);
        Assert.Contains(@"/mu:PC01\joao:PC02\joao", args);
        Assert.Contains("/lac /lae", args);
        Assert.DoesNotContain("UncondExclude", args);
    }

    [Fact]
    public void GenConfig_only_uses_allowed_options()
    {
        var common = new CommonOptions { MigrationXmlFiles = ["MigDocs.xml"] };

        var args = UsmtCommandBuilder.BuildGenConfig("scanstate.exe", @"E:\USMT\Config\Config.xml", common, Context(), overwrite: false).ArgumentString;

        Assert.Equal(@"/genconfig:E:\USMT\Config\Config.xml /i:E:\USMT\amd64\MigDocs.xml /v:13 /l:E:\USMT\Logs\PC01\scan.log", args);
    }

    [Theory]
    [InlineData(@"C:\", @"C:\")]
    [InlineData(@"D:\Store\", @"D:\Store")]
    [InlineData(@"D:\Meu Store\", @"""D:\Meu Store""")]
    public void Quote_trims_trailing_separator_and_quotes_spaces(string input, string expected) =>
        Assert.Equal(expected, CommandLine.Quote(input));
}
