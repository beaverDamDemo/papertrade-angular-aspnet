using System.Net.WebSockets;
using System.Text.Json;

namespace AspNetDemoPortalAPI.MySockets;

public class PilotTowerWebSocketHandler
{
    private static readonly string[] sampleMessages = new[]
    {
        "Request pushback approved",
        "Taxi to runway 27 via taxiway Bravo",
        "Hold short of runway 27",
        "Cleared for takeoff, runway 27",
        "Contact departure on 120.5",
        "Climb and maintain 5,000 feet",
        "Turn left heading 180",
        "Maintain present heading",
        "Flight level 350 confirmed",
        "Request frequency change approved",
        "Descend and maintain 3,000 feet",
        "Expect vectors for ILS runway 09",
        "Contact approach on 124.3",
        "Report established on the localizer",
        "Cleared to land, runway 09",
        "Taxi to parking via taxiway Alpha"
    };

    private static readonly string[] statusOptions = new[] { "OK", "INFO", "WARNING", "UPDATE" };

    private static readonly TimeSpan SendInterval = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Sends a random tower message every few seconds until the client closes the socket
    /// or the request is aborted (client disconnect, server shutdown).
    /// </summary>
    public async Task HandleAsync(WebSocket socket, CancellationToken requestAborted)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
        var receiveLoop = ReceiveUntilCloseAsync(socket, cts);

        try
        {
            while (socket.State == WebSocketState.Open && !cts.IsCancellationRequested)
            {
                var messagePayload = new
                {
                    message = sampleMessages[Random.Shared.Next(sampleMessages.Length)],
                    status = statusOptions[Random.Shared.Next(statusOptions.Length)],
                    timestamp = DateTime.UtcNow.ToString("o")
                };

                var bytes = JsonSerializer.SerializeToUtf8Bytes(messagePayload);
                await socket.SendAsync(bytes, WebSocketMessageType.Text, true, cts.Token);
                await Task.Delay(SendInterval, cts.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // client went away or the server is shutting down
        }
        catch (WebSocketException)
        {
            // connection dropped without a close handshake
        }

        cts.Cancel();
        await receiveLoop;
    }

    /// <summary>Reads (and ignores) client messages so a close request from the client is answered.</summary>
    private static async Task ReceiveUntilCloseAsync(WebSocket socket, CancellationTokenSource cts)
    {
        var buffer = new byte[1024];
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(buffer, cts.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                    break;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        finally
        {
            // stop the send loop
            cts.Cancel();
        }
    }
}
