using System.Net;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using SimpleCrud;

bool demo = args.Contains("--demo");
var builder = WebApplication.CreateBuilder();
builder.Services.AddControllers();
builder.Services.AddGrpc();
builder.Services.AddSingleton<PeopleService>();
builder.WebHost.ConfigureKestrel(ConfigureServer);

if (demo)
    builder.Logging.SetMinimumLevel(LogLevel.Warning);

await using var app = builder.Build();
app.MapControllers();
app.MapGrpcService<PeopleGrpcService>();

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

void ConfigureServer(KestrelServerOptions server)
{
    server.Listen(IPAddress.Loopback, demo ? 0 : 50052, UseHttp2);
}

static void UseHttp2(ListenOptions endpoint)
{
    endpoint.Protocols = HttpProtocols.Http2;
}
