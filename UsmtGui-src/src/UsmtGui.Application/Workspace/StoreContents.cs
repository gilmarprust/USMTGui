using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace UsmtGui.Application.Workspace;

/// <summary>Usuário gravado no store pelo ScanState.</summary>
public sealed record StoreUser(string Sid, string? Account, string? ProfilePath)
{
    /// <summary>DOMINIO\Usuario (ou o SID quando o nome não é conhecido).</summary>
    public string DisplayName => Account ?? Sid;

    public string? Domain => Account is { } a && a.IndexOf('\\') is var i and > 0 ? a[..i] : null;

    public string? UserName => Account is { } a ? a[(a.IndexOf('\\') + 1)..] : null;
}

/// <summary>
/// Resumo gravado pela GUI ao fim de cada ScanState bem-sucedido (Logs\&lt;PC&gt;\StoreInfo.json).
/// O LoadState usa para listar os usuários do store sem depender do log do USMT.
/// </summary>
public sealed record StoreManifest
{
    public const string FileName = "StoreInfo.json";

    public required string ComputerName { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public string? PresetName { get; init; }

    public int ExitCode { get; init; }

    public bool Encrypted { get; init; }

    public IReadOnlyList<StoreUser> Users { get; init; } = [];

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string Serialize() => JsonSerializer.Serialize(this, Json);

    public static StoreManifest? TryParse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<StoreManifest>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public enum StoreUsersSource
{
    /// <summary>StoreInfo.json gravado pela GUI.</summary>
    Manifest,

    /// <summary>Linhas "USERTRACK: User selected" do log do ScanState.</summary>
    ScanStateLog,

    /// <summary>Não foi possível identificar: o LoadState restaura todos os usuários do store.</summary>
    Unknown,
}

public sealed record StoreContents(StoreUsersSource Source, IReadOnlyList<StoreUser> Users, StoreManifest? Manifest, string? SourceFile)
{
    public static StoreContents Empty { get; } = new(StoreUsersSource.Unknown, [], null, null);
}

/// <summary>Lê, do log do ScanState, quais usuários foram gravados no store.</summary>
public static partial class ScanStateLogParser
{
    // [0x0803af] Name: D0489FF, Domain: DFS, Profile: C:\Users\D0489FF, SidString: S-1-5-21-..., ID: ...
    [GeneratedRegex(@"Name: (?<name>[^,]*), Domain: (?<domain>[^,]*), Profile: (?<profile>.*?), SidString: (?<sid>S-[0-9-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex DetectedUser();

    // USERTRACK: User selected: S-1-5-21-... (DFS\D0489FF)
    [GeneratedRegex(@"USERTRACK: User selected: (?<sid>S-[0-9-]+)(?: \((?<account>[^)]*)\))?", RegexOptions.CultureInvariant)]
    private static partial Regex SelectedUser();

    public static IReadOnlyList<StoreUser> Parse(IEnumerable<string> lines)
    {
        var detected = new Dictionary<string, (string Account, string? Profile)>(StringComparer.OrdinalIgnoreCase);
        var selected = new List<StoreUser>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in lines)
        {
            if (line.Contains("SidString:", StringComparison.Ordinal) && DetectedUser().Match(line) is { Success: true } d)
            {
                var profile = d.Groups["profile"].Value.Trim();
                detected[d.Groups["sid"].Value] = (
                    $"{d.Groups["domain"].Value.Trim()}\\{d.Groups["name"].Value.Trim()}",
                    profile is "" or "(NULL)" ? null : profile);
                continue;
            }

            if (line.Contains("USERTRACK", StringComparison.Ordinal) && SelectedUser().Match(line) is { Success: true } s)
            {
                var sid = s.Groups["sid"].Value;
                if (!seen.Add(sid)) continue;
                var account = s.Groups["account"].Success ? s.Groups["account"].Value.Trim() : null;
                selected.Add(new StoreUser(sid, string.IsNullOrEmpty(account) ? null : account, null));
            }
        }

        return selected
            .Select(u => detected.TryGetValue(u.Sid, out var info)
                ? u with { Account = u.Account ?? info.Account, ProfilePath = info.Profile }
                : u)
            .ToList();
    }
}
