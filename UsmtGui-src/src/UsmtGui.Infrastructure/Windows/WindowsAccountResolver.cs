using System.Runtime.Versioning;
using System.Security.Principal;
using UsmtGui.Application.Abstractions;

namespace UsmtGui.Infrastructure.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsAccountResolver : IAccountResolver
{
    public string? TryResolve(string sid)
    {
        try
        {
            return new SecurityIdentifier(sid).Translate(typeof(NTAccount)).Value;
        }
        catch (Exception ex) when (ex is IdentityNotMappedException or ArgumentException or SystemException)
        {
            return null;
        }
    }
}
