using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace BookingService.WebSockets
{
    public class WebSocketHandler
    {
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<WebSocket, byte>>
            _subscribers = new();

        public async Task HandleAsync(WebSocket socket)
        {
            var buffer = new byte[4096];

            try
            {
                while (socket.State == WebSocketState.Open)
                {
                    var result = await socket.ReceiveAsync(
                        new ArraySegment<byte>(buffer),
                        CancellationToken.None);

                    if (result.MessageType == WebSocketMessageType.Close)
                        break;

                    var message = Encoding.UTF8.GetString(
                        buffer, 0, result.Count);

                    using var document = JsonDocument.Parse(message);

                    var type = document.RootElement
                        .GetProperty("type").GetString();

                    if (type != "subscribe" ||
                        !document.RootElement.TryGetProperty(
                            "resourceId", out var resourceElement))
                    {
                        await SendAsync(socket, new
                        {
                            type = "error",
                            message = "Invalid subscription request."
                        });
                        continue;
                    }

                    var resourceId = resourceElement.GetString();

                    if (string.IsNullOrWhiteSpace(resourceId))
                    {
                        await SendAsync(socket, new
                        {
                            type = "error",
                            message = "Resource ID is required."
                        });
                        continue;
                    }

                    var clients = _subscribers.GetOrAdd(
                        resourceId,
                        _ => new ConcurrentDictionary<WebSocket, byte>());

                    clients.TryAdd(socket, 0);

                    await SendAsync(socket, new
                    {
                        type = "subscribed",
                        resourceId = resourceId,
                        message = "Subscription successful."
                    });
                }
            }
            catch (WebSocketException)
            {
            }
            catch (JsonException)
            {
                if (socket.State == WebSocketState.Open)
                {
                    await SendAsync(socket, new
                    {
                        type = "error",
                        message = "Invalid JSON."
                    });
                }
            }
            finally
            {
                foreach (var clients in _subscribers.Values)
                    clients.TryRemove(socket, out _);

                if (socket.State == WebSocketState.Open ||
                    socket.State == WebSocketState.CloseReceived)
                {
                    await socket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Connection closed",
                        CancellationToken.None);
                }
            }
        }

        public async Task NotifyAsync(
            string resourceId,
            int bookingId,
            string eventType,
            int remainingCapacity)
        {
            if (!_subscribers.TryGetValue(resourceId, out var clients))
                return;

            var notification = new
            {
                type = eventType,
                transactionId = bookingId,
                resourceId = resourceId,
                eventType = eventType,
                remainingCapacity = remainingCapacity
            };

            foreach (var socket in clients.Keys)
            {
                if (socket.State == WebSocketState.Open)
                    await SendAsync(socket, notification);
            }
        }

        private static async Task SendAsync(
            WebSocket socket,
            object message)
        {
            if (socket.State != WebSocketState.Open)
                return;

            var json = JsonSerializer.Serialize(message);
            var bytes = Encoding.UTF8.GetBytes(json);

            await socket.SendAsync(
                new ArraySegment<byte>(bytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);
        }
    }
}