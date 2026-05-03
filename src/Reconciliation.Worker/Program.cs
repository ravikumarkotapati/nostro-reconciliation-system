using Reconciliation.Core.Interfaces;
using Reconciliation.Infrastructure.Observability;
using Reconciliation.Infrastructure.Services;
using Reconciliation.Messaging;
using Reconciliation.Persistence.Repositories;
using Reconciliation.Worker;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

Log.Logger = new LoggerConfiguration()
    .Enrich.FromLogContext()
    .WriteTo.Console(
        outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .WriteTo.File(
        "logs/reconciliation-worker-.log",
        rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Logging.ClearProviders();
builder.Logging.AddSerilog();

builder.Services.AddSingleton<IAppMetrics, InMemoryAppMetrics>();

builder.Services.AddScoped<IReconciliationRepository, ReconciliationRepository>();
builder.Services.AddScoped<IReconciliationService, ReconciliationService>();

builder.Services.AddSingleton<MqConsumer>();

builder.Services.AddHostedService<Worker>();
builder.Services.AddHostedService<MetricsReporter>();

var host = builder.Build();
host.Run();