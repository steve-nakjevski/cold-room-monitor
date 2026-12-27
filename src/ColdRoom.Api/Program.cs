using ColdRoom.Api.Receiving;
using ColdRoom.Api.Silence;
using ColdRoom.Application;
using ColdRoom.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure();
builder.Services.AddApplication();
builder.Services.Configure<BrokerOptions>(builder.Configuration.GetSection(BrokerOptions.SectionName));
builder.Services.AddHostedService<ReadingReceiver>();
builder.Services.AddHostedService<SilenceLoop>();

var app = builder.Build();

await app.Services.PrepareDatabaseAsync(app.Lifetime.ApplicationStopping);

await app.RunAsync();

public partial class Program;
