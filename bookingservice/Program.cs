
using BookingService.Models;
using BookingService.Services;
using Grpc.Core;
using Grpc.Net.Client;
using SoapCore;
using TicketCapacityService;
using BookingService.WebSockets;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

AppContext.SetSwitch(
    "System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport",
    true);

builder.Services.AddSingleton(_ =>
{
    var grpcAddress = Environment.GetEnvironmentVariable("TICKETCAPACITY_GRPC_ADDRESS")
    ?? "http://localhost:5267";

var channel = GrpcChannel.ForAddress(grpcAddress);
    return new TicketCapacity.TicketCapacityClient(channel);
});

builder.Services.AddScoped<IAvailabilitySoapService, AvailabilitySoapService>();
builder.Services.AddSingleton<WebSocketHandler>();
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET")
    ?? throw new InvalidOperationException("JWT_SECRET is missing.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
 .AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = "SCM-4292",

        ValidateAudience = true,
        ValidAudience = "SCM-4292-BookingAPI",

        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,

        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtSecret)),

        ClockSkew = TimeSpan.Zero
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];

            if (!string.IsNullOrEmpty(accessToken) &&
                context.HttpContext.Request.Path.StartsWithSegments("/ws"))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireRole("Admin"));
});
var app = builder.Build();
app.MapPost("/auth/token", (AuthRequest request) =>
{
    string? role = null;

    if (request.Username == "admin" &&
        request.Password == Environment.GetEnvironmentVariable("ADMIN_PASSWORD"))
        role = "Admin";

    else if (request.Username == "user" &&
        request.Password == Environment.GetEnvironmentVariable("USER_PASSWORD"))
        role = "User";

    if (role == null)
        return Results.Unauthorized();

    var claims = new[]
    {
        new Claim(ClaimTypes.Name, request.Username),
        new Claim(ClaimTypes.Role, role)
    };

    var key = new SymmetricSecurityKey(
        Encoding.UTF8.GetBytes(jwtSecret));

    var credentials = new SigningCredentials(
        key, SecurityAlgorithms.HmacSha256);

    var token = new JwtSecurityToken(
        issuer: "SCM-4292",
        audience: "SCM-4292-BookingAPI",
        claims: claims,
        expires: DateTime.UtcNow.AddHours(1),
        signingCredentials: credentials);

    return Results.Ok(new
    {
        access_token = new JwtSecurityTokenHandler().WriteToken(token),
        token_type = "Bearer"
    });
});
app.UseAuthentication();
app.UseAuthorization();
app.UseWebSockets();
app.MapGet("/ws", async (
    HttpContext context,
    WebSocketHandler handler) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();

        await handler.HandleAsync(socket);
}).RequireAuthorization();
var bookings = new List<Booking>();
var nextId = 1;

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// CREATE BOOKING
app.MapPost("/api/bookings", async (
    BookingRequest request,
    TicketCapacity.TicketCapacityClient client,
    WebSocketHandler handler) =>
{
    if (string.IsNullOrWhiteSpace(request.ResourceId) ||
        request.NumberOfSeats < 1 ||
        request.NumberOfSeats > 3)
    {
        return Results.BadRequest(
            new { message = "A booking must contain between 1 and 3 seats." });
    }

    try
    {
        var reply = await client.ReserveSeatsAsync(new SeatRequest
        {
            ResourceId = request.ResourceId,
            NumberOfSeats = request.NumberOfSeats
        });

        if (!reply.Success)
            return Results.Conflict(new { message = reply.Message });

        var booking = new Booking
        {
            Id = nextId++,
            ResourceId = request.ResourceId,
            NumberOfSeats = request.NumberOfSeats,
            Status = "Active"
        };

       bookings.Add(booking);

await handler.NotifyAsync(
    booking.ResourceId,
    booking.Id,
    "BookingCreated",
    reply.AvailableCapacity);

return Results.Created($"/api/bookings/{booking.Id}", booking);}
    catch (RpcException)
    {
        return Results.StatusCode(503);
    }
}).RequireAuthorization();

// GET ALL BOOKINGS
app.MapGet("/api/bookings", () =>
    Results.Ok(bookings))
    .RequireAuthorization();

// GET BOOKING BY ID
app.MapGet("/api/bookings/{id:int}", (int id) =>
{
    var booking = bookings.FirstOrDefault(b => b.Id == id);

    return booking is null
        ? Results.NotFound(new { message = "Booking not found." })
        : Results.Ok(booking);
})
.RequireAuthorization();

