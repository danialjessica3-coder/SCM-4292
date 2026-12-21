
using System.Net.WebSockets;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using var http = new HttpClient();

var loginResponse = await http.PostAsJsonAsync(
    "http://localhost:5040/auth/token",
    new
    {
        username = "user",
        password = "User4292!"
    });

loginResponse.EnsureSuccessStatusCode();

var loginData = await loginResponse.Content
    .ReadFromJsonAsync<TokenResponse>();

if (loginData == null)
    throw new Exception("Token was not received.");

using var socket = new ClientWebSocket();

var wsUri = new Uri(
    $"ws://localhost:5040/ws?access_token={Uri.EscapeDataString(loginData.access_token)}");

await socket.ConnectAsync(wsUri, CancellationToken.None);

Console.WriteLine("Connected to Booking Service using JWT!");

var subscription = JsonSerializer.Serialize(new
{
    type = "subscribe",
    resourceId = "4292-R1"
});

await socket.SendAsync(
    Encoding.UTF8.GetBytes(subscription),
    WebSocketMessageType.Text,
    true,
    CancellationToken.None);

Console.WriteLine("Subscribed to 4292-R1. Waiting for notifications...");

var buffer = new byte[4096];

while (socket.State == WebSocketState.Open)
{
    var result = await socket.ReceiveAsync(
        new ArraySegment<byte>(buffer),
        CancellationToken.None);

    if (result.MessageType == WebSocketMessageType.Close)
        break;

    Console.WriteLine(
        Encoding.UTF8.GetString(buffer, 0, result.Count));
}

public class TokenResponse
{
    public string access_token { get; set; } = "";
}
