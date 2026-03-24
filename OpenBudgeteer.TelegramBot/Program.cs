using DotNetEnv;
using DotNetEnv.Configuration;
using OpenBudgeteer.TelegramBot;

var builder = Host.CreateApplicationBuilder(args);
var configuration = new ConfigurationBuilder()
	.AddDotNetEnv(".env", LoadOptions.TraversePath())
	.AddConfiguration(builder.Configuration)
	.Build();

builder.Services.AddSingleton<IConfiguration>(configuration);
builder.Services.AddHostedService<TelegramBotWorker>();

var host = builder.Build();
await host.RunAsync();
