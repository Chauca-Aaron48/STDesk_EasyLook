namespace STDesk.Integrations.PictureInPicture.Ports;

/// <summary>Puerto: busca la ventana flotante de imagen en imagen.</summary>
public interface IPipWindowFinder
{
    /// <summary>La ventana flotante abierta (la más grande si hay varias), o null si no hay ninguna.</summary>
    PipWindow? Find();
}
