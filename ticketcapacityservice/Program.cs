

using Microsoft.AspNetCore.Server.Kestrel.Core;
using TicketCapacityService.Models;
using TicketCapacityService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5267, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();

var resources = new List<Resource>
{
    new Resource
    {
        Id = "4292-R1",
        Name = "Ticket Resource 1",
        Capacity = 4312,
        AvailableCapacity = 4312
    },
    new Resource
    {
        Id = "4292-R2",
        Name = "Ticket Resource 2",
        Capacity = 4317,
        AvailableCapacity = 4317
    },
    new Resource
    {
        Id = "4292-R3",
        Name = "Ticket Resource 3",
        Capacity = 4322,
        AvailableCapacity = 4322
    }
};

builder.Services.AddSingleton(resources);

var app = builder.Build();

app.MapGrpcService<TicketCapacityGrpcService>();

app.MapGet("/resources", () => resources);

app.Run();

