using System.Runtime.Versioning;
using Microsoft.Win32;
using UsmtGui.Application.Abstractions;
using UsmtGui.Domain.Users;

namespace UsmtGui.Infrastructure.Windows;

/// <summary>Lê HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList.</summary>
[SupportedOSPlatform("windows")]
public sealed class RegistryUserProfileProvider(IAccountResolver accountResolver) : IUserProfileProvider
{
    private const string ProfileListKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";

    public Task<IReadOnlyList<UserProfile>> GetProfilesAsync(CancellationToken cancellationToken = default) =>
        // O registro e a tradução de SID podem consultar o domínio: fora da thread da UI.
        Task.Run<IReadOnlyList<UserProfile>>(() => ReadProfiles(cancellationToken), cancellationToken);

    private List<UserProfile> ReadProfiles(CancellationToken cancellationToken)
    {
        using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var list = hive.OpenSubKey(ProfileListKey);
        if (list is null) return [];

        var machine = System.Environment.MachineName;
        var profiles = new List<UserProfile>();
        foreach (var sid in list.GetSubKeyNames())
        {
            cancellationToken.ThrowIfCancellationRequested();

            // .bak aparece em perfis temporários/corrompidos; não é migrável.
            if (!sid.StartsWith("S-1-5-21-", StringComparison.Ordinal) && !sid.StartsWith("S-1-12-1-", StringComparison.Ordinal))
                continue;

            using var key = list.OpenSubKey(sid);
            var path = key?.GetValue("ProfileImagePath") as string;
            if (string.IsNullOrWhiteSpace(path)) continue;

            var account = accountResolver.TryResolve(sid);
            profiles.Add(new UserProfile(
                Sid: sid,
                AccountName: account,
                ProfilePath: System.Environment.ExpandEnvironmentVariables(path),
                LastUse: ReadLastLoad(key!),
                IsLocalAccount: account?.StartsWith(machine + "\\", StringComparison.OrdinalIgnoreCase) == true));
        }

        return profiles.OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static DateTimeOffset? ReadLastLoad(RegistryKey key)
    {
        if (key.GetValue("LocalProfileLoadTimeHigh") is int high && key.GetValue("LocalProfileLoadTimeLow") is int low)
        {
            var fileTime = ((long)(uint)high << 32) | (uint)low;
            if (fileTime > 0) return DateTimeOffset.FromFileTime(fileTime);
        }

        return null;
    }
}
