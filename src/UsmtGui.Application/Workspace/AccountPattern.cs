using System.Text.RegularExpressions;

namespace UsmtGui.Application.Workspace;

/// <summary>Padrões de conta do /ue (ex.: *\Administrador, DOMINIO\*).</summary>
public static class AccountPattern
{
    public static bool Matches(string pattern, string account)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return false;
        var regex = "^" + Regex.Escape(pattern.Trim()).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        return Regex.IsMatch(account, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    }
}
