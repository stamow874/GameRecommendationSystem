
using Hrumka.DesktopTracker;
using Hrumka.DesktopTracker.Detectors;
using Hrumka.DesktopTracker.Security;
using Hrumka.DesktopTracker.Services;
using Hrumka.DesktopTracker.Storage;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<GameProcessDetector>();
builder.Services.AddSingleton<SteamGameDetector>();
builder.Services.AddSingleton<SessionStorage>();
builder.Services.AddSingleton<TokenStorage>();

builder.Services.AddHttpClient<TrackerConnectionService>(client =>
{
    client.BaseAddress = new Uri("https://localhost:7292/");
});

builder.Services.AddHostedService<Worker>();

var host = builder.Build();

var connectionService = host.Services
    .GetRequiredService<TrackerConnectionService>();

await connectionService.EnsureConnectedAsync();

await host.RunAsync();
