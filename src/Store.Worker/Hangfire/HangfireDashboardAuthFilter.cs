using System.Net.Http.Headers;
using System.Text;
using Hangfire.Dashboard;

namespace Store.Worker.Hangfire;

/// <summary>
/// Filter de autorização simples para o Hangfire Dashboard. Em dev permite
/// anônimo; em prod exige Basic-Auth com username/password fornecidos via
/// env vars (<c>Hangfire__Dashboard__Username/Password</c>).
/// </summary>
internal sealed class HangfireDashboardAuthFilter : IDashboardAuthorizationFilter
{
    private readonly string? _username;
    private readonly string? _password;
    private readonly bool _allowAnonymous;

    public HangfireDashboardAuthFilter(string? username, string? password, bool allowAnonymous)
    {
        _username = username;
        _password = password;
        _allowAnonymous = allowAnonymous;
    }

    public bool Authorize(DashboardContext context)
    {
        if (_allowAnonymous) return true;
        if (string.IsNullOrEmpty(_username) || string.IsNullOrEmpty(_password))
            return false; // sem credenciais em prod → bloqueia.

        var http = context.GetHttpContext();
        var header = http.Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(header) || !AuthenticationHeaderValue.TryParse(header, out var auth) || auth.Scheme != "Basic" || auth.Parameter is null)
        {
            http.Response.Headers["WWW-Authenticate"] = "Basic";
            http.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return false;
        }

        try
        {
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(auth.Parameter));
            var separator = decoded.IndexOf(':');
            if (separator < 0) return false;
            var user = decoded[..separator];
            var pass = decoded[(separator + 1)..];
            return user == _username && pass == _password;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
