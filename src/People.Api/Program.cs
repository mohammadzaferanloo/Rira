using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace People.Api;

public static class Program
{
    public static Task Main(string[] args) => BuildApp(args).RunAsync();

    public static WebApplication BuildApp(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(Program).Assembly.GetName().Name
        });
        builder.WebHost.ConfigureKestrel(server =>
            server.ConfigureEndpointDefaults(endpoint => endpoint.Protocols = HttpProtocols.Http2));

        var connectionString = builder.Configuration.GetConnectionString("People")
            ?? throw new InvalidOperationException("Missing connection string 'People'.");
        builder.Services.AddSingleton(new PeopleStore(connectionString));
        builder.Services.AddScoped<PeopleOperations>();
        builder.Services.AddControllers();
        builder.Services.AddGrpc();

        var app = builder.Build();
        app.Services.GetRequiredService<PeopleStore>().Initialize();
        app.MapControllers();
        app.MapGrpcService<PeopleEndpoint>();
        return app;
    }
}
