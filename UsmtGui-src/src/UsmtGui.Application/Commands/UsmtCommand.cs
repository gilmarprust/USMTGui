using System.Text;

namespace UsmtGui.Application.Commands;

/// <summary>Um argumento da linha de comando. Segredos (chave de criptografia, senha) são mascarados na exibição.</summary>
public sealed record UsmtArgument(string Text, bool IsSecret = false)
{
    public string Display => IsSecret ? MaskSecret(Text) : Text;

    private static string MaskSecret(string text)
    {
        var colon = text.IndexOf(':');
        return colon < 0 ? text : text[..(colon + 1)] + "********";
    }
}

public sealed record UsmtCommand(string Executable, IReadOnlyList<UsmtArgument> Arguments)
{
    public string ArgumentString => string.Join(' ', Arguments.Select(a => a.Text));

    /// <summary>Linha completa para exibir na prévia ou no log, sem segredos.</summary>
    public string DisplayString
    {
        get
        {
            var sb = new StringBuilder(CommandLine.Quote(Executable));
            foreach (var argument in Arguments)
            {
                sb.Append(' ').Append(argument.Display);
            }

            return sb.ToString();
        }
    }
}

public static class CommandLine
{
    /// <summary>Coloca aspas quando necessário. Remove a barra final para não escapar a aspa de fechamento.</summary>
    public static string Quote(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var trimmed = TrimTrailingSeparator(value);
        if (trimmed.Contains('"'))
        {
            throw new ArgumentException($"Valor com aspas não é suportado: {value}", nameof(value));
        }

        return trimmed.Length == 0 || trimmed.Any(c => char.IsWhiteSpace(c) || c is '&' or '(' or ')' or '^' or ',' or ';')
            ? $"\"{trimmed}\""
            : trimmed;
    }

    /// <summary>Monta /opcao:valor com o valor entre aspas quando preciso.</summary>
    public static string Option(string name, string value) => $"/{name}:{Quote(value)}";

    private static string TrimTrailingSeparator(string value)
    {
        // Mantém "C:\" como está; remove a barra em "D:\Store\".
        if (value.Length > 3 && (value.EndsWith('\\') || value.EndsWith('/')))
        {
            return value.TrimEnd('\\', '/');
        }

        return value;
    }
}
