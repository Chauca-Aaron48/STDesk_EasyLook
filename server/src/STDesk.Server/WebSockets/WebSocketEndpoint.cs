using System.Net;
using System.Net.WebSockets;
using System.Text.Json;
using STDesk.Core.Integrations;
using STDesk.Server.Actions;
using STDesk.Server.Configuration;
using STDesk.Server.Connections;
using STDesk.Server.Layout;
using STDesk.Server.Logging;
using STDesk.Server.Protocol;
using STDesk.Server.State;

namespace STDesk.Server.WebSockets;

/// <summary>
/// Atiende cada conexión WebSocket desde que el teléfono se conecta hasta que se va.
/// </summary>
/// <remarks>
/// Ciclo de vida de una conexión:
///   1. Aceptar el WebSocket.
///   2. Enviar "hello" (catálogo de integraciones), "layout" y la foto de estados actuales.
///   3. Bucle: leer mensajes del teléfono y ejecutarlos.
///   4. Al salir (por la razón que sea): desregistrar y cerrar ordenadamente.
/// </remarks>
internal sealed class WebSocketEndpoint
{
    private readonly StateHub _stateHub;
    private readonly ActionDispatcher _actionDispatcher;
    private readonly LayoutProvider _layoutProvider;
    private readonly ServerOptions _options;
    private readonly ILogger<WebSocketEndpoint> _logger;
    private readonly HelloMessage _helloMessage;

    public WebSocketEndpoint(
        StateHub stateHub,
        ActionDispatcher actionDispatcher,
        LayoutProvider layoutProvider,
        ServerOptions options,
        IEnumerable<IIntegration> integrations,
        ILogger<WebSocketEndpoint> logger)
    {
        _stateHub = stateHub;
        _actionDispatcher = actionDispatcher;
        _layoutProvider = layoutProvider;
        _options = options;
        _logger = logger;

        // El catálogo no cambia mientras el servidor está vivo: se construye una sola vez.
        _helloMessage = new HelloMessage(
            ProtocolJson.Version,
            ServerName: "STDesk",
            Integrations: [.. integrations.Select(DescribeIntegration)]);
    }

    public async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        // RequestAborted se cancela si el cliente desaparece o el servidor se cierra.
        CancellationToken cancellationToken = context.RequestAborted;

        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
        var connection = new ClientConnection(socket, FormatAddress(context.Connection.RemoteIpAddress));
        connection.StartSending(cancellationToken);

        connection.Send(_helloMessage);
        connection.Send(new LayoutMessage(_layoutProvider.Layout));
        _stateHub.AttachClient(connection);

        _logger.ClientConnected(connection.RemoteAddress);

        WebSocketCloseStatus closeStatus = WebSocketCloseStatus.NormalClosure;
        try
        {
            while (true)
            {
                ReceivedMessage received = await connection.ReceiveAsync(_options.MaxMessageBytes, cancellationToken);

                if (received.Status == ReceiveStatus.Closed)
                {
                    break;
                }

                if (received.Status == ReceiveStatus.TooLarge)
                {
                    _logger.OversizedMessage(connection.RemoteAddress);
                    closeStatus = WebSocketCloseStatus.MessageTooBig;
                    break;
                }

                // Los mensajes de un mismo teléfono se procesan EN ORDEN (uno termina antes de
                // leer el siguiente): "subir volumen" ×3 se ejecuta exactamente 3 veces y en orden.
                await HandleMessageAsync(connection, received.Payload, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // Desconexión brusca (Wi-Fi caído, app cerrada) o servidor cerrándose: no es un error.
        }
        finally
        {
            // "finally" se ejecuta SIEMPRE, haya excepción o no (similar a un destructor RAII en C++).
            _stateHub.DetachClient(connection);
            await connection.CloseAsync(closeStatus, "Bye");
            _logger.ClientDisconnected(connection.RemoteAddress);
        }
    }

    private async Task HandleMessageAsync(
        ClientConnection connection,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken)
    {
        ClientMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<ClientMessage>(payload.Span, ProtocolJson.Options);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            // JSON mal formado, "type" desconocido o campos obligatorios ausentes.
            connection.Send(new ErrorMessage($"Invalid message: {exception.Message}"));
            return;
        }

        // "switch" sobre tipos (pattern matching): cada tipo de mensaje va a su manejador.
        switch (message)
        {
            case InvokeMessage invoke:
                await HandleInvokeAsync(connection, invoke, cancellationToken);
                break;

            default:
                connection.Send(new ErrorMessage("Unsupported message."));
                break;
        }
    }

    private async Task HandleInvokeAsync(
        ClientConnection connection,
        InvokeMessage invoke,
        CancellationToken cancellationToken)
    {
        _logger.ActionInvoked(connection.RemoteAddress, invoke.Action);

        DispatchResult result = await _actionDispatcher.DispatchAsync(invoke.Action, invoke.Args, cancellationToken);

        if (!result.Succeeded)
        {
            _logger.ActionRejected(invoke.Action, result.Error);
        }

        connection.Send(new ResultMessage(invoke.RequestId, result.Succeeded, result.Error));
    }

    private static IntegrationInfo DescribeIntegration(IIntegration integration) => new(
        integration.Id,
        integration.DisplayName,
        [.. integration.Actions.Select(action =>
            new ActionInfo(ActionDispatcher.BuildActionId(integration, action), action.Description))]);

    /// <summary>
    /// El servidor escucha en IPv4 e IPv6 a la vez, así que las IPv4 llegan "disfrazadas" de IPv6
    /// (::ffff:192.168.1.5). Se convierten a su forma normal para que el log sea legible.
    /// </summary>
    private static string FormatAddress(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }
}
