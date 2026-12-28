using System.Text.Json;
using System.Text.Json.Serialization;
using ColdRoom.Api.Alarms;
using ColdRoom.Api.Auth;
using ColdRoom.Api.Live;
using ColdRoom.Api.Receiving;
using ColdRoom.Api.Rooms;
using ColdRoom.Api.Silence;
using ColdRoom.Api.Web;
using ColdRoom.Application;
using ColdRoom.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure();
builder.Services.AddApplication();
builder.Services.AddLogin(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddCompression();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.Configure<BrokerOptions>(builder.Configuration.GetSection(BrokerOptions.SectionName));
builder.Services.AddSignalR();
builder.Services.AddSingleton<LiveUpdates>();
builder.Services.AddHostedService<ReadingReceiver>();
builder.Services.AddHostedService<SilenceLoop>();

var app = builder.Build();

app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCompression();
app.UseWebAppFiles();
app.UseAuthentication();
app.UseAuthorization();

var api = app.MapGroup("/api").AddEndpointFilter<AntiforgeryFilter>();
api.MapAuth();
api.MapRooms();
api.MapAlarms();
app.MapHub<LiveHub>(LiveHub.Path);
app.MapWebAppPages();

await app.Services.PrepareDatabaseAsync(app.Lifetime.ApplicationStopping);

await app.RunAsync();

public partial class Program;
