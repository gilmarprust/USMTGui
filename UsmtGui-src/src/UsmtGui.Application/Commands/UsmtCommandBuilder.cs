using UsmtGui.Domain.Options;

namespace UsmtGui.Application.Commands;

/// <summary>Converte as opções do domínio em linhas de comando do ScanState/LoadState.</summary>
public static class UsmtCommandBuilder
{
    public static UsmtCommand BuildScanState(string executable, ScanStateOptions options, CommandContext context)
    {
        var args = new List<UsmtArgument> { new(CommandLine.Quote(context.StorePath)) };

        AddXmlFiles(args, options.Common, context, context.GeneratedExcludeXml);

        if (options.Overwrite) args.Add(new("/o"));
        if (options.LocalOnly) args.Add(new("/localonly"));
        if (options.UseVolumeShadowCopy) args.Add(new("/vsc"));
        if (options.ScanApps) args.Add(new("/apps"));
        if (options.DisableTelemetry) args.Add(new("/tel:off"));

        AddStoreType(args, options.Common.StoreType);
        AddEncryption(args, options.Common.Encryption, "encrypt");

        if (options.Efs != EfsMode.Abort)
        {
            args.Add(new($"/efs:{options.Efs.ToString().ToLowerInvariant()}"));
        }

        AddUsers(args, options.Common.Users, context);
        AddLogging(args, options.Common, context);

        if (options.ListFiles && context.ListFilesPath is { } listFiles)
        {
            args.Add(new(CommandLine.Option("listfiles", listFiles)));
        }

        if (options.EstimateSize && context.EstimatePath is { } estimate)
        {
            args.Add(new(CommandLine.Option("p", estimate)));
        }

        AddAdditional(args, options.Common);
        return new UsmtCommand(executable, args);
    }

    public static UsmtCommand BuildLoadState(string executable, LoadStateOptions options, CommandContext context)
    {
        var args = new List<UsmtArgument> { new(CommandLine.Quote(context.StorePath)) };

        AddXmlFiles(args, options.Common, context, generatedExclude: null);
        AddStoreType(args, options.Common.StoreType);
        AddEncryption(args, options.Common.Encryption, "decrypt");
        AddUsers(args, options.Common.Users, context);

        foreach (var map in options.MoveDomains)
        {
            args.Add(new(CommandLine.Option("md", $"{map.Source}:{map.Target}")));
        }

        foreach (var map in options.MoveUsers)
        {
            args.Add(new(CommandLine.Option("mu", $"{map.Source}:{map.Target}")));
        }

        if (options.CreateLocalAccounts)
        {
            args.Add(string.IsNullOrEmpty(options.LocalAccountPassword)
                ? new("/lac")
                : new(CommandLine.Option("lac", options.LocalAccountPassword), IsSecret: true));

            if (options.EnableLocalAccounts) args.Add(new("/lae"));
        }

        AddLogging(args, options.Common, context);
        AddAdditional(args, options.Common);
        return new UsmtCommand(executable, args);
    }

    /// <summary>scanstate /genconfig:arquivo /i:... /v /l (e /o para sobrescrever um Config.xml existente).</summary>
    public static UsmtCommand BuildGenConfig(string executable, string configPath, CommonOptions common, CommandContext context, bool overwrite)
    {
        var args = new List<UsmtArgument> { new(CommandLine.Option("genconfig", configPath)) };
        if (overwrite) args.Add(new("/o"));
        foreach (var xml in common.MigrationXmlFiles)
        {
            args.Add(new(CommandLine.Option("i", context.ResolveXml(xml))));
        }

        args.Add(new($"/v:{(int)common.Verbosity}"));
        args.Add(new(CommandLine.Option("l", context.LogFile)));
        return new UsmtCommand(executable, args);
    }

    private static void AddXmlFiles(List<UsmtArgument> args, CommonOptions common, CommandContext context, string? generatedExclude)
    {
        foreach (var xml in common.MigrationXmlFiles)
        {
            args.Add(new(CommandLine.Option("i", context.ResolveXml(xml))));
        }

        if (generatedExclude is not null)
        {
            args.Add(new(CommandLine.Option("i", generatedExclude)));
        }

        if (!string.IsNullOrWhiteSpace(common.ConfigFile))
        {
            args.Add(new(CommandLine.Option("config", context.ResolveXml(common.ConfigFile))));
        }
    }

    private static void AddStoreType(List<UsmtArgument> args, StoreType storeType)
    {
        switch (storeType)
        {
            case StoreType.Uncompressed:
                args.Add(new("/nocompress"));
                break;
            case StoreType.Hardlink:
                args.Add(new("/hardlink"));
                args.Add(new("/nocompress"));
                break;
        }
    }

    private static void AddEncryption(List<UsmtArgument> args, EncryptionOptions encryption, string switchName)
    {
        if (!encryption.Enabled) return;

        args.Add(new(string.IsNullOrWhiteSpace(encryption.Strength) ? $"/{switchName}" : $"/{switchName}:{encryption.Strength}"));
        if (!string.IsNullOrEmpty(encryption.KeyFile))
        {
            args.Add(new(CommandLine.Option("keyfile", encryption.KeyFile)));
        }
        else if (!string.IsNullOrEmpty(encryption.Key))
        {
            args.Add(new(CommandLine.Option("key", encryption.Key), IsSecret: true));
        }
    }

    private static void AddUsers(List<UsmtArgument> args, UserSelection users, CommandContext context)
    {
        switch (users.Mode)
        {
            case UserSelectionMode.All:
                args.Add(new("/all"));
                return;

            case UserSelectionMode.LastLogon:
                if (users.LastLogonSince is { } since)
                    args.Add(new($"/uel:{since:yyyy'/'MM'/'dd}"));
                else
                    args.Add(new($"/uel:{users.LastLogonDays ?? 0}"));
                break;

            case UserSelectionMode.Selected:
                // Exclui todos e inclui só os escolhidos: /ui tem precedência sobre /ue.
                args.Add(new("/ue:*"));
                foreach (var sid in users.IncludedSids)
                {
                    if (users.UseSidInCommand)
                    {
                        args.Add(new(CommandLine.Option("ui", sid)));
                        continue;
                    }

                    if (!context.ResolvedAccounts.TryGetValue(sid, out var account))
                    {
                        throw new InvalidOperationException($"O SID {sid} não foi resolvido para uma conta.");
                    }

                    args.Add(new(CommandLine.Option("ui", account)));
                }

                break;
        }

        foreach (var excluded in users.ExcludedAccounts)
        {
            args.Add(new(CommandLine.Option("ue", excluded)));
        }
    }

    private static void AddLogging(List<UsmtArgument> args, CommonOptions common, CommandContext context)
    {
        args.Add(new($"/v:{(int)common.Verbosity}"));
        args.Add(new(CommandLine.Option("l", context.LogFile)));
        if (common.WriteProgressLog && context.ProgressFile is { } progress)
        {
            args.Add(new(CommandLine.Option("progress", progress)));
        }

        if (common.ContinueOnError) args.Add(new("/c"));
        if (common.RetryCount is { } retry) args.Add(new($"/r:{retry}"));
        if (common.RetryWaitSeconds is { } wait) args.Add(new($"/w:{wait}"));
    }

    private static void AddAdditional(List<UsmtArgument> args, CommonOptions common)
    {
        if (!string.IsNullOrWhiteSpace(common.AdditionalArguments))
        {
            args.Add(new(common.AdditionalArguments.Trim()));
        }
    }
}