// UPDATE BOOKING
app.MapPut("/api/bookings/{id:int}", async (
    int id,
    BookingRequest request,
    TicketCapacity.TicketCapacityClient client,
    WebSocketHandler handler) =>
{
    var booking = bookings.FirstOrDefault(b => b.Id == id);

    if (booking is null)
        return Results.NotFound(new { message = "Booking not found." });

    if (booking.Status != "Active")
        return Results.Conflict(new { message = "Booking is not active." });

    if (string.IsNullOrWhiteSpace(request.ResourceId) ||
        request.NumberOfSeats < 1 ||
        request.NumberOfSeats > 3)
    {
        return Results.BadRequest(
            new { message = "A booking must contain between 1 and 3 seats." });
    }
var oldResourceId = booking.ResourceId;
    try
    {
        if (booking.ResourceId == request.ResourceId)
        {
            int difference = request.NumberOfSeats - booking.NumberOfSeats;

            if (difference > 0)
            {
                var reserveReply = await client.ReserveSeatsAsync(new SeatRequest
                {
                    ResourceId = request.ResourceId,
                    NumberOfSeats = difference
                });

                if (!reserveReply.Success)
                    return Results.Conflict(new { message = reserveReply.Message });
            }
            else if (difference < 0)
            {
                var releaseReply = await client.ReleaseSeatsAsync(new SeatRequest
                {
                    ResourceId = booking.ResourceId,
                    NumberOfSeats = -difference
                });

                if (!releaseReply.Success)
                    return Results.Conflict(new { message = releaseReply.Message });
            }
        }
        else
        {
            var releaseOld = await client.ReleaseSeatsAsync(new SeatRequest
            {
                ResourceId = booking.ResourceId,
                NumberOfSeats = booking.NumberOfSeats
            });

            if (!releaseOld.Success)
                return Results.Conflict(new { message = releaseOld.Message });

            var reserveNew = await client.ReserveSeatsAsync(new SeatRequest
            {
                ResourceId = request.ResourceId,
                NumberOfSeats = request.NumberOfSeats
            });

            if (!reserveNew.Success)
            {
                await client.ReserveSeatsAsync(new SeatRequest
                {
                    ResourceId = booking.ResourceId,
                    NumberOfSeats = booking.NumberOfSeats
                });

                return Results.Conflict(new { message = reserveNew.Message });
            }
        }

       booking.ResourceId = request.ResourceId;
booking.NumberOfSeats = request.NumberOfSeats;

var newAvailability = await client.GetAvailabilityAsync(
    new ResourceRequest
    {
        ResourceId = booking.ResourceId
    });

await handler.NotifyAsync(
    booking.ResourceId,
    booking.Id,
    "BookingUpdated",
    newAvailability.AvailableCapacity);

if (oldResourceId != booking.ResourceId)
{
    var oldAvailability = await client.GetAvailabilityAsync(
        new ResourceRequest
        {
            ResourceId = oldResourceId
        });

    await handler.NotifyAsync(
        oldResourceId,
        booking.Id,
        "BookingUpdated",
        oldAvailability.AvailableCapacity);
}

return Results.Ok(booking);} 
    catch (RpcException)
    {
        return Results.StatusCode(503);
       }
}).RequireAuthorization("AdminOnly");
// DELETE BOOKING
app.MapDelete("/api/bookings/{id:int}", async (
    int id,
    TicketCapacity.TicketCapacityClient client ,
    WebSocketHandler handler) =>
{
    var booking = bookings.FirstOrDefault(b => b.Id == id);

    if (booking is null)
        return Results.NotFound(new { message = "Booking not found." });

    if (booking.Status != "Active")
        return Results.Conflict(new { message = "Booking is already cancelled." });

    try
    {
        var reply = await client.ReleaseSeatsAsync(new SeatRequest
        {
            ResourceId = booking.ResourceId,
            NumberOfSeats = booking.NumberOfSeats
        });

        if (!reply.Success)
            return Results.Conflict(new { message = reply.Message });

       booking.Status = "Cancelled";

await handler.NotifyAsync(
    booking.ResourceId,
    booking.Id,
    "BookingCancelled",
    reply.AvailableCapacity);

return Results.Ok(new { message = "Booking cancelled successfully.", booking });
    }
    catch (RpcException)
    {
        return Results.StatusCode(503);
    }
}).RequireAuthorization("adminonly");

// SOAP ENDPOINT
((Microsoft.AspNetCore.Builder.IApplicationBuilder)app)
    .UseSoapEndpoint<IAvailabilitySoapService>(
        "/AvailabilityService.svc",
        new SoapEncoderOptions(),
        SoapSerializer.XmlSerializer);
app.Run();

public record BookingRequest(string ResourceId, int NumberOfSeats);
public record AuthRequest(string Username, string Password);

