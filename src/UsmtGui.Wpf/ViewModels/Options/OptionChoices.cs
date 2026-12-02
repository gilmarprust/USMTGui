using UsmtGui.Domain.Options;

namespace UsmtGui.Wpf.ViewModels.Options;

/// <summary>Rótulos das opções em português para os ComboBoxes.</summary>
public static class OptionChoices
{
    public const string NoConfigFile = "(nenhum)";

    public static IReadOnlyList<Choice<VerbosityLevel>> Verbosity { get; } =
    [
        new(VerbosityLevel.ErrorsAndWarnings, "0 - Erros e avisos"),
        new(VerbosityLevel.Verbose, "1 - Detalhado"),
        new(VerbosityLevel.ErrorsAndStatus, "4 - Erros, avisos e status"),
        new(VerbosityLevel.VerboseAndStatus, "5 - Detalhado e status"),
        new(VerbosityLevel.ErrorsAndDebugger, "8 - Erros no depurador"),
        new(VerbosityLevel.VerboseAndDebugger, "9 - Detalhado no depurador"),
        new(VerbosityLevel.StatusAndDebugger, "12 - Status no depurador"),
        new(VerbosityLevel.All, "13 - Tudo"),
    ];

    public static IReadOnlyList<Choice<EfsMode>> Efs { get; } =
    [
        new(EfsMode.Abort, "Abortar (padrão do USMT)"),
        new(EfsMode.Skip, "/efs:skip - ignorar arquivos EFS"),
        new(EfsMode.DecryptCopy, "/efs:decryptcopy - copiar descriptografado"),
        new(EfsMode.CopyRaw, "/efs:copyraw - copiar criptografado"),
        new(EfsMode.Hardlink, "/efs:hardlink - só com store hardlink"),
    ];

    public static IReadOnlyList<Choice<StoreType>> StoreTypes { get; } =
    [
        new(StoreType.Compressed, "Compactado (padrão)"),
        new(StoreType.Uncompressed, "Sem compactação (/nocompress)"),
        new(StoreType.Hardlink, "Hardlink (/hardlink /nocompress)"),
    ];

    public static IReadOnlyList<Choice<UserSelectionMode>> UserModes { get; } =
    [
        new(UserSelectionMode.Selected, "Usuários escolhidos (/ue:* /ui)"),
        new(UserSelectionMode.All, "Todos os usuários (/all)"),
        new(UserSelectionMode.LastLogon, "Último logon (/uel)"),
    ];

    public static IReadOnlyList<Choice<string>> EncryptionStrengths { get; } =
    [
        new(string.Empty, "Padrão do USMT"),
        new("AES", "AES"),
        new("AES_128", "AES_128"),
        new("AES_192", "AES_192"),
        new("AES_256", "AES_256"),
        new("3DES", "3DES"),
        new("3DES_112", "3DES_112"),
    ];
}
