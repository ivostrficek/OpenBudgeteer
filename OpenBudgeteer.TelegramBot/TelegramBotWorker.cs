namespace OpenBudgeteer.TelegramBot;

public sealed class TelegramBotWorker : BackgroundService
{
    private const string TELEGRAM_BOT_TOKEN_CONFIGURATION_KEY = "TELEGRAM_BOT_TOKEN";

    private readonly IConfiguration _configuration;
    private readonly ILogger<TelegramBotWorker> _logger;

    public TelegramBotWorker(IConfiguration configuration, ILogger<TelegramBotWorker> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var tokenConfigured = !string.IsNullOrWhiteSpace(_configuration[TELEGRAM_BOT_TOKEN_CONFIGURATION_KEY]);

        _logger.LogInformation(
            "OpenBudgeteer Telegram bot scaffold is running. Token configured: {TokenConfigured}. Full Telegram update handling will be added in the next phases.",
            tokenConfigured);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("OpenBudgeteer Telegram bot scaffold is stopping.");
        }
    }
}


