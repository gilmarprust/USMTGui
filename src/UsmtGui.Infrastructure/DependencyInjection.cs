using System.Runtime.Versioning;
using Microsoft.Extensions.DependencyInjection;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Services;
using UsmtGui.Infrastructure.Environment;
using UsmtGui.Infrastructure.Persistence;
using UsmtGui.Infrastructure.Processes;
using UsmtGui.Infrastructure.Windows;

namespace UsmtGui.Infrastructure;

public static class DependencyInjection
{
    [SupportedOSPlatform("windows")]
    public static IServiceCollection AddUsmtGui(this IServiceCollection services, string baseDirectory)
    {
        var settings = UsmtEnvironment.LoadSettings(baseDirectory);

        services.AddSingleton(settings);
        services.AddSingleton<IUsmtEnvironment>(new UsmtEnvironment(baseDirectory, settings));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IFileSystem, PhysicalFileSystem>();
        services.AddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<IDirectorySizeCalculator, DirectorySizeCalculator>();
        services.AddSingleton<IAccountResolver, WindowsAccountResolver>();
        services.AddSingleton<IUserProfileProvider, RegistryUserProfileProvider>();
        services.AddSingleton<IRootItemProvider>(_ => new SystemDriveRootItemProvider());
        services.AddSingleton<IPresetRepository, JsonPresetRepository>();
        services.AddSingleton<IAppStateStore, JsonAppStateStore>();
        services.AddSingleton<IWorkspaceCatalog, WorkspaceCatalog>();

        services.AddTransient<ScanStateService>();
        services.AddTransient<LoadStateService>();
        services.AddTransient<ConfigXmlService>();
        services.AddTransient<XmlValidationService>();
        return services;
    }
}
