# Telegram Bot CSV Import Feature Phases

## Goal
Add a new project that hosts a Telegram bot capable of:
- receiving a CSV file in chat,
- showing the user the available import profiles,
- letting the user select one import profile,
- importing the CSV transactions into OpenBudgeteer,
- replying with the import result.

## Current Codebase Notes
The existing codebase already contains most of the CSV import logic, especially in:
- `OpenBudgeteer.Core/ViewModels/PageViewModels/ImportPageViewModel.cs`
- `OpenBudgeteer.Core/Common/CsvBankTransactionMapping.cs`
- `OpenBudgeteer.Core/Common/ParsedBankTransaction.cs`
- `OpenBudgeteer.Core/Common/Extensions/DuplicateMatchComparer.cs`

The current API exposes CRUD endpoints for import profiles, but it does not yet expose a dedicated CSV import execution endpoint. For the first implementation, the fastest and lowest-risk approach is to create a Telegram bot project that reuses the existing service layer directly against the same database.

---

## Phase 0 - Discovery and Design
### Objective
Confirm the implementation path and define the minimum viable scope.

### Status
Completed. See `TELEGRAM_BOT_PHASE_0.md` for the concrete Phase 0 decisions and MVP design output.

### Tasks
- Review the current import flow in `ImportPageViewModel`.
- Identify which parts are UI-specific and which should be reusable.
- Decide the bot hosting model:
  - polling for MVP,
  - webhook optional later.
- Decide whether conversation state is stored:
  - in memory for MVP,
  - Redis for persistence later.
- Define security restrictions for allowed Telegram users or chats.

### Deliverables
- Agreed architecture for the Telegram bot.
- Agreed MVP conversation flow.
- List of configuration keys required.

### Acceptance Criteria
- The implementation approach is documented.
- The MVP scope is clear and intentionally limited.

---

## Phase 1 - Extract Reusable Import Logic
### Objective
Move the CSV parsing, validation, duplicate detection, and import execution logic into a reusable service that is not tied to the Blazor UI.

### Status
Completed.

### Tasks
- Create a reusable import service in `OpenBudgeteer.Core`, for example:
  - `Importing/ITransactionImportService.cs`
  - `Importing/TransactionImportService.cs`
- Add result models, for example:
  - `ImportPreviewResult`
  - `ImportExecutionResult`
  - `ImportError`
- Refactor logic currently in `ImportPageViewModel` so it can be invoked from both Blazor and the Telegram bot.
- Reduce reliance on `ImportProfileViewModel` inside import internals where possible.
- Ensure the reusable service works from a CSV stream, not only from UI-uploaded files.

### Deliverables
- New reusable import service.
- Shared import result contracts.
- Existing import workflow still supported.

### Acceptance Criteria
- A caller can pass a CSV stream and an import profile ID and obtain:
  - preview data,
  - duplicate information,
  - import execution result.
- The new service can be consumed without any Blazor component dependency.

---

## Phase 2 - Create the Telegram Bot Project
### Objective
Add a dedicated project responsible for Telegram integration.

### Status
Completed.

### Tasks
- Create a new project in the solution, for example:
  - `OpenBudgeteer.TelegramBot`
- Use a .NET worker-style host.
- Add required package references, likely including:
  - `Telegram.Bot`
  - hosting and configuration packages as needed.
- Reference existing projects needed for import and persistence:
  - `OpenBudgeteer.Core`
  - `OpenBudgeteer.Core.Data`
  - `OpenBudgeteer.Core.Data.Services`
- Add the new project to `OpenBudgeteer.sln`.

### Deliverables
- New Telegram bot project scaffolded.
- Bot project builds with the solution.

### Acceptance Criteria
- The new project starts successfully.
- The bot project can resolve configuration and service dependencies.

---

## Phase 3 - Configure Infrastructure and Dependency Injection
### Objective
Wire the bot into the same persistence and service infrastructure as the rest of the solution.

### Tasks
- Configure the bot project to use the existing database initialization approach.
- Register `IServiceManager` using `EFCoreServiceManager`.
- Register the reusable transaction import service from Phase 1.
- Add Telegram-specific configuration keys, such as:
  - `TELEGRAM_BOT_TOKEN`
  - `TELEGRAM_ALLOWED_USER_IDS`
  - `TELEGRAM_ALLOWED_CHAT_IDS`
  - `TELEGRAM_USE_WEBHOOK` (optional)
  - `TELEGRAM_STATE_TTL_MINUTES`
- Decide whether state storage is in-memory or Redis-backed for the MVP.

### Deliverables
- Bot project with working DI container.
- Documented environment variables.

### Acceptance Criteria
- The bot can start and connect using the configured token.
- The bot can resolve OpenBudgeteer services and database access.

---

## Phase 4 - Implement Conversation State and Authorization
### Objective
Support a safe and predictable chat workflow.

### Tasks
- Add a conversation state model, for example:
  - current step,
  - Telegram chat ID,
  - Telegram user ID,
  - uploaded file reference,
  - selected import profile ID.
- Implement a state store:
  - in-memory for MVP,
  - Redis-backed later if needed.
- Restrict bot access to known users or chats.
- Add basic timeout and stale-session handling.

