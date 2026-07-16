using GlobalDiagnosticsApi.Middleware;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole();
builder.Services.AddControllers();

var app = builder.Build();

// Keep this early so it measures controller execution and formats unhandled errors.
app.UseMiddleware<DiagnosticMiddleware>();
app.UseAuthorization();
app.MapControllers();

app.Run();
