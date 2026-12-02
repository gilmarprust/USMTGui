using UsmtGui.Application.Workspace;
using UsmtGui.Domain.Options;

namespace UsmtGui.Application.Validation;

public enum IssueSeverity
{
    /// <summary>Recomendação da Microsoft; não impede a execução.</summary>
    Recommendation,

    /// <summary>Combinação inválida; impede a execução.</summary>
    Error,
}

public sealed record ValidationIssue(string Message, IssueSeverity Severity = IssueSeverity.Error);

/// <summary>Regras de combinação de opções documentadas pela Microsoft para o USMT 10.</summary>
public static class OptionsValidator
{
    public static IReadOnlyList<ValidationIssue> Validate(ScanStateOptions options)
    {
        var issues = new List<ValidationIssue>();
        ValidateCommon(options.Common, issues, isScan: true);

        if (options.UseVolumeShadowCopy && options.Common.StoreType == StoreType.Hardlink)
            issues.Add(new("/vsc não pode ser usado com /hardlink."));

        if (options.Efs == EfsMode.Hardlink && options.Common.StoreType != StoreType.Hardlink)
            issues.Add(new("/efs:hardlink só pode ser usado com store hardlink."));

        return issues;
    }

    public static IReadOnlyList<ValidationIssue> Validate(LoadStateOptions options)
    {
        var issues = new List<ValidationIssue>();
        ValidateCommon(options.Common, issues, isScan: false);

        if (options.EnableLocalAccounts && !options.CreateLocalAccounts)
            issues.Add(new("/lae exige /lac."));

        foreach (var map in options.MoveUsers.Concat(options.MoveDomains))
        {
            if (string.IsNullOrWhiteSpace(map.Source) || string.IsNullOrWhiteSpace(map.Target))
                issues.Add(new("Mapeamentos /mu e /md precisam de origem e destino."));
        }

        return issues;
    }

    public const string MigDocs = "MigDocs.xml";
    public const string MigUser = "MigUser.xml";
    public const string MigApp = "MigApp.xml";

    /// <summary>
    /// Recomendações de uso (USMT best practices, learn.microsoft.com). Não bloqueiam a execução.
    /// </summary>
    public static IReadOnlyList<ValidationIssue> Recommend(MigrationPreset preset)
    {
        var tips = new List<ValidationIssue>();
        var scan = preset.ScanState;
        var load = preset.LoadState;

        // "Specify the same set of mig*.xml files in both the ScanState and the LoadState tools."
        // O modelo de exclusões só tem efeito no ScanState, por isso não entra na comparação.
        var scanXml = Names(scan.Common.MigrationXmlFiles).Where(f => !Same(f, scan.UncondExcludeTemplate)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var loadXml = Names(load.Common.MigrationXmlFiles).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!scanXml.SetEquals(loadXml))
        {
            var onlyScan = scanXml.Except(loadXml, StringComparer.OrdinalIgnoreCase).ToList();
            var onlyLoad = loadXml.Except(scanXml, StringComparer.OrdinalIgnoreCase).ToList();
            var detail = string.Join("; ", new[]
            {
                onlyScan.Count > 0 ? $"só no ScanState: {Describe(onlyScan)}" : null,
                onlyLoad.Count > 0 ? $"só no LoadState: {Describe(onlyLoad)}" : null,
            }.Where(s => s is not null));
            tips.Add(new($"Use os mesmos XMLs (/i) no ScanState e no LoadState ({detail}).", IssueSeverity.Recommendation));
        }

        // MigApp.xml original só é recomendado quando não há um XML personalizado de aplicativos (ex.: MigApplications.xml).
        if (!scanXml.Contains(MigApp) && !scanXml.Any(XmlFileClassifier.IsCustomApplicationsXml))
            tips.Add(new("Nenhum XML de aplicativos selecionado: inclua o MigApp.xml (original) ou um personalizado para migrar as configurações de aplicativos.", IssueSeverity.Recommendation));

        if (!scan.Common.ContinueOnError && !scan.UseVolumeShadowCopy)
            tips.Add(new("Sem /c e sem /vsc, o ScanState para no primeiro arquivo que não conseguir copiar.", IssueSeverity.Recommendation));

        if (scan.Common.Encryption.Enabled && !string.IsNullOrEmpty(scan.Common.Encryption.Key))
            tips.Add(new("A chave de criptografia fica gravada no preset. Prefira /keyfile.", IssueSeverity.Recommendation));

        if (load.CreateLocalAccounts && load.EnableLocalAccounts && string.IsNullOrEmpty(load.LocalAccountPassword))
            tips.Add(new("/lae sem senha cria contas locais habilitadas e sem senha (o USMT não migra senhas).", IssueSeverity.Recommendation));

        return tips;
    }

    private static string Describe(IEnumerable<string> files) =>
        string.Join(", ", files.Select(f => XmlFileClassifier.Classify(f) is { } kind ? $"{f} ({XmlFileClassifier.Label(kind).ToLowerInvariant()})" : f));

    private static IEnumerable<string> Names(IEnumerable<string> files) => files.Select(Path.GetFileName).OfType<string>();

    private static bool Same(string a, string b) => string.Equals(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);

    private static void ValidateCommon(CommonOptions common, List<ValidationIssue> issues, bool isScan)
    {
        // "Don't use MigUser.xml and MigDocs.xml together" (duplica arquivos no destino).
        var names = Names(common.MigrationXmlFiles).ToList();
        if (names.Contains(MigDocs, StringComparer.OrdinalIgnoreCase) && names.Contains(MigUser, StringComparer.OrdinalIgnoreCase))
            issues.Add(new("Não use MigDocs.xml e MigUser.xml juntos: a Microsoft não recomenda e os arquivos podem ser duplicados."));

        if (common.MigrationXmlFiles.Count == 0 && string.IsNullOrWhiteSpace(common.ConfigFile))
            issues.Add(new("Informe ao menos um XML de regras (/i)."));

        var encryption = common.Encryption;
        if (encryption.Enabled)
        {
            if (common.StoreType != StoreType.Compressed)
                issues.Add(new(isScan ? "/encrypt não pode ser usado com /nocompress ou /hardlink." : "/decrypt não pode ser usado com /nocompress ou /hardlink."));

            var hasKey = !string.IsNullOrEmpty(encryption.Key);
            var hasKeyFile = !string.IsNullOrEmpty(encryption.KeyFile);
            if (hasKey == hasKeyFile)
                issues.Add(new("Informe a chave (/key) ou o arquivo de chave (/keyfile), apenas um dos dois."));

            if (hasKey && encryption.Key!.Length is < 8 or > 256)
                issues.Add(new("A chave deve ter entre 8 e 256 caracteres."));
        }

        var users = common.Users;
        switch (users.Mode)
        {
            case UserSelectionMode.Selected when users.IncludedSids.Count == 0:
                issues.Add(new("Selecione ao menos um usuário."));
                break;
            case UserSelectionMode.All when users.ExcludedAccounts.Count > 0:
                issues.Add(new("/all não pode ser combinado com /ue."));
                break;
            case UserSelectionMode.LastLogon when users.LastLogonDays is null && users.LastLogonSince is null:
                issues.Add(new("Informe os dias ou a data para /uel."));
                break;
        }

        if (common.RetryCount is < 0) issues.Add(new("/r não pode ser negativo."));
        if (common.RetryWaitSeconds is < 0) issues.Add(new("/w não pode ser negativo."));
    }
}
