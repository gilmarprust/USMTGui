using System.Text.Json;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Workspace;

namespace UsmtGui.Infrastructure.Persistence;

/// <summary>Config\state.json: preset ativo e resumo das últimas execuções.</summary>
public sealed class JsonAppStateStore(IUsmtEnvironment environment) : IAppStateStore
{
    private string FilePath => Path.Combine(environment.Paths.ConfigDirectory, "state.json");

    public async Task<AppState> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(FilePath)) return new AppState();

        try
        {
            await using var stream = File.OpenRead(FilePath);
            return await JsonSerializer.DeserializeAsync<AppState>(stream, JsonOptions.Default, cancellationToken).ConfigureAwait(false)
                ?? new AppState();
        }
        catch (JsonException)
        {
            // Arquivo corrompido não pode impedir a aplicação de abrir.
            return new AppState();
        }
    }

    public async Task SaveAsync(AppState state, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(environment.Paths.ConfigDirectory);
        var temp = FilePath + ".tmp";
        await using (var stream = File.Create(temp))
        {
            await JsonSerializer.SerializeAsync(stream, state, JsonOptions.Default, cancellationToken).ConfigureAwait(false);
        }

        File.Move(temp, FilePath, overwrite: true);
    }
}
