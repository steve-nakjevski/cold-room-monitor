using ColdRoom.Collector;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddWindowsService(options => options.ServiceName = "Cold Room Collector");
builder.Services.AddCollector(builder.Configuration);

builder.Build().Run();
