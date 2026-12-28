using GymManagement.API.Filters;
using GymManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace GymManagement.API.OpenApi;

/// <summary>
/// Describes the API for Swagger. Nothing here takes part in request authentication or authorization.
/// </summary>
public static class SwaggerConfiguration
{
    public const string AdminCookieScheme = "AdminCookie";
    public const string MemberDeviceScheme = "MemberDeviceCookie";
    public const string KioskScheme = "KioskCookie";
    public const string CsrfScheme = "CsrfToken";
    public const string BearerScheme = "Bearer";

    private const string ApiDescription = """
        Gym Management Portal API. Sign in from this page and the browser sends the session cookie automatically.

        **Admin endpoints:** run `POST /api/v1/auth/login`, then call any admin endpoint.

        **Member endpoints:** run `POST /api/v1/member-device/activate`, then call any member endpoint.
        For member POST and PUT requests, also run `GET /api/v1/member-portal/csrf` after activating
        and paste the returned token into **Authorize > CsrfToken**.

        **Kiosk endpoints:** register a kiosk with `POST /api/v1/admin/kiosks`, then run `POST /api/v1/kiosk/activate`.
        Kiosk management and kiosk POST requests need the token from their own `csrf` endpoint.

        **Bearer (JWT):** can be entered under **Authorize** and is sent as an `Authorization` header,
        but the API has no JWT authentication configured, so a token alone does not grant access.
        """;

    public static bool IsSwaggerEnabled(this WebApplication app) =>
        app.Configuration.GetValue<bool?>("Swagger:Enabled") ?? app.Environment.IsDevelopment();

    public static void Configure(SwaggerGenOptions options)
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "GymManagement.API",
            Version = "v1",
            Description = ApiDescription
        });

        options.AddSecurityDefinition(AdminCookieScheme, new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = "GymManagement.Auth",
            Description = "Set by POST /api/v1/auth/login. The cookie is HTTP-only, so sign in with that endpoint instead of entering a value here."
        });
        options.AddSecurityDefinition(MemberDeviceScheme, new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = MemberDeviceAuthenticationDefaults.CookieName,
            Description = "Set by POST /api/v1/member-device/activate. The cookie is HTTP-only, so activate with that endpoint instead of entering a value here."
        });
        options.AddSecurityDefinition(KioskScheme, new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = KioskAuthenticationDefaults.CookieName,
            Description = "Set by POST /api/v1/kiosk/activate. The cookie is HTTP-only, so activate with that endpoint instead of entering a value here."
        });
        options.AddSecurityDefinition(CsrfScheme, new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Name = "X-CSRF-TOKEN",
            Description = "Required by member POST and PUT requests. Paste the token from GET /api/v1/member-portal/csrf, requested after device activation."
        });
        options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste the token without the \"Bearer \" prefix. The API does not currently issue or accept JWTs; use the cookie sign-in endpoints for access."
        });

        options.OperationFilter<SecurityAndErrorOperationFilter>();
    }

    private sealed class SecurityAndErrorOperationFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            operation.Responses ??= [];
            operation.Responses.TryAdd("default", new OpenApiResponse
            {
                Description = "Error details for a rejected or failed request.",
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/problem+json"] = new()
                    {
                        Schema = context.SchemaGenerator.GenerateSchema(typeof(ProblemDetails), context.SchemaRepository)
                    }
                }
            });

            var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
            var authorization = metadata.OfType<IAuthorizeData>().ToArray();
            if (authorization.Length == 0 || metadata.OfType<IAllowAnonymous>().Any())
            {
                return;
            }

            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Not signed in, or the session is no longer valid." });
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Signed in without the required access." });

            var scheme = authorization.Any(x => x.Policy == "MemberDevice") ? MemberDeviceScheme
                : authorization.Any(x => x.Policy == KioskAuthenticationDefaults.Scheme) ? KioskScheme
                : AdminCookieScheme;
            var needsCsrf = metadata.OfType<ValidateMemberAntiforgeryAttribute>().Any();

            // Each entry is an alternative; schemes inside one entry are required together.
            operation.Security =
            [
                Requirement(context.Document, scheme, needsCsrf),
                Requirement(context.Document, BearerScheme, needsCsrf)
            ];
        }

        private static OpenApiSecurityRequirement Requirement(OpenApiDocument document, string scheme, bool needsCsrf)
        {
            var requirement = new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(scheme, document)] = []
            };
            if (needsCsrf)
            {
                requirement[new OpenApiSecuritySchemeReference(CsrfScheme, document)] = [];
            }

            return requirement;
        }
    }
}
