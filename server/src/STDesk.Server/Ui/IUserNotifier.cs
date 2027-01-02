namespace STDesk.Server.Ui;

/// <summary>Avisos al usuario de Windows (una notificación del icono junto al reloj).</summary>
internal interface IUserNotifier
{
    void Notify(string title, string text);
}
