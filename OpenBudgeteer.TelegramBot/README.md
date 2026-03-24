# OpenBudgeteer.TelegramBot

Phase 2 scaffold for the Telegram bot integration.

## Current scope
- .NET worker host
- Telegram client package reference
- Shared OpenBudgeteer project references for future import and persistence work
- Configuration bootstrap that can read values from `.env`
- Placeholder hosted service that keeps the process alive and logs startup status

## Not implemented yet
- Telegram update polling or webhooks
- Database/service registration
- Conversation state handling
- CSV upload handling
- Import profile selection and import execution

## Run locally
```bash
cd "/Users/ivo.strficek/Desktop/github/OpenBudgeteer"
dotnet run --project OpenBudgeteer.TelegramBot/OpenBudgeteer.TelegramBot.csproj
```

If `TELEGRAM_BOT_TOKEN` is present in the environment or `.env`, the scaffold will report that the token is configured, but it will not connect to Telegram until later phases are implemented.

