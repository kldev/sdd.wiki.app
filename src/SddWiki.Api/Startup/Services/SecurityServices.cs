using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Settings;
using SddWiki.Api.Security;
using SddWiki.Api.Security.Oidc;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence.Security;

namespace SddWiki.Api.Startup.Services;

public static class SecurityServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>Sign-in with a session cookie checked against wiki.sessions, bcrypt passwords, external OIDC sign-in and the policies.</summary>
        public void AddWikiSecurity()
        {
            builder.Services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
            // one rule for the whole installation; an invalid setting stops the start instead of being ignored
            builder.Services.AddSingleton(
                new PasswordPolicy(builder.Configuration.GetValue(PasswordPolicy.MinLengthSetting, PasswordPolicy.DefaultMinLength))
            );
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<CurrentUser>();
            builder.Services.AddScoped<Features.Audit.AuditLog>();

            // the cookie and the stored secrets are encrypted with these keys: kept in the database, so they outlive a
            // restart or a new pod (no volume) and every instance shares them
            builder.Services.AddDataProtection().SetApplicationName("SddWiki");
            builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>, DatabaseKeyRepositorySetup>();

            builder.Services.AddSingleton<OidcSecretProtector>();
            builder.Services.AddSingleton<OidcOptionsSetup>();
            builder.Services.AddSingleton<IConfigureOptions<OpenIdConnectOptions>>(sp => sp.GetRequiredService<OidcOptionsSetup>());
            builder.Services.AddHttpClient(TestSignInSettings.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));

            builder
                .Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                // personal access tokens for agents, used only by the MCP endpoint (policy WikiPolicies.Agent)
                .AddScheme<AuthenticationSchemeOptions, AccessTokenAuthentication>(AccessTokenAuthentication.SchemeName, null)
                // options come from wiki.oidc_settings through OidcOptionsSetup, not from here
                .AddOpenIdConnect(OidcScheme.Name, _ => { })
                .AddCookie(options =>
                {
                    options.Cookie.Name = SessionCookie.Name;
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.ExpireTimeSpan = Session.PersistentLifetime;
                    options.SlidingExpiration = false;
                    options.Events = new CookieAuthenticationEvents
                    {
                        OnValidatePrincipal = SessionValidation.ValidateAsync,
                        // an API answers 401/403 with problem+json, it does not redirect to a login page
                        OnRedirectToLogin = context =>
                            ProblemResult
                                .Unauthorized(new Problem("auth.required", null, "Sign in to continue."))
                                .ExecuteAsync(context.HttpContext),
                        OnRedirectToAccessDenied = context =>
                            (
                                context.HttpContext.User.HasClaim(c => c.Type == SessionCookie.MustChangePasswordClaim)
                                    ? ProblemResult.Forbidden(
                                        new Problem("auth.password_change_required", null, "Set your own password first.")
                                    )
                                    : ProblemResult.Forbidden(new Problem("auth.forbidden", null, "You are not allowed to do this."))
                            ).ExecuteAsync(context.HttpContext),
                    };
                });

            builder
                .Services.AddAuthorizationBuilder()
                .SetDefaultPolicy(
                    new AuthorizationPolicyBuilder()
                        .RequireAuthenticatedUser()
                        .RequireAssertion(context => !context.User.HasClaim(c => c.Type == SessionCookie.MustChangePasswordClaim))
                        .Build()
                )
                .AddPolicy(WikiPolicies.SignedIn, policy => policy.RequireAuthenticatedUser())
                .AddPolicy(WikiPolicies.Agent, policy =>
                    policy.AddAuthenticationSchemes(AccessTokenAuthentication.SchemeName).RequireAuthenticatedUser()
                )
                .AddPolicy(WikiPolicies.Admin, policy =>
                    policy
                        .RequireAuthenticatedUser()
                        .RequireAssertion(context => !context.User.HasClaim(c => c.Type == SessionCookie.MustChangePasswordClaim))
                        .RequireRole(nameof(GlobalRole.Owner), nameof(GlobalRole.Admin))
                );
        }
    }
}
