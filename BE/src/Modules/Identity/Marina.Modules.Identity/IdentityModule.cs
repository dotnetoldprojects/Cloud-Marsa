using System.Text;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Application.Audit.GetAuditLogs;
using Marina.Modules.Identity.Application.Auth;
using Marina.Modules.Identity.Application.Permissions.GetPermissions;
using Marina.Modules.Identity.Application.Roles.CreateRole;
using Marina.Modules.Identity.Application.Roles.DeleteRole;
using Marina.Modules.Identity.Application.Roles.GetRoles;
using Marina.Modules.Identity.Application.Roles.UpdateRole;
using Marina.Modules.Identity.Application.Users.CreateUser;
using Marina.Modules.Identity.Application.Users.GetUserById;
using Marina.Modules.Identity.Application.Users.GetUsers;
using Marina.Modules.Identity.Application.Users.RemovePermissionOverride;
using Marina.Modules.Identity.Application.Users.ResetUserPassword;
using Marina.Modules.Identity.Application.Users.SetPermissionOverride;
using Marina.Modules.Identity.Application.Users.UpdateUser;
using Marina.Modules.Identity.Contracts;
using Marina.Modules.Identity.Endpoints;
using Marina.Modules.Identity.Infrastructure;
using Marina.Modules.Identity.Security;
using Marina.Modules.Identity.Web;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Marina.Modules.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Tenant provisioning seed step (first admin user)
        services.Configure<AdminSeedOptions>(configuration.GetSection("Provisioning:Admin"));
        services.AddScoped<ITenantSeedStep, AdminUserSeeder>();

        // JWT authentication
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        if (string.IsNullOrWhiteSpace(jwt.SigningKey) || Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey must be configured and at least 32 bytes long (use env var Jwt__SigningKey outside development).");
        }

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = context =>
                    {
                        context.HandleResponse();
                        return AuthProblems.WriteAsync(
                            context.HttpContext,
                            StatusCodes.Status401Unauthorized,
                            "UNAUTHENTICATED",
                            "مطلوب تسجيل الدخول أو أن التوكن غير صالح أو منتهي الصلاحية.");
                    },
                    OnForbidden = context => AuthProblems.WriteAsync(
                        context.HttpContext,
                        StatusCodes.Status403Forbidden,
                        "FORBIDDEN",
                        "ليس لديك صلاحية لتنفيذ هذه العملية.")
                };
            });

        // Permission-based authorization ("Permission:<code>" policies)
        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

        // Authentication + current-user services
        services.AddScoped<JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();

        // Handlers
        services.AddScoped<IQueryHandler<GetUsersQuery, IReadOnlyList<UserListItemDto>>, GetUsersHandler>();
        services.AddScoped<IQueryHandler<GetUserByIdQuery, UserDetailDto>, GetUserByIdHandler>();
        services.AddScoped<ICommandHandler<CreateUserCommand, UserDetailDto>, CreateUserHandler>();
        services.AddScoped<ICommandHandler<UpdateUserCommand, UserDetailDto>, UpdateUserHandler>();
        services.AddScoped<ICommandHandler<ResetUserPasswordCommand, bool>, ResetUserPasswordHandler>();
        services.AddScoped<ICommandHandler<SetUserPermissionOverrideCommand, UserDetailDto>, SetUserPermissionOverrideHandler>();
        services.AddScoped<ICommandHandler<RemoveUserPermissionOverrideCommand, bool>, RemoveUserPermissionOverrideHandler>();

        services.AddScoped<IQueryHandler<GetAuditLogsQuery, AuditLogPageDto>, GetAuditLogsHandler>();

        services.AddScoped<IQueryHandler<GetPermissionsQuery, IReadOnlyList<PermissionDto>>, GetPermissionsHandler>();
        services.AddScoped<IQueryHandler<GetRolesQuery, IReadOnlyList<RoleDto>>, GetRolesHandler>();
        services.AddScoped<ICommandHandler<CreateRoleCommand, RoleDto>, CreateRoleHandler>();
        services.AddScoped<ICommandHandler<UpdateRoleCommand, RoleDto>, UpdateRoleHandler>();
        services.AddScoped<ICommandHandler<DeleteRoleCommand, bool>, DeleteRoleHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapAuthEndpoints();
        endpoints.MapUserEndpoints();
        endpoints.MapRoleEndpoints();
        endpoints.MapAuditEndpoints();
        return endpoints;
    }
}
