using System.Reflection;
using Microsoft.AspNetCore.DataProtection;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using ScrapAgent.Admin;
using ScrapAgent.AgentKernel;
using ScrapAgent.AgentKernel.Configuration;
using ScrapAgent.AgentKernel.Observability;
using ScrapAgent.Api;
using ScrapAgent.Application;
using ScrapAgent.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var otlpEndpointText = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] ?? builder.Configuration["Observability:OtlpEndpoint"];
if (Uri.TryCreate(otlpEndpointText, UriKind.Absolute, out var otlpEndpoint))
{
    builder.Services.AddOpenTelemetry()
        .ConfigureResource(resource => resource.AddService("ScrapAgent"))
        .WithTracing(tracing => tracing
            .AddAspNetCoreInstrumentation()
            .AddSource(AgentDiagnostics.ActivitySource.Name)
            .AddOtlpExporter(exporter =>
            {
                exporter.Endpoint = otlpEndpoint;
                exporter.Protocol = OtlpExportProtocol.Grpc;
            }))
        .WithMetrics(metrics => metrics
            .AddAspNetCoreInstrumentation()
            .AddMeter(AgentDiagnostics.Meter.Name)
            .AddOtlpExporter(exporter =>
            {
                exporter.Endpoint = otlpEndpoint;
                exporter.Protocol = OtlpExportProtocol.Grpc;
            }));
}

var dataProtectionKeyDirectory = builder.Configuration["DataProtection:KeyDirectory"];
if (string.IsNullOrWhiteSpace(dataProtectionKeyDirectory))
    dataProtectionKeyDirectory = Path.Combine(builder.Environment.ContentRootPath, "data", "data-protection-keys");
Directory.CreateDirectory(dataProtectionKeyDirectory);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeyDirectory))
    .SetApplicationName("ScrapAgent");

var adminAssembly = Assembly.Load("Admin");

builder.Services.AddControllersWithViews().AddApplicationPart(adminAssembly);
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();
builder.Services.AddApiServices();
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddAdminServices();
builder.Services.AddAgentKernel(builder.Configuration);
builder.Services.PostConfigure<AgentOptions>(options =>
{
    var workRoot = builder.Configuration["WORK_ROOT"];
    if (!string.IsNullOrWhiteSpace(workRoot))
        options.WorkspaceRoot = workRoot;

    if (!Path.IsPathRooted(options.WorkspaceRoot))
        options.WorkspaceRoot = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), options.WorkspaceRoot));
    else
        options.WorkspaceRoot = Path.GetFullPath(options.WorkspaceRoot);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

if (Directory.Exists(app.Environment.WebRootPath))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}
app.UseRouting();
app.UseSession();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/metrics", () => Results.Text(AgentDiagnostics.RenderPrometheus(), "text/plain; version=0.0.4; charset=utf-8"));
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();

public partial class Program;
