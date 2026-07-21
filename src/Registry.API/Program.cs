using Registry.Database;
using Registry.CaseManager;
using Registry.Search;
using Registry.Timeline;
using Registry.IOC;
using Registry.Analysis;
using Registry.Reporting;
using Registry.API.Services;

var builder = WebApplication.CreateBuilder(args);

// Services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c => c.SwaggerDoc("v1", new() { Title = "RIP Registry Intelligence API", Version = "v1" }));

// CORS — allow Next.js dev server
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:3000", "http://localhost:3001", "http://localhost:5000")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

// Core services registered as singletons so DB connection is shared
var dbPathConfig = builder.Configuration["DatabasePath"];
var dbPath = string.IsNullOrWhiteSpace(dbPathConfig) ? Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    "RIP", "rip.db") : dbPathConfig;

Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

var dbManager = new DatabaseManager(dbPath);
await dbManager.InitializeAsync();

builder.Services.AddSingleton(dbManager);
builder.Services.AddSingleton<CaseService>();
builder.Services.AddSingleton<SearchService>();
builder.Services.AddSingleton<TimelineService>();
builder.Services.AddSingleton<IocExtractor>();
builder.Services.AddSingleton<DiffEngine>();
builder.Services.AddSingleton<ArtifactParser>();
builder.Services.AddSingleton<ReportGenerator>();
builder.Services.AddSingleton<IChatService, ChatService>();

var app = builder.Build();

app.UseCors();

// Serve Next.js static export from wwwroot
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "RIP API v1");
    c.RoutePrefix = "swagger";
});

app.UseRouting();
app.MapControllers();

// Fallback: serve index.html for SPA routing
app.MapFallbackToFile("index.html");

// Auto-open browser
if (!args.Contains("--no-browser"))
{
    var url = "http://localhost:5000";
    Task.Delay(1500).ContinueWith(_ =>
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { }
    });
}

app.Run("http://localhost:5000");
