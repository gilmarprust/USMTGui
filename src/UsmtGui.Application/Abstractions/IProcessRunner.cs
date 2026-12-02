namespace UsmtGui.Application.Abstractions;

public sealed record ProcessOutputLine(string Text, bool IsError);

public sealed record ProcessResult(int ExitCode, TimeSpan Duration);

public interface IProcessRunner
{
    /// <summary>
    /// Executa o processo sem bloquear a UI. A saída chega por <paramref name="output"/>
    /// (IProgress publica no contexto de sincronização de quem o criou, ou seja, no Dispatcher).
    /// O cancelamento encerra a árvore de processos.
    /// </summary>
    Task<ProcessResult> RunAsync(
        string fileName,
        string arguments,
        string workingDirectory,
        IProgress<ProcessOutputLine>? output,
        CancellationToken cancellationToken);
}
