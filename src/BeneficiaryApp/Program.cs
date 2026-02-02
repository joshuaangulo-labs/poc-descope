using Shared;

var builder = WebApplication.CreateBuilder(args);

var projectId = builder.Configuration["Descope:ProjectId"]
    ?? throw new InvalidOperationException("Descope:ProjectId not configured");

builder.Services.AddRazorPages();
builder.Services.AddDescopeAuth(projectId, requiredRole: "beneficiary");

var app = builder.Build();

app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/auth/callback", () => Results.Content(AuthCallbackPage.Html, "text/html"));

app.MapPost("/auth/set-session", (HttpContext ctx, SetSessionRequest req) =>
{
    ctx.Response.Cookies.Append("descope_session", req.Token, new CookieOptions
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        MaxAge = TimeSpan.FromHours(1)
    });
    return Results.Ok();
});

app.MapPost("/auth/logout", (HttpContext ctx) =>
{
    ctx.Response.Cookies.Delete("descope_session");
    return Results.Redirect("http://localhost:5000");
});

app.MapRazorPages().RequireAuthorization("RequireAppRole");

app.Run();

record SetSessionRequest(string Token);

static class AuthCallbackPage
{
    public const string Html = """
        <!DOCTYPE html>
        <html><head><title>Authenticating...</title></head>
        <body>
        <p>Setting up session...</p>
        <script>
          const hash = window.location.hash.substring(1);
          const params = new URLSearchParams(hash);
          const token = params.get('token');
          if (token) {
            fetch('/auth/set-session', {
              method: 'POST',
              headers: { 'Content-Type': 'application/json' },
              body: JSON.stringify({ token })
            }).then(r => {
              if (r.ok) window.location.href = '/';
              else document.body.textContent = 'Session setup failed: ' + r.status;
            }).catch(err => {
              document.body.textContent = 'Error: ' + err.message;
            });
          } else {
            document.body.textContent = 'No token provided.';
          }
        </script>
        </body></html>
        """;
}
