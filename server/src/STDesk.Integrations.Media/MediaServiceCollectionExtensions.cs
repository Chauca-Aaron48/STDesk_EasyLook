using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using STDesk.Core.Integrations;
using STDesk.Integrations.Media.Adapters;
using STDesk.Integrations.Media.Ports;
using STDesk.Platform.Windows;

namespace STDesk.Integrations.Media;

/// <summary>Punto de entrada del plugin: registra todo lo que la integración necesita.</summary>
public static class MediaServiceCollectionExtensions
{
    /// <summary>
    /// Registra la integración de media. El servidor solo llama a este método; los detalles
    /// (qué adaptador se usa, qué clases son internas) quedan escondidos dentro del plugin.
    /// </summary>
    /// <remarks>
    /// "this IServiceCollection" lo convierte en un método de extensión: se llama como si fuera
    /// un método más de IServiceCollection → <c>services.AddMediaIntegration()</c>.
    /// </remarks>
    public static IServiceCollection AddMediaIntegration(this IServiceCollection services)
    {
        services.AddWindowsPlatform();
        services.TryAddSingleton<IMediaController, WindowsMediaController>();

        // Se registra como IIntegration: el núcleo pide "todas las IIntegration" y recibe esta
        // junto con las demás, sin saber qué clase concreta es.
        services.AddSingleton<IIntegration, MediaIntegration>();
        return services;
    }
}
