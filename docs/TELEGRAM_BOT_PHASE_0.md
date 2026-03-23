# Telegram Bot Feature - Phase 0 Output

## Purpose
This document captures the concrete decisions made during Phase 0 for the Telegram bot CSV import feature. It turns the high-level phase plan into an agreed MVP design that can be implemented in later phases.

## Phase 0 Status
Completed as a design and discovery milestone.

Acceptance criteria satisfied:
- the implementation approach is documented,
- the MVP scope is defined and intentionally limited,
- the conversation flow is described,
- the configuration keys required for the MVP are listed.

---

## 1. Architecture Decision

## Decision
For the MVP, the Telegram bot will be implemented as a **new dedicated .NET worker project** named `OpenBudgeteer.TelegramBot`.

The bot will **reuse the existing service layer directly against the same database** instead of calling the current HTTP API.

## Why this decision fits the current codebase
The current repository already contains:
- import profile persistence,
- transaction import persistence,
- CSV parsing and validation logic,
- database/service wiring through `EFCoreServiceManager`.

The current API does **not** yet expose an endpoint for executing CSV imports, only import-profile CRUD and transaction CRUD. Building the bot directly on the existing service layer minimizes scope for the MVP and avoids adding API surface before the import logic is properly extracted into a reusable service.

## Consequences
### Positive
- fastest path to a working MVP,
- least amount of new API contract design,
- reuses existing persistence and import-related logic,
- easier to iterate locally.

### Trade-offs
- the bot is coupled to the internal service layer,
- import logic must be refactored out of the Blazor-oriented view model before the design is clean,
- a future API-based integration may still be desirable.

---

## 2. Hosting Model Decision

## Decision
Use **Telegram long polling** for the MVP.

## Why
- simpler to set up locally,
- no public callback endpoint required,
- avoids webhook certificate/reverse-proxy work,
- sufficient for a low-volume personal or self-hosted deployment.

## Deferred
Webhook support is explicitly deferred until after the MVP is stable.

---

## 3. Import Engine Reuse Strategy

## Decision
Before implementing real bot import behavior, extract the CSV import flow into a reusable service in `OpenBudgeteer.Core`.

## Direction
Create a shared importer that can handle:
- loading an import profile,
- reading a CSV stream,
- parsing headers,
- validating rows,
- detecting duplicates,
- importing valid rows,
- returning structured preview/import results.

## Why
The current flow is centered around `ImportPageViewModel`, which is a UI-facing type. The bot should not depend on Blazor view-model behavior.

## Working assumption for later phases
The MVP bot will use a shared service such as:
- `ITransactionImportService`
- `TransactionImportService`

This is the main technical prerequisite for clean reuse.

---

## 4. Conversation State Decision

## Decision
Use an **in-memory conversation state store** for the MVP, behind an abstraction so it can be replaced later.

## Stored state per chat/user
The bot state should track at least:
- Telegram chat ID,
- Telegram user ID,
- current workflow step,
- uploaded file identifier and file name,
- selected import profile ID,
- timestamp of last activity.

## Why
- simple implementation,
- enough for the first release,
- avoids adding Redis complexity before the behavior is validated.

## Trade-offs
- state will be lost on process restart,
- imports in progress will need to be restarted by the user after restart,
- scaling to multiple bot instances is not supported in the MVP.

## Deferred
Redis-backed conversation state remains the preferred upgrade path after the MVP.

---

## 5. Security Decision

## Decision
The MVP bot will be **restricted to explicitly allowed Telegram users and/or chats**.

## Rules
- A valid bot token is required.
- Only configured Telegram user IDs or chat IDs may interact with import commands.
- Unauthorized users receive a rejection message and no import processing occurs.
- The bot must validate uploaded file type and size before processing.

## Why
The bot writes directly to the production database used by OpenBudgeteer. That makes unrestricted public access unacceptable for the MVP.

## Additional security notes
- No credentials should be hardcoded.
- Token and allowlists must come from environment/configuration.
- The bot should not echo sensitive configuration or full exception details back to chat.

---

## 6. MVP Scope Decision

## In scope for MVP
- new project: `OpenBudgeteer.TelegramBot`,
- long polling,
- restricted access by allowlist,
- `/start`, `/help`, `/import`,
- accepting a single CSV file as a Telegram document,
- listing available import profiles,
- letting the user choose one profile,
- running preview,
- confirming import,
- importing with a duplicate-handling option,
- replying with a concise result summary.

## Out of scope for MVP
- webhooks,
- public multi-user operation,
- Redis state persistence,
- advanced admin commands,
- downloadable result reports,
- API-first import execution,
- editing or creating import profiles from Telegram,
- simultaneous parallel import sessions per user.

---

## 7. MVP Conversation Flow

## Happy path
1. User sends `/import`.
2. Bot replies with instructions to upload a CSV file.
3. User uploads a CSV file as a Telegram document.
4. Bot validates the document metadata.
5. Bot loads all available import profiles.
6. Bot sends an inline keyboard with profile names.
7. User selects a profile.
8. Bot runs a preview using the uploaded file and selected profile.
9. Bot replies with a preview summary containing at least:
   - total rows,
   - valid rows,
   - invalid rows,
   - duplicates.
10. Bot offers actions:
   - import all,
   - import without duplicates,
   - cancel.
