using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using ProductCrud.Blazor.Components;
using ProductCrud.Blazor.Configuration;
using ProductCrud.Blazor.Models;
using ProductCrud.Blazor.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<Auth0Options>(
    builder.Configuration.GetSection(Auth0Options.SectionName));

var auth0 = builder.Configuration.GetSection("Auth0").Get<Auth0Options>()
    ?? throw new InvalidOperationException("Auth0 configuration is missing.");

// ─── Razor Components (Interactive Server) ────────────────────────────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddCircuitOptions(options => options.DetailedErrors = builder.Environment.IsDevelopment());

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAccessTokenProvider, AccessTokenProvider>();
builder.Services.AddScoped<LoginService>();
builder.Services.AddHttpClient<Auth0LoginService>();

// ─── Authentication / Authorization ──────────────────────────────────────────
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/access-denied";
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireClaim("permissions", "admin:access"));
});

// ─── HTTP Client for API ──────────────────────────────────────────────────────
var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5000";
builder.Services.AddTransient<AccessTokenHandler>();
builder.Services.AddHttpClient<ProductApiService>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
})
.AddHttpMessageHandler<AccessTokenHandler>();

builder.Services.AddHttpClient<UserApiService>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
})
.AddHttpMessageHandler<AccessTokenHandler>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapPost("/Account/Login", async (
    HttpContext context,
    LoginService loginService,
    [FromForm] LoginModel model,
    [FromForm] string? returnUrl) =>
{
    if (string.IsNullOrWhiteSpace(model.Email) || string.IsNullOrWhiteSpace(model.Password))
    {
        context.Response.Redirect($"/login?error={Uri.EscapeDataString("Email and password are required.")}");
        return;
    }

    var (success, error) = await loginService.SignInAsync(model, returnUrl);
    if (!success)
    {
        var errorQuery = Uri.EscapeDataString(error ?? "Sign in failed.");
        var returnQuery = Uri.EscapeDataString(returnUrl ?? "/");
        context.Response.Redirect($"/login?error={errorQuery}&returnUrl={returnQuery}");
        return;
    }

    context.Response.Redirect(string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl);
}).AllowAnonymous();

app.MapGet("/Account/Logout", async (HttpContext context) =>
{
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    context.Response.Redirect("/login");
}).RequireAuthorization();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
