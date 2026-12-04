using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Application;

namespace ScrapAgent.Admin;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AdminAuthorizeAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var token = context.HttpContext.Session.GetString("AdminSessionToken");
        var auth = context.HttpContext.RequestServices.GetRequiredService<IAdminAuthenticationService>();
        if (string.IsNullOrWhiteSpace(token) || !await auth.ValidateSessionAsync(token, context.HttpContext.RequestAborted))
            context.Result = new UnauthorizedObjectResult(new { error = "admin_auth_required" });
    }
}
