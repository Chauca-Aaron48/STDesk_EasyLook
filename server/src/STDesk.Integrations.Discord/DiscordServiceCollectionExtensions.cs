using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using STDesk.Core.Integrations;
using STDesk.Integrations.Discord.Adapters;
using STDesk.Integrations.Discord.Ports;

namespace STDesk.Integrations.Discord;

/// <summary>Punto de entrada del plugin de Discord.</summary>
public static class DiscordServiceCollectionExtensions
{
    /// <summary>
    /// Registra la integración de Discord. Sin Client ID o Client Secret en
    /// <paramref name="options"/>, la integración se carga igual pero solo avisa de que falta
    /// configurarla.
    /// </summary>
    public static IServiceCollection AddDiscordIntegration(this IServiceCollection services, DiscordOptions options)
    {
        services.AddSingleton(options);
        services.TryAddSingleton<IDiscordIpc, NamedPipeDiscordIpc>();
        services.TryAddSingleton<IDiscordOAuth, HttpDiscordOAuth>();
        services.TryAddSingleton<IDiscordTokenStore, ProtectedFileTokenStore>();
        services.TryAddSingleton<IAppIconReader, WindowsAppIconReader>();
        services.TryAddSingleton<IDiscordAvatarDownloader, HttpDiscordAvatarDownloader>();

        services.AddSingleton<IIntegration, DiscordIntegration>();
        return services;
    }
}
