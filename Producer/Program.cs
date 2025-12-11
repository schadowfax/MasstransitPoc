using Contracts;
using HealthChecks.UI.Client;
using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Producer;
using Serilog;
using Serilog.Sinks.SystemConsole.Themes;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Host.UseSerilog((context, configuration) =>
{
    configuration
        .Enrich.FromLogContext()
        .WriteTo.Console(
            theme: AnsiConsoleTheme.Code,
            outputTemplate: "{Timestamp:HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}",
            applyThemeToRedirectedOutput: true)
        .WriteTo.File(
            path: "logs/producer-.log",
            rollingInterval: RollingInterval.Day,
            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}",
            retainedFileCountLimit: 30,
            buffered: false,
            flushToDiskInterval: TimeSpan.FromSeconds(1))
        .MinimumLevel.Debug()
        .ReadFrom.Configuration(context.Configuration);
});

builder.Services.AddHealthChecks();
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<SimpleBatchConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

        cfg.ReceiveEndpoint("simple_message_queue", e =>
        {
            e.PrefetchCount = 250;
            e.Batch<SimpleMessage>(b =>
            {
                e.UseMessageRetry(x => x.None());
                b.MessageLimit = 250;
                b.TimeLimit = TimeSpan.FromHours(2);
                b.Consumer<SimpleBatchConsumer, SimpleMessage>(context);
            });
        });
    });
});

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.UseRouting();
host.MapHealthChecks("/health/ready", new HealthCheckOptions()
{
    Predicate = (check) => check.Tags.Contains("ready"),
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse,
    ResultStatusCodes = {
        [HealthStatus.Healthy] = StatusCodes.Status200OK,
        [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable,
        [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
    },
});
host.MapHealthChecks("/health/live", new HealthCheckOptions());
try
{
    Log.Information("Starting web host");
    host.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Host terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
