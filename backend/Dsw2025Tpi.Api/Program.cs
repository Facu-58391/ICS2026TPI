
using Dsw2025Tpi.Api.Configurations;
using Dsw2025Tpi.Application.Interfaces;
using Dsw2025Tpi.Application.Services;
using Dsw2025Tpi.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Security.Claims;
using System.Text;

namespace Dsw2025Tpi.Api;

public class Program
{
    public static async Task Main(string[] args)
    {
        var app = await CreateApplicationAsync(WebApplication.CreateBuilder(args));
        await app.RunAsync();
    }

    internal static async Task<WebApplication> CreateApplicationAsync(
        WebApplicationBuilder builder,
        Action<IServiceCollection>? configureServices = null)
    {
        builder.Services.AddTransient<ExceptionMiddleware>();

        // Add services to the container.

        builder.Services.AddControllers()
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var errors = new Dictionary<string, string[]>();

                    foreach (var modelStateEntry in context.ModelState)
                    {
                        var fieldName = modelStateEntry.Key;
                        var fieldErrors = modelStateEntry.Value.Errors;

                        if (fieldErrors.Any())
                        {
                            var errorMessages = fieldErrors
                                .Select(error =>
                                {
                                    // Detecta si el error es de conversi�n de tipo (por ejemplo, Guid)
                                    if (error.ErrorMessage.Contains("could not be converted to"))
                                    {
                                        return ($"{fieldName} has an invalid format. Check request model.");
                                    }
                                    // O si el error es de JSON (por ejemplo, un valor nulo para un tipo no nulo)
                                    else if (error.ErrorMessage.Contains("The JSON value could not be converted to"))
                                    {
                                        return ($"{fieldName} has an invalid format. Check request model.");
                                    }
                                    // Si no es un error de conversi�n, usa el mensaje original
                                    return error.ErrorMessage;
                                })
                                .ToArray();

                            errors.Add(fieldName, errorMessages);
                        }
                    }

                    var errorResponse = new
                    {
                        Status = 400,
                        Title = "Bad Request",
                        Detail = "One or more validation errors occurred.",
                        Errors = errors
                    };

                    return new BadRequestObjectResult(errorResponse);
                };
            });

        // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
        builder.Services.AddEndpointsApiExplorer();

        builder.Services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Desarrollo de Software - TPI",
                Version = "v1",
            });
            o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                In = ParameterLocation.Header,
                Name = "Authorization",
                Description = "Ingresar el token",
                Type = SecuritySchemeType.ApiKey
            });
            o.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                    {
                        new OpenApiSecurityScheme
                        {
                            Reference = new OpenApiReference
                            {
                                Type = ReferenceType.SecurityScheme,
                                Id = "Bearer"
                            }
                        },
                        Array.Empty<string>()
                    }
            });
        });

        builder.Services.AddHealthChecks();

        builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
        {
            options.Password = new PasswordOptions
            {
                RequiredLength = 8
            };

        })
        .AddEntityFrameworkStores<AuthenticateContext>()
        .AddDefaultTokenProviders();

        var jwtConfig = builder.Configuration.GetSection("Jwt");
        var keyText = jwtConfig["Key"] ?? throw new ArgumentNullException("JWT Key");
        var key = Encoding.UTF8.GetBytes(keyText);
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtConfig["Issuer"],
                    ValidAudience = jwtConfig["Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    RoleClaimType = ClaimTypes.Role
                };
            });

        builder.Services.AddDomainServices(builder.Configuration);

        //  builder.Services.AddScoped<AuthenticateService>();

        builder.Services.AddScoped<IAuthenticateService, AuthenticateService>();

        builder.Services.AddDbContext<AuthenticateContext>(options =>
        {
            options.UseSqlServer(builder.Configuration.GetConnectionString("Dsw2025Tpi"));
        });

        builder.Services.AddConfiguredCors(builder.Configuration);
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();

        await app.InitializeDatabaseAsync();

        // Configure the HTTP request pipeline.
        var swaggerEnabled =
        app.Environment.IsDevelopment() ||
        app.Configuration.GetValue<bool>("Swagger:Enabled");

        if (swaggerEnabled)
        {
            app.UseSwagger();

            app.UseSwaggerUI(options =>
            {
                options.RoutePrefix = "swagger";
                options.SwaggerEndpoint(
                    "/swagger/v1/swagger.json",
                    "ICS2026TPI API v1"
                );
            });
        }

        app.UseMiddleware<ExceptionMiddleware>();

        app.UseHttpsRedirection();

        app.UseRouting();

        app.UseCors("ConfiguredOrigins");

        app.UseAuthentication();

        app.UseAuthorization();

        app.MapControllers();
        
        app.MapHealthChecks("/healthcheck");

        return app;
    }
}
