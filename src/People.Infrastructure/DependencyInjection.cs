using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using People.Application;

namespace People.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSqlServerPersistence(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<PeopleDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IPersonRepository, SqlPersonRepository>();
        services.AddScoped<IPeopleReader, SqlPeopleReader>();
        return services;
    }

    public static void MigratePeopleDatabase(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PeopleDbContext>();
        db.Database.Migrate();
    }
}
