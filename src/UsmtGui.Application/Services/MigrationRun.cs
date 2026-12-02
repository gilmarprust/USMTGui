using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Commands;
using UsmtGui.Application.Progress;
using UsmtGui.Application.Validation;
using UsmtGui.Domain.Migration;

namespace UsmtGui.Application.Services;

public sealed record MigrationRunResult(
    UsmtCommand Command,
    int ExitCode,
    TimeSpan Duration,
    string LogFile)
{
    public bool Succeeded => UsmtExitCode.IsSuccess(ExitCode);

    public string Message => UsmtExitCode.Describe(ExitCode);
}

/// <summary>Informações conhecidas assim que o processo vai iniciar (caminhos do log, store).</summary>
public sealed record MigrationRunStarted(UsmtCommand Command, string LogFile, string? ProgressFile, string StorePath);

/// <summary>Quem acompanha a execução: saída do console, arquivo /progress e início.</summary>
public sealed record MigrationObserver(
    IProgress<ProcessOutputLine>? Output = null,
    IProgress<ProgressUpdate>? Progress = null,
    IProgress<MigrationRunStarted>? Started = null,
    IProgress<IReadOnlyList<LogLine>>? Log = null);

public sealed class ValidationFailedException(IReadOnlyList<ValidationIssue> issues)
    : Exception(string.Join(Environment.NewLine, issues.Select(i => i.Message)))
{
    public IReadOnlyList<ValidationIssue> Issues { get; } = issues;
}