### Deliverables
- Conversation state abstraction.
- Authorization checks.
- Session lifecycle handling.

### Acceptance Criteria
- Unauthorized users are rejected.
- A user can upload a file, select a profile, and continue the same workflow.
- Expired or incomplete sessions fail gracefully.

---

## Phase 5 - Implement Telegram Command and File Handling
### Objective
Allow the bot to receive CSV files and prepare them for import.

### Tasks
- Implement command handling for `/start`, `/help`, and `/import`.
- Accept Telegram `Document` uploads.
- Validate uploaded files:
  - supported extension,
  - file size limit,
  - presence of content.
- Download the Telegram file into a stream.
- Store temporary file context in the conversation state.

### Deliverables
- Basic message/update router.
- File upload handler.
- User instructions in chat.

### Acceptance Criteria
- A user can start an import flow with `/import`.
- The bot accepts a CSV document and stores enough state to continue.
- Invalid uploads are rejected with a clear message.

---

## Phase 6 - Implement Import Profile Selection in Chat
### Objective
Allow the user to choose from the available import profiles.

### Tasks
- Load available import profiles from `IImportProfileService`.
- Send profile choices as inline keyboard buttons.
- Handle profile-selection callbacks.
- Store the selected profile in the conversation state.

### Deliverables
- Inline keyboard for profile selection.
- Callback handling for selected profile.

### Acceptance Criteria
- The bot lists the available import profiles.
- The selected profile is correctly captured and reused for the import.
- Missing or invalid profile selections are handled safely.

---

## Phase 7 - Implement Preview and Import Execution
### Objective
Run the actual CSV validation/import flow through the new reusable importer.

### Tasks
- After profile selection, run a preview using the uploaded CSV stream.
- Return a summary in chat, including at minimum:
  - total rows,
  - valid rows,
  - invalid rows,
  - duplicates.
- Offer actions such as:
  - import all,
  - import without duplicates,
  - cancel.
- Execute the selected import action.
- Reply with the final import result summary.

### Deliverables
- Import preview flow.
- Import execution flow.
- Final status messages.

### Acceptance Criteria
- A user can select a profile and receive a preview before import.
- The bot can import successfully and summarize the result.
- Duplicate handling works consistently with existing import logic.

---

## Phase 8 - Improve Error Handling and Observability
### Objective
Make failures diagnosable and user-facing messages clear.

### Tasks
- Add structured logging around:
  - Telegram update handling,
  - file download,
  - preview execution,
  - import execution.
- Return concise user-facing error messages.
- Log full exception details server-side.
- Ensure the bot recovers cleanly after failed imports.

### Deliverables
- Logging around critical paths.
- Friendly error messages.

### Acceptance Criteria
- Import failures do not crash the bot.
- Logs provide enough context to diagnose failures.
- Users receive clear next-step guidance after an error.

---

## Phase 9 - Align the Blazor Import Flow with the Shared Service
### Objective
Avoid duplication by letting the existing UI use the same reusable import logic.

### Tasks
- Refactor `ImportPageViewModel` to delegate parsing/validation/import behavior to the shared service.
- Preserve the current user experience in Blazor.
- Keep all current import-related tests passing.

### Deliverables
- Shared import path used by both Blazor and Telegram bot.

### Acceptance Criteria
- The Blazor import page still works.
- The Telegram bot and Blazor flow rely on the same import engine.

---

## Phase 10 - Deployment and Local Development Support
### Objective
Make the new bot project runnable in development and deployable with the rest of the system.

### Tasks
- Add container support for the bot project.
- Update compose files as needed, for example:
  - `compose.local.yaml`
  - `compose.feature-test.yaml`
- Add environment variables for the Telegram bot.
- Document local run instructions.

### Deliverables
- Bot container configuration.
- Updated compose setup.
- Local setup documentation.

### Acceptance Criteria
- The bot can be started locally with the existing development stack.
- The required configuration is documented and reproducible.

---

## Phase 11 - Testing
### Objective
Verify correctness and reduce regressions.

### Tasks
- Add unit tests for the reusable import service:
  - valid CSV import,
  - invalid CSV handling,
  - duplicate detection,
  - profile-specific parsing.
- Add tests for conversation state handling.
- Add tests for Telegram command/update routing where practical.
- Add integration tests for the full import flow into persistence.

### Deliverables
- Automated tests covering the main paths.

### Acceptance Criteria
- The most important happy paths and failure paths are covered.
- Existing import tests still pass.
- The Telegram import flow is stable enough for controlled rollout.

---

## Recommended MVP Scope
For the first deliverable, keep the scope intentionally small:
- Create `OpenBudgeteer.TelegramBot`.
- Use polling instead of webhooks.
- Restrict bot access to specific Telegram users/chats.
- Accept one CSV document.
- Show available import profiles.
- Run preview.
- Import with an option to skip duplicates.
- Reply with a concise success or error summary.

## Suggested Future Enhancements
After the MVP is stable, possible next steps include:
- webhook support,
- Redis-backed conversation state,
- richer import previews,
- downloading an import report file,
- support for multiple simultaneous imports per user,
- API endpoints for import preview and execution,
- admin commands for health and diagnostics.

