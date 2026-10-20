using Dsw2025Tpi.Data;
using Dsw2025Tpi.Data.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Dsw2025Tpi.Api.Configurations;

public static class DatabaseInitializationExtensions
{
    public static async Task InitializeDatabaseAsync(
        this WebApplication app,
        CancellationToken cancellationToken = default)
    {
        var options = app.Configuration
            .GetSection("DatabaseInitialization")
            .Get<DatabaseInitializationOptions>() ?? new DatabaseInitializationOptions();

        if (!options.EnableAutoSeeding && !options.EnableRoleInitialization)
        {
            app.Logger.LogInformation("Automatic database initialization is disabled.");
            return;
        }

        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;

        if (options.EnableAutoSeeding)
        {
            var context = services.GetRequiredService<Dsw2025TpiContext>();
            if (!await context.Database.CanConnectAsync(cancellationToken))
            {
                throw new InvalidOperationException("Cannot seed data because the application database is unavailable.");
            }

            await context.Customers.AnyAsync(cancellationToken);
            await context.Products.AnyAsync(cancellationToken);
            await context.Orders.AnyAsync(cancellationToken);
            await context.OrderItems.AnyAsync(cancellationToken);

            await services.GetRequiredService<DatabaseSeeder>().SeedAsync(cancellationToken);
            app.Logger.LogInformation("Automatic database seeding completed.");
        }

        if (options.EnableRoleInitialization)
        {
            var rolesToCreate = app.Configuration.GetSection("Roles").Get<List<string>>()
                ?? throw new InvalidOperationException("Role initialization is enabled, but no roles are configured.");
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

            foreach (var roleName in rolesToCreate)
            {
                if (await roleManager.RoleExistsAsync(roleName))
                {
                    continue;
                }

                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                {
                    var errors = string.Join("; ", result.Errors.Select(error => error.Description));
                    throw new InvalidOperationException($"Could not create role '{roleName}': {errors}");
                }
            }

            app.Logger.LogInformation("Configured roles are available.");
        }
    }
}