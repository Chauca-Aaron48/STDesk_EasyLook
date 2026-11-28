using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using STDesk.Core.Integrations;
using STDesk.Integrations.Audio.Adapters;
using STDesk.Integrations.Audio.Ports;
using STDesk.Platform.Windows;

namespace STDesk.Integrations.Audio;

/// <summary>Punto de entrada del plugin de audio.</summary>
public static class AudioServiceCollectionExtensions
{
    public static IServiceCollection AddAudioIntegration(this IServiceCollection services)
    {
        services.AddWindowsPlatform();

        // Para pasar a Core Audio en el futuro, solo cambia esta línea.
        services.TryAddSingleton<IVolumeController, KeyboardVolumeController>();

        services.AddSingleton<IIntegration, AudioIntegration>();
        return services;
    }
}
