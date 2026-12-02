namespace UsmtGui.Domain.Options;

/// <summary>Níveis aceitos por /v (ScanState e LoadState).</summary>
public enum VerbosityLevel
{
    ErrorsAndWarnings = 0,
    Verbose = 1,
    ErrorsAndStatus = 4,
    VerboseAndStatus = 5,
    ErrorsAndDebugger = 8,
    VerboseAndDebugger = 9,
    StatusAndDebugger = 12,
    All = 13,
}
