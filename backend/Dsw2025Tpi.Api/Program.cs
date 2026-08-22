
using Dsw2025Tpi.Api.Configurations;
using Dsw2025Tpi.Application.Interfaces;
using Dsw2025Tpi.Application.Services;
using Dsw2025Tpi.Data;
using Dsw2025Tpi.Data.Helpers;
using Dsw2025Tpi.Data.Repositories;
using Dsw2025Tpi.Domain.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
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
        var builder = WebApplication.CreateBuilder(args);

        // Integracion con systemd: avisa readiness (Type=notify) y formatea los logs
        // para journald. Es un no-op si la app no corre bajo systemd.
        builder.Host.UseSystemd();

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
        var keyText = jwtConfig["Key"];
        if (string.IsNullOrWhiteSpace(keyText))
        {
            throw new InvalidOperationException(
                "Falta la clave de firma JWT. En produccion se define con la variable de entorno Jwt__Key.");
        }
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

        var connectionString = builder.Configuration.GetConnectionString("Dsw2025Tpi");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Falta la cadena de conexion 'Dsw2025Tpi'. En produccion se define con la variable " +
                "de entorno ConnectionStrings__Dsw2025Tpi.");
        }

        builder.Services.AddDomainServices(builder.Configuration);

        //  builder.Services.AddScoped<AuthenticateService>();

        builder.Services.AddScoped<IAuthenticateService, AuthenticateService>();

        builder.Services.AddDbContext<AuthenticateContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        // Detras de nginx la app recibe HTTP; sin esto no se entera de que el request
        // original era HTTPS y genera redirects y links con el esquema equivocado.
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        });

        // En produccion el front se sirve desde el mismo origen que la API, asi que la lista
        // queda vacia y CORS no interviene. Solo hace falta en desarrollo, con Vite en otro puerto.
        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                             ?? Array.Empty<string>();

        builder.Services.AddCors(options =>
        {
            options.AddPolicy("AllowAll", policy =>
            {
                policy.WithOrigins(allowedOrigins)
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials();
            });
        });

        var app = builder.Build();

        var rolesToCreate = builder.Configuration.GetSection("Roles").Get<List<string>>();

        using (var scope = app.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
            var authContext = scope.ServiceProvider.GetRequiredService<AuthenticateContext>();

            dbContext.Database.Migrate();     // Aplica migraciones pendientes del dominio
            authContext.Database.Migrate();   // Aplica migraciones pendientes de Identity

            dbContext.SeedDatabase();     // Carga los datos desde los JSON

            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            foreach (var roleName in rolesToCreate!)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    await roleManager.CreateAsync(new IdentityRole(roleName));
                }
            }

        }

        // Configure the HTTP request pipeline.
        app.UseForwardedHeaders();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();

            // En produccion el TLS lo termina nginx y la app escucha en HTTP local:
            // redirigir aca produciria un loop de redirects.
            app.UseHttpsRedirection();
        }

        app.UseMiddleware<ExceptionMiddleware>();

        // CORS antes de la autenticacion: los preflight OPTIONS llegan sin token y,
        // si pasan primero por el pipeline de auth, se responden con 401.
        app.UseCors("AllowAll");

        app.UseAuthentication();

        app.UseAuthorization();

        app.MapControllers();

        app.MapHealthChecks("/healthcheck");

        app.Run();
    }
}
