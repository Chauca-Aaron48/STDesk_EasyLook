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

        // Volumen general con teclas (Windows muestra su indicador) y volumen de cada app
        // con Core Audio. Son puertos distintos: cada uno se podría sustituir por separado.
        services.TryAddSingleton<IVolumeController, KeyboardVolumeController>();
        services.TryAddSingleton<IAudioSessionController, CoreAudioSessionController>();

        services.AddSingleton<IIntegration, AudioIntegration>();
        return services;
    }
}
