using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Conciliator.Domain.ValueObjects;
using Conciliator.Infrastructure.Auth;

namespace Conciliator.Functions.Middleware;

/// <summary>
/// Azure Functions middleware that validates JWT bearer tokens from Auth0
/// and populates the scoped TenantContext for downstream handlers.
/// 
/// Endpoints matching AllowAnonymousPaths skip auth validation.
/// In development mode (CONCILIATOR_DEV_MODE=true), a default tenant context
/// is used so the app works without an auth provider.
/// </summary>
public sealed class AuthMiddleware : IFunctionsWorkerMiddleware
{
    private static readonly HashSet<string> AllowAnonymousPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/billing/webhook",
    };

    private readonly ILogger<AuthMiddleware> _logger;
    private readonly string? _authority;
    private readonly string? _audience;
    private readonly bool _devMode;
    private ConfigurationManager<OpenIdConnectConfiguration>? _configManager;

    public AuthMiddleware(IConfiguration config, ILogger<AuthMiddleware> logger)
    {
        _logger = logger;
        _authority = config["Auth:Authority"];
        _audience = config["Auth:Audience"];
        _devMode = string.Equals(config["CONCILIATOR_DEV_MODE"], "true", StringComparison.OrdinalIgnoreCase);
    }

    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        var httpReq = await context.GetHttpRequestDataAsync();
        var path = httpReq?.Url.AbsolutePath ?? string.Empty;

        // Landing page / static assets / anonymous endpoints skip auth
        if (IsAnonymousPath(path))
        {
            await next(context);
            return;
        }

        var tenantContext = context.InstanceServices.GetService(typeof(TenantContext)) as TenantContext;
        if (tenantContext is null)
        {
            await next(context);
            return;
        }

        // Development mode: use default tenant context (no real auth)
        if (_devMode)
        {
            PopulateDevContext(tenantContext);
            await next(context);
            return;
        }

        // Extract and validate JWT
        var token = ExtractBearerToken(httpReq);
        if (string.IsNullOrEmpty(token))
        {
            _logger.LogWarning("Missing or invalid Authorization header for {Path}", path);
            if (httpReq is not null)
            {
                var response = httpReq.CreateResponse();
                response.StatusCode = System.Net.HttpStatusCode.Unauthorized;
                response.Headers.Add("Content-Type", "application/json");
                await response.Body.WriteAsync(System.Text.Encoding.UTF8.GetBytes("{\"error\":\"Authentication required\"}"));
                context.GetInvocationResult().Value = response;
            }
            return;
        }

        var principal = await ValidateTokenAsync(token);
        if (principal is null)
        {
            _logger.LogWarning("Invalid JWT token for {Path}", path);
            if (httpReq is not null)
            {
                var response = httpReq.CreateResponse();
                response.StatusCode = System.Net.HttpStatusCode.Unauthorized;
                response.Headers.Add("Content-Type", "application/json");
                await response.Body.WriteAsync(System.Text.Encoding.UTF8.GetBytes("{\"error\":\"Invalid or expired token\"}"));
                context.GetInvocationResult().Value = response;
            }
            return;
        }

        PopulateFromClaims(tenantContext, principal);
        await next(context);
    }

    private static bool IsAnonymousPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return true;
        return AllowAnonymousPaths.Contains(path);
    }

    private static string? ExtractBearerToken(Microsoft.Azure.Functions.Worker.Http.HttpRequestData? request)
    {
        if (request is null) return null;
        if (!request.Headers.TryGetValues("Authorization", out var values)) return null;

        var header = values.FirstOrDefault();
        if (string.IsNullOrEmpty(header) || !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return null;

        return header["Bearer ".Length..].Trim();
    }

    private async Task<ClaimsPrincipal?> ValidateTokenAsync(string token)
    {
        if (string.IsNullOrEmpty(_authority) || string.IsNullOrEmpty(_audience))
            return null;

        try
        {
            _configManager ??= new ConfigurationManager<OpenIdConnectConfiguration>(
                $"{_authority}/.well-known/openid-configuration",
                new OpenIdConnectConfigurationRetriever(),
                new HttpDocumentRetriever());

            var config = await _configManager.GetConfigurationAsync(CancellationToken.None);

            var validationParams = new TokenValidationParameters
            {
                ValidIssuer = _authority,
                ValidAudience = _audience,
                IssuerSigningKeys = config.SigningKeys,
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ClockSkew = TimeSpan.FromMinutes(2),
            };

            var handler = new JwtSecurityTokenHandler();
            var principal = handler.ValidateToken(token, validationParams, out _);
            return principal;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "JWT validation failed");
            return null;
        }
    }

    private static void PopulateFromClaims(TenantContext ctx, ClaimsPrincipal principal)
    {
        ctx.IsAuthenticated = true;
        ctx.UserId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                  ?? principal.FindFirst("sub")?.Value
                  ?? string.Empty;
        ctx.Email = principal.FindFirst(ClaimTypes.Email)?.Value
                 ?? principal.FindFirst("email")?.Value
                 ?? string.Empty;

        // Custom claims set during Auth0 Actions/Rules
        ctx.TenantId = principal.FindFirst("https://conciliator.app/tenant_id")?.Value ?? string.Empty;

        var roleStr = principal.FindFirst("https://conciliator.app/role")?.Value;
        ctx.Role = Enum.TryParse<UserRole>(roleStr, true, out var role) ? role : UserRole.Viewer;

        var planStr = principal.FindFirst("https://conciliator.app/plan")?.Value;
        ctx.Plan = Enum.TryParse<PlanTier>(planStr, true, out var plan) ? plan : PlanTier.Starter;
    }

    private static void PopulateDevContext(TenantContext ctx)
    {
        ctx.IsAuthenticated = true;
        ctx.TenantId = "dev-tenant";
        ctx.UserId = "dev-user";
        ctx.Email = "dev@conciliator.app";
        ctx.Role = UserRole.Owner;
        ctx.Plan = PlanTier.Enterprise;
    }
}
