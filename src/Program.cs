var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.MapGet("/api/health", () => new { service = "staypilot-reconcile", status = "ok" });
app.Run();

public partial class Program;
