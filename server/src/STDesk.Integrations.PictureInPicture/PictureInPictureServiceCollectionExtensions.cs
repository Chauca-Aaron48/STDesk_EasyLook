using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using STDesk.Core.Integrations;
using STDesk.Core.Video;
using STDesk.Integrations.PictureInPicture.Adapters;
using STDesk.Integrations.PictureInPicture.Ports;

namespace STDesk.Integrations.PictureInPicture;

/// <summary>Punto de entrada del plugin: registra todo lo que la integración necesita.</summary>
public static class PictureInPictureServiceCollectionExtensions
{
    /// <summary>Registra la integración de imagen en imagen y su fuente de vídeo.</summary>
    public static IServiceCollection AddPictureInPictureIntegration(this IServiceCollection services)
    {
        services.TryAddSingleton<IPipWindowFinder, Win32PipWindowFinder>();
        services.TryAddSingleton<IWindowCapture, GraphicsWindowCapture>();
        // Una sola instancia: lleva la cuenta de qué ventanas ocultó y cuántos teléfonos las ven.
        services.TryAddSingleton<IWindowHider, Win32WindowHider>();

        services.AddSingleton<IIntegration, PictureInPictureIntegration>();
        services.AddSingleton<IVideoSource, PipVideoSource>();
        return services;
    }
}
