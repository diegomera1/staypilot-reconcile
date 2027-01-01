using Microsoft.AspNetCore.DataProtection;
using StayPilot.Review;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.WebHost.ConfigureKestrel(server =>
{
    server.AddServerHeader = false;
    server.Limits.MaxRequestBodySize = ReviewApi.MaximumBytes + 1;
    server.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
    server.Limits.MaxConcurrentConnections = 100;
});
builder.Services.AddRazorPages();
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
builder.Services.AddSingleton<LocalProperties>();
var app = builder.Build();
_ = app.Services.GetRequiredService<LocalProperties>();
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.CacheControl = "no-store";
    headers["Referrer-Policy"] = "no-referrer";
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Robots-Tag"] = "noindex, nofollow";
    headers["X-Frame-Options"] = "DENY";
    headers["Content-Security-Policy"] = "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'";
    await next(context);
});
app.UseStaticFiles();
app.MapRazorPages();
app.MapGet("/api/health", () => new { service = "staypilot-reconcile", status = "ok" });
app.MapGet("/api/v1/examples/{property}/{scenario}", Training.Download);
app.MapPost("/api/v1/properties/{property}/reconciliations", ReviewApi.Reconcile);
app.Run();

public partial class Program;