11. User chooses an action.
12. Bot executes the import.
13. Bot replies with a final result summary.
14. Bot clears the finished conversation state.

## Failure paths to handle in MVP
- unauthorized user,
- user sends non-document content,
- file is too large,
- unsupported file extension,
- no import profiles exist,
- selected profile no longer exists,
- preview fails due to invalid CSV/profile mismatch,
- import fails because of persistence or validation error,
- user action arrives after session timeout.

---

## 8. User Experience Decisions

## Response style
The bot should keep replies concise and operational.

## Preview message should include
- import profile name,
- account name from the profile if available,
- total records,
- valid records,
- invalid records,
- duplicate count.

## Final import result should include
- import profile name,
- attempted valid record count,
- imported count,
- skipped duplicate count if applicable,
- high-level failure count.

## Error message style
- user-facing chat messages should be short and actionable,
- detailed exception information must be logged server-side instead of being sent to the user.

---

## 9. Configuration Keys Required for MVP

## New keys
These keys should be introduced for the Telegram bot project:

- `TELEGRAM_BOT_TOKEN`
  - required
  - the Telegram bot API token

- `TELEGRAM_ALLOWED_USER_IDS`
  - optional but strongly recommended
  - comma-separated numeric Telegram user IDs

- `TELEGRAM_ALLOWED_CHAT_IDS`
  - optional but strongly recommended
  - comma-separated numeric Telegram chat IDs

- `TELEGRAM_STATE_TTL_MINUTES`
  - optional
  - session inactivity timeout for conversation state
  - suggested default: `30`

- `TELEGRAM_MAX_FILE_SIZE_BYTES`
  - optional
  - maximum accepted uploaded document size
  - suggested default: `5242880`

- `TELEGRAM_ALLOWED_EXTENSIONS`
  - optional
  - comma-separated list such as `.csv,.txt`

- `TELEGRAM_LONG_POLLING_TIMEOUT_SECONDS`
  - optional
  - suggested default: `30`

## Existing keys reused by the bot
The bot should reuse the existing database configuration approach already used elsewhere in the solution, including:
- `CONNECTION_PROVIDER`
- `CONNECTION_SERVER`
- `CONNECTION_PORT`
- `CONNECTION_DATABASE`
- `CONNECTION_USER`
- `CONNECTION_PASSWORD`
- `CONNECTION_ROOT_PASSWORD` if the runtime setup needs it

Redis keys are **not required** for the MVP if in-memory conversation state is used.

---

## 10. Project Structure Proposal for MVP

Suggested initial structure:

- `OpenBudgeteer.TelegramBot/Program.cs`
- `OpenBudgeteer.TelegramBot/BotHostedService.cs`
- `OpenBudgeteer.TelegramBot/TelegramUpdateRouter.cs`
- `OpenBudgeteer.TelegramBot/Options/TelegramBotOptions.cs`
- `OpenBudgeteer.TelegramBot/State/IConversationStateStore.cs`
- `OpenBudgeteer.TelegramBot/State/InMemoryConversationStateStore.cs`
- `OpenBudgeteer.TelegramBot/State/ImportConversationState.cs`
- `OpenBudgeteer.TelegramBot/Handlers/CommandHandler.cs`
- `OpenBudgeteer.TelegramBot/Handlers/DocumentHandler.cs`
- `OpenBudgeteer.TelegramBot/Handlers/ProfileSelectionHandler.cs`
- `OpenBudgeteer.TelegramBot/Handlers/ImportActionHandler.cs`

This structure is intended to keep Telegram-specific logic separate from import logic.

---

## 11. Risks Identified in Phase 0

## Risk 1 - import logic currently lives in a UI-oriented type
Mitigation:
- prioritize extraction into a shared service before building the real bot execution path.

## Risk 2 - bot writes directly into the production database
Mitigation:
- restrict access by Telegram allowlist,
- preview before import,
- support import without duplicates.

## Risk 3 - in-memory state is lost on restart
Mitigation:
- accept this for MVP,
- keep sessions short,
- provide clear restart/cancel guidance,
- add Redis later if needed.

## Risk 4 - malformed or very large files
Mitigation:
- validate extension and file size before download/processing,
- return a friendly error message.

---

## 12. Resolved MVP Decisions From Follow-Up Clarifications

The following items were clarified after the initial Phase 0 draft:

- **Chat type**
  - MVP will support **direct chats only**.

- **Profile selection behavior**
  - The import profile is selected interactively by the user during the chat flow.
  - There is no additional Telegram-user-based profile filtering in the MVP.

- **API endpoint strategy**
  - Moving import execution behind dedicated API endpoints remains a possible future direction,
    but it is explicitly deferred for now.

- **Preview persistence after restart**
  - Preview summaries will **not** be persisted for retry after restart in the MVP.

- **File-based import reports**
  - The bot will **not** generate downloadable report files in the MVP.
  - Simple status and result messages in chat are sufficient.

---

## 13. Implementation Readiness Summary

Phase 0 concludes with the following implementation direction:
- build a dedicated worker project,
- use long polling,
- restrict access by Telegram allowlist,
- extract the import engine into a shared service,
- keep state in memory for the MVP,
- support preview and confirmation before import,
- defer API-first integration, webhooks, and Redis until after MVP validation.

The next implementation step is **Phase 1: Extract Reusable Import Logic**.

