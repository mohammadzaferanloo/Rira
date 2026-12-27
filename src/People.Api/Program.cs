using Microsoft.AspNetCore.Server.Kestrel.Core;
using People.Application.Commands;
using People.Application.Queries;
using People.Infrastructure;

namespace People.Api;

public static class Program
{
    public static Task Main(string[] args)
    {
        return BuildApp(args).RunAsync();
    }

    public static WebApplication BuildApp(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(Program).Assembly.GetName().Name
        });
        builder.WebHost.ConfigureKestrel(ConfigureServer);

        var connectionString = builder.Configuration.GetConnectionString("People")
            ?? throw new InvalidOperationException("Missing connection string 'People'.");
        builder.Services.AddSqlServerPersistence(connectionString);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<CreatePersonHandler>();
        builder.Services.AddScoped<UpdatePersonHandler>();
        builder.Services.AddScoped<DeletePersonHandler>();
        builder.Services.AddScoped<GetPersonHandler>();
        builder.Services.AddScoped<ListPeopleHandler>();
        builder.Services.AddScoped<PeopleRpc>();
        builder.Services.AddControllers();
        builder.Services.AddGrpc();

        var app = builder.Build();
        if (app.Configuration.GetValue("Database:ApplyMigrations", true))
            app.Services.MigratePeopleDatabase();
        app.MapControllers();
        app.MapGrpcService<PeopleEndpoint>();
        return app;
    }

    private static void ConfigureServer(KestrelServerOptions server)
    {
        server.ConfigureEndpointDefaults(UseHttp2);
    }

    private static void UseHttp2(ListenOptions endpoint)
    {
        endpoint.Protocols = HttpProtocols.Http2;
    }
}
