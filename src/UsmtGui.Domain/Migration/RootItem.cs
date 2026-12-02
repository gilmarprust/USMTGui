namespace UsmtGui.Domain.Migration;

/// <summary>Arquivo ou pasta da raiz da unidade do sistema (ex.: C:\Drivers).</summary>
public sealed record RootItem(
    string Name,
    string FullPath,
    bool IsDirectory,
    bool IsHiddenOrSystem,
    bool IsWindowsManaged);
