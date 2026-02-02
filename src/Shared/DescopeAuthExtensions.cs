using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Shared;

public static class DescopeAuthExtensions
{
    public static IServiceCollection AddDescopeAuth(
        this IServiceCollection services,
        string projectId,
        string requiredRole)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = $"https://api.descope.com/{projectId}";
                options.Audience = projectId;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = $"https://api.descope.com/{projectId}",
                    ValidateAudience = true,
                    ValidAudience = projectId,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (!context.Request.Headers.ContainsKey("Authorization"))
                        {
                            var token = context.Request.Cookies["descope_session"];
                            if (!string.IsNullOrEmpty(token))
                            {
                                context.Token = token;
                            }
                        }
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = context =>
                    {
                        var identity = context.Principal?.Identity as ClaimsIdentity;
                        if (identity == null) return Task.CompletedTask;

                        // Descope puts roles as a JSON array claim.
                        // Map each role into an individual ClaimTypes.Role claim
                        // so ASP.NET Core [Authorize(Roles = "...")] works.
                        var rolesClaim = identity.FindFirst("roles");
                        if (rolesClaim != null)
                        {
                            try
                            {
                                var roles = JsonSerializer.Deserialize<string[]>(rolesClaim.Value);
                                if (roles != null)
                                {
                                    foreach (var role in roles)
                                    {
                                        identity.AddClaim(new Claim(ClaimTypes.Role, role));
                                    }
                                }
                            }
                            catch (JsonException)
                            {
                                // Single string value rather than array
                                identity.AddClaim(new Claim(ClaimTypes.Role, rolesClaim.Value));
                            }
                        }

                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy("RequireAppRole", policy => policy.RequireRole(requiredRole));

        return services;
    }
}
