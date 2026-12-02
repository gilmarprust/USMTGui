using System.Globalization;

namespace UsmtGui.Application.Progress;

public sealed record ProgressUpdate(string Key, string Value)
{
    public int? Percentage =>
        Key.Equals("totalPercentageCompleted", StringComparison.OrdinalIgnoreCase)
        && int.TryParse(Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var percent)
            ? percent
            : null;

    public bool IsPhase => Key.Equals("PHASE", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Lê linhas do arquivo /progress do USMT. As linhas são CSV com data, hora, tempo
/// decorrido, computador e um par chave/valor no fim (ex.: "totalPercentageCompleted, 45").
/// </summary>
public static class ProgressLogParser
{
    public static ProgressUpdate? Parse(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;

        var parts = line.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return null;

        var key = parts[^2];
        var value = parts[^1];
        return key.Length == 0 ? null : new ProgressUpdate(key, value);
    }
}
