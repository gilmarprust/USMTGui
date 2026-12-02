using UsmtGui.Domain.Options;

namespace UsmtGui.Infrastructure.Persistence;

/// <summary>
/// Presets iniciais, com os parâmetros usados pelo técnico no ScanState e no LoadState.
/// As variações mudam só o Config.xml usado (arquivos Config_*.xml da pasta amd64).
/// </summary>
public static class DefaultPresets
{
    private static readonly string[] ScanXml = ["MigDocs.xml", "MigApplications.xml", "MigUncondExclude.xml", "MigAppData.xml"];
    private static readonly string[] LoadXml = ["MigDocs.xml", "MigApplications.xml", "MigAppData.xml"];

    public static IReadOnlyList<MigrationPreset> All { get; } =
    [
        Create("Padrão", "Parâmetros padrão do técnico, com Config.xml.", "Config.xml"),
        Create("Apps e configurações", "Usa Config_AppsAndSettings.xml.", "Config_AppsAndSettings.xml"),
        Create("Somente apps", "Usa Config_AppsOnly.xml (componentes do Windows desligados por padrão).", "Config_AppsOnly.xml"),
        Create("Somente configurações", "Usa Config_SettingsOnly.xml.", "Config_SettingsOnly.xml"),
    ];

    private static MigrationPreset Create(string name, string description, string configFile) => new()
    {
        Name = name,
        Description = description,
        ScanState = new ScanStateOptions
        {
            // /o /v:13 /c /tel:OFF /localonly /config /i... /ue:* /ui:<SID>
            Common = new CommonOptions
            {
                MigrationXmlFiles = ScanXml,
                ConfigFile = configFile,
                Verbosity = VerbosityLevel.All,
                ContinueOnError = true,
                Users = new UserSelection { Mode = UserSelectionMode.Selected, UseSidInCommand = true },
            },
            Overwrite = true,
            LocalOnly = true,
            UseVolumeShadowCopy = false,
            DisableTelemetry = true,
            UseRootExclusions = true,
        },
        LoadState = new LoadStateOptions
        {
            // /v:13 /c /SF /progress /i... /ue:* /ui:<SID>
            Common = new CommonOptions
            {
                MigrationXmlFiles = LoadXml,
                Verbosity = VerbosityLevel.All,
                ContinueOnError = true,
                WriteProgressLog = true,
                Users = new UserSelection { Mode = UserSelectionMode.Selected, UseSidInCommand = true },
                // /SF não está na documentação pública do LoadState; mantido do parâmetro original.
                AdditionalArguments = "/SF",
            },
            CreateLocalAccounts = false,
            EnableLocalAccounts = false,
        },
    };
}
