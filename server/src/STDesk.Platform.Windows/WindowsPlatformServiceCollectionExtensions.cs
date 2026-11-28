using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using STDesk.Platform.Windows.Input;

namespace STDesk.Platform.Windows;

/// <summary>Registro de los servicios de Windows en el contenedor de dependencias.</summary>
public static class WindowsPlatformServiceCollectionExtensions
{
    /// <summary>
    /// Registra los adaptadores de Windows compartidos.
    /// </summary>
    /// <remarks>
    /// <c>TryAdd</c> solo registra si nadie lo hizo antes, así cada integración puede llamar a
    /// este método sin preocuparse de si otra ya lo hizo.
    ///
    /// "Singleton" = una sola instancia para toda la aplicación (como un objeto global en C++,
    /// pero creado y destruido por el contenedor).
    /// </remarks>
    public static IServiceCollection AddWindowsPlatform(this IServiceCollection services)
    {
        services.TryAddSingleton<IKeyboardSimulator, SendInputKeyboardSimulator>();
        return services;
    }
}
