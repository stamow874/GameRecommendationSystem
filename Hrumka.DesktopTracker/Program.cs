
using Hrumka.DesktopTracker;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<GameProcessDetector>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();

host.Run();
