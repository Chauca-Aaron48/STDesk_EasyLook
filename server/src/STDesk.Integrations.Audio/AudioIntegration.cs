using STDesk.Core.Integrations;
using STDesk.Integrations.Audio.Ports;

namespace STDesk.Integrations.Audio;

/// <summary>Integración "audio": subir, bajar y silenciar el volumen del sistema.</summary>
/// <remarks>
/// No necesita trabajo en segundo plano, así que no sobrescribe <see cref="IIntegration.RunAsync"/>
/// (se usa la implementación vacía por defecto de la interfaz).
/// </remarks>
public sealed class AudioIntegration : IIntegration
{
    public const string IntegrationId = "audio";

    public AudioIntegration(IVolumeController volumeController)
    {
        Actions =
        [
            IntegrationAction.Create("volumeUp", "Volume up", volumeController.VolumeUpAsync),
            IntegrationAction.Create("volumeDown", "Volume down", volumeController.VolumeDownAsync),
            IntegrationAction.Create("toggleMute", "Mute / unmute", volumeController.ToggleMuteAsync),
        ];
    }

    public string Id => IntegrationId;

    public string DisplayName => "Audio";

    public IReadOnlyList<IntegrationAction> Actions { get; }
}
