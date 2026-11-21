using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dsw2025Tpi.Application.Dtos;
using Dsw2025Tpi.Data;
using Dsw2025Tpi.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Dsw2025Tpi.IntegrationTests;

internal static class TestAuthentication
{
    private const string Password = "IntegrationTest!123";

    public static async Task<Guid?> SignInAsync(
        CustomWebApplicationFactory factory, HttpClient client, string role)
    {
        var username = $"{role.ToLowerInvariant()}-integration";
        var email = $"{username}@example.test";
        Guid? customerId = null;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = new IdentityUser { UserName = username, Email = email };

            AssertSucceeded(await roleManager.CreateAsync(new IdentityRole(role)));
            AssertSucceeded(await userManager.CreateAsync(user, Password));
            AssertSucceeded(await userManager.AddToRoleAsync(user, role));

            if (role == "Client")
            {
                var database = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
                var customer = new Customer("Cliente de prueba", email, "3815550100");
                database.Customers.Add(customer);
                await database.SaveChangesAsync();
                customerId = customer.Id;
            }
        }

        using var response = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginModel.RequestLogin(username, Password));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginModel.ResponseLogin>();
        Assert.NotNull(login);
        Assert.False(string.IsNullOrWhiteSpace(login.Token));
        Assert.Equal(role, login.User.Role);
        Assert.Equal(customerId, login.User.CustomerId);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return login.User.CustomerId;
    }

    private static void AssertSucceeded(IdentityResult result) =>
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(error => error.Description)));
}
