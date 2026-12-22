using System.Net;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using SimpleCrud;

bool demo = args.Contains("--demo");
var builder = WebApplication.CreateBuilder();
builder.Services.AddGrpc();
builder.Services.AddSingleton<PeopleService>();
builder.WebHost.ConfigureKestrel(server =>
    server.Listen(IPAddress.Loopback, demo ? 0 : 50052, endpoint => endpoint.Protocols = HttpProtocols.Http2));

if (demo)
    builder.Logging.SetMinimumLevel(LogLevel.Warning);

await using var app = builder.Build();
app.MapGrpcService<PeopleService>();

if (demo)
{
    await app.StartAsync();
    await Demo.RunAsync(app.Urls.Single());
    await app.StopAsync();
}
else
{
    await app.RunAsync();
}
