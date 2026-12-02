namespace UsmtGui.Domain.Migration;

/// <summary>Códigos de retorno do USMT mais comuns e sua descrição.</summary>
public static class UsmtExitCode
{
    public const int Success = 0;
    public const int DisplayHelp = 1;
    public const int Canceled = 2;
    public const int CompletedWithNonFatalErrors = 3;

    private static readonly Dictionary<int, string> Descriptions = new()
    {
        [0] = "Concluído com sucesso.",
        [1] = "Ajuda exibida (nenhuma migração executada).",
        [2] = "Operação cancelada.",
        [3] = "Concluído com erros não fatais (/c). Verifique o log.",
        [11] = "Parâmetros inválidos na linha de comando.",
        [12] = "Opção de linha de comando muito longa.",
        [13] = "Não foi possível criar o arquivo de log.",
        [14] = "/lac é obrigatório para criar contas locais ausentes.",
        [26] = "Falha na inicialização do USMT.",
        [27] = "Local do store inválido.",
        [28] = "Não foi possível localizar os arquivos XML de regras.",
        [29] = "Falha ao iniciar o mecanismo de migração.",
        [31] = "Não foi possível localizar as unidades de migração.",
        [32] = "Falha ao definir o tipo de migração.",
        [33] = "Não foi possível ler a chave de criptografia.",
        [34] = "Permissões insuficientes. Execute como administrador.",
        [35] = "Não foi possível excluir o store existente.",
        [36] = "Plataforma não suportada.",
        [38] = "Store corrompido ou não criptografado.",
        [39] = "Não foi possível ler o Config.xml.",
        [40] = "Não foi possível criar o log de progresso.",
        [42] = "Store corrompido.",
        [61] = "Falha ao processar a migração.",
        [71] = "Falha na inicialização da migração.",
    };

    public static bool IsSuccess(int code) => code is Success or CompletedWithNonFatalErrors;

    public static string Describe(int code) =>
        Descriptions.TryGetValue(code, out var text) ? text : $"Código de retorno {code}. Consulte o log do USMT.";
}
