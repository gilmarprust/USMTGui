namespace UsmtGui.Setup.Components;

public enum StatusLevel
{
    Ok,
    Warning,
    Missing,
}

public sealed class ComponentStatus
{
    public ComponentStatus(StatusLevel level, string text)
    {
        Level = level;
        Text = text;
    }

    public StatusLevel Level { get; }

    public string Text { get; }

    /// <summary>Ok e Warning permitem abrir o UsmtGui; Missing não.</summary>
    public bool IsOk => Level != StatusLevel.Missing;

    public static ComponentStatus Ok(string text) => new(StatusLevel.Ok, text);

    public static ComponentStatus Warning(string text) => new(StatusLevel.Warning, text);

    public static ComponentStatus Missing(string text) => new(StatusLevel.Missing, text);
}

/// <summary>Recebe log e progresso das operações (a janela repassa para a UI thread).</summary>
public interface ISetupReporter
{
    void Log(string message);

    /// <summary>percent nulo = progresso indeterminado.</summary>
    void Progress(int? percent, string text);
}
