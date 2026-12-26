# Studio 0.6.2 architecture

## Recent chats in 0.6.2

- LocalUpdates refreshes the current account's index on activation and on a 30/120 second foreground/background timer. Explicit navigation, search, thread creation and newer callbacks win. An idle refresh updates list metadata without resuming a thread or reloading the transcript.
- The optional CloudListReader reads the active Chromium cache index in the packaged Windows desktop app. It checks only the newest eligible first page by cache entry creation time. It rejects unsupported layouts, filters, partial writes and tied timestamps. CloudDecoder limits compressed and expanded size. The [Brotli decoder](../third_party/Brotli/README.md) is bundled with its license. Desktop cache formats may change independently of the local Codex protocol.
- CloudSource keeps an ID, display title and update time for each eligible row. CloudPair is scoped by the local account and workspace fields available from the app server. Each page must contain two distinct original matches. Automatic refresh only advances the timestamp. Titles never authorize a link. The cache itself cannot certify ownership. See [security notes](../SECURITY.md).
- CloudUpdates revalidates identity, list continuity and membership before launching a canonical HTTPS URL. CloudSidebar merges rows for display and search without inserting cloud records into the Codex catalog, queue, project assignments or transcript. No global protocol handler is installed.
- Run `build/Studio.Tests.exe --render-cloud sample.png` or `--render-cloud-en` for fictional layouts. Regular tests include cross-account mismatch, duplicate names, lost overlap, invalid URLs, unavailable lists and stale clicks. Private integration checks are opt-in. Keep account material and conversation identifiers out of CI.

## Reading and delivery in 0.6.2

- `HistoryReader.cs` and `HistoryView.cs` prefer summaries with deferred images. They validate image references against the original message and fetch work details when the user expands a group. Unsupported responses fall back to full pages. A bounded in-memory excerpt can cover the interval before a fresh read. Manual scrolling cancels automatic seeking.
- `Delivery.cs` assigns a client message ID to each attempt. A saved user item with that ID can resolve a missing acknowledgement. Matching text alone cannot. Queue delivery is local to Studio. Resuming after a destination or permission change requires review.
- `TaskSignals.cs` scopes progress to the thread, turn and item. The activity view can read a thread goal. Project notes and achievements still require explicit user input.
- `Skydive.cs` resolves the registered Windows application through the shell. Run `build/Studio.Tests.exe --skydive-probe` to check registration without activation. Use `--render-signals sample.png` or `--render-signals-en sample.png` for fictional six-seat previews. `--bench` measures off-screen warm switching only.

## Interface language

The Windows display language provides the initial default. The preference file holds only a language code. Studio applies the choice before creating the WPF shell. The language menu refreshes dynamic resources and derived labels in place. Tool counts and work durations are formatted when visible rows render. Keep user text, identifiers, paths, project assignments and Codex protocol values independent of the interface language.

Use L.T for app text, L.Count for counts, and L.State for fixed status labels cached by a tab. Do not register user content as a status label. Keep the offline examples in each language self-contained.

## File attachments

The composer accepts local FileDrop lists from the conversation pane, clipboard or file picker. Each chat owns a list of attachments. The queue takes a snapshot of that list and the resolved input at enqueue time. The file paths stay live and are checked again before dispatch. Screenshots alone carry cleanup actions, held through completion for both new turns and steering.

Images use localImage inputs. Other files use the same quoted path syntax as local @ references, appended after tool tokens are resolved. The offline test runner supports --render-files and --render-files-en with fictional attachments.

## Project overview

Ctrl + G projects the official catalog onto user notes, keyed by project ID. Unedited projects require no writes. Manual folder entries and previous pause flags are preserved. Priority precedes due date and only editing progress updates the last progress date. The existing UI timer checks the local day.

The project picker and tracking view never request chat history. A separate conversation status view can be scoped to a single project key. The test executable renders the [fictional project list](progress.png) with `--render-progress`.

## Achievement wall

The [wall](wall.png) groups manually confirmed records by date. Each record keeps a project key and name, title, description, date, optional file reference and optional JPEG thumbnail. Marking a cover clears other covers for that day. The project overview and the wall use independent local records. A user-initiated export serializes one day to escaped HTML with embedded thumbnails. The test executable supports `--render-wall` with fictional projects.

## Conversation status

The list is a separate view on top of the current workspace. It reuses the project resolver, conversation objects and routing checks. The normal transcript and composer stay mounted underneath. A separate cursor pages through local thread metadata. The visible counts reflect loaded rows. Expanding an unread row requests a single turn without resuming a thread. Request generations protect against stale replies and delayed index responses.

Live steps come from `turn/plan/updated`. The row favors the current step during execution and the final reply upon completion. Turn completion makes no claim about project completion.

## Exit review

`client/ExitReview.cs` lists the open seats that already require an exit warning. It uses the same numbering, title and project labels as the workspace. Status chips describe simultaneous work, queue counts and draft types. They do not display draft bodies, image paths, queued messages or request payloads. The dialog refreshes twice a second while open and checks again on confirmation. Normal processing continues while the user reviews the list.

Each row holds the original chat object. Selecting a row cancels closing and returns to the same chat even when names match. The default action and Escape keep Studio open. Selecting a pending request performs no approval or rejection. The exit tests use synthetic data. Running `build/Studio.Tests.exe --render-exit sample.png` after a test build renders the [dialog content](exit.png) without a native title bar.

## Work history

`client/TurnText.cs` classifies visible text using the item's phase. It filters browser control lines in assistant messages and holds possible directive prefixes during streaming. User text and fenced code are preserved. No reasoning payloads are rendered.

`client/WorkLog.cs` groups contiguous progress, plans and tools after successful completion, both for live rows and restored turns. Each steering message or warning splits the group so it stays visible in place. Explicit answers remain accessible outside the group. For older turns without a final phase, the last unclassified reply stays visible. Elapsed time comes from the turn's duration when supplied. Collapsed rows retain their IDs for reading position recovery. Expanding an individual group reuses the existing virtualized transcript.

The offline Studio suite exercises these interactions with synthetic events and WPF button clicks in `tests/WorkLogTests.cs`.

The project integration test uses only the disposable loopback environment. A second isolated server moves the synthetic conversation after the two replies and the original client checks that the old destination is rejected. Studio itself never requests a move of an existing conversation.

## Compatibility check

Run the following in PowerShell from a trusted source checkout. The task runs the same executable without a window. Point it at a stable user-controlled path. Register only after explicitly opting in.

```powershell
.\tools\Set-CompatibilityCheck.ps1 -Enable -Program (Resolve-Path .\build\Studio\DeskRewind-Studio.exe).Path
.\tools\Set-CompatibilityCheck.ps1
```

To remove only this account's registered task, run `.\tools\Set-CompatibilityCheck.ps1 -Disable`. The worker accepts `--compat-daily` for a cached run and `--compat-refresh` for a fresh run. It uses a non-shared file handle to serialize checks. The logon trigger waits one minute. A 09:00 local trigger covers continuous sessions. Failed online checks are retryable and the task has a four-minute cap.

The local probe uses the engine resolved by Pipe. It exports the experimental [App Server](https://learn.chatgpt.com/docs/app-server) schema, checks methods, notifications, approval requests, fields and required inputs, then checks initialization, anonymous account state and empty thread and project lists. It also creates two test projects with the same root and verifies thread assignment by ID without requesting a model turn. Preview schemas are advisory. Public comparison uses the stable schema from the [OpenAI release tag](https://github.com/openai/codex/releases/latest). Experimental project selection is checked only locally. The worker cannot certify uninstalled binaries, behavior changes, credentials or browser access. Normal startup only reads the last saved report.

Studio is a standalone WPF executable. The existing 0.1 WinForms utility builds independently. Studio reuses its original pixel art and icon. It has no window picker, global hotkeys, diagnostic log reader or AppSwitcherBar dependency.

## Data path

- ProjectCatalog reads desktop metadata on connection and refresh. Project membership uses server identifiers, explicit desktop assignments, local choices and unique nearest directory roots. The project tree supplements the recent page with indexed lookups by assigned IDs, exact roots and mapped project IDs. An explicit local diagnostic, `build\Studio.Tests.exe --projects-probe`, prints only counts, without resuming threads. Project metadata can vary by desktop release.
- The project tree lists desktop projects first, then other matched projects and directory groups, then individual chats. The composer also offers projects from paginated `project/list` results. Entries without a desktop mapping or a visible chat go under More Codex projects. A unique exact root can group existing chats for display only.
- The draft holds an explicit project selection, independent of its title, text and attachments. It requires a unique desktop-to-server mapping or a distinct server project ID. Studio re-reads desktop metadata and checks the selected directory and name against `project/read` before sending `projectId` to `thread/start`. A folder match alone never sets this field. Existing conversations resume by thread ID without a project or directory override. The client compares the returned thread, project and directory before starting a turn. Pending messages retain their destination. These checks do not lock out other clients.
- OfficeTools assigns a stable portrait while a seat is open. The project strip groups seats before assigning tab shortcuts. Static completion poses are driven by successful completion events. User-selected desk props affect presentation alone.
- The project tree caps each open group at five rows until expanded. Team cleanup affects the local view and skips unfinished work, alerts and drafts.
- When project lookup fails and the server supplies no project ID, each thread gets its own row for default chat folder names or a working directory immediately below a valid yyyy-MM-dd folder. Ordinary workspace grouping is preserved elsewhere. The rule applies on every refresh, including older indexed conversations. It changes neither the working directory nor any stored project assignment.
- Independent drafts use a configurable parent, defaulting to the local DeskRewind Chats folder. Confirmation precedes atomic creation of a unique child directory. Project and explicit workspace choices use existing directories directly. User titles are local aliases.
- Chrome looks up the enabled, bundled Chrome plugin before inserting its mention. It uses [desktop links](https://learn.chatgpt.com/docs/app/commands) for explicit handoff. A visible tool or installed plugin cannot establish an active browser connection by itself. The browser host warning is tied to the owning thread and a specific runtime error in an active tool result. Opening another client always takes an explicit click.
- Workspace opens only the selected drive directory. The folder check runs off the UI thread and confirms the seat again before asking Windows to open the directory. The Dot shortcut opens https://chatgpt.com/dots in the system browser.
- Steer binds extra input to an active turn using `expectedTurnId`. Queue snapshots the next turn payload, waits for a successful completion and removes each head upon acknowledgement. Failed or interrupted work pauses delivery. Paste tracks ownership of temporary screenshots across the draft, queue and active turn. Only explicitly created files are eligible for cleanup.

- `client/Pipe.cs` launches a private official Codex CLI child using stdio, without a listening port. Discovery prefers the current user’s registered OpenAI desktop package, then the matching Windows Store resource folder on PATH, then the local standalone installer. It does not resolve executables from the current work directory. Strict request IDs separate responses from server requests. Background threads read, drain stderr, and serialize outbound writes.
- `client/Model.cs` provides [App Server](https://learn.chatgpt.com/docs/app-server) requests, JSON projection and current-user protected view state. An account summary is read without requesting token refresh. A user-specific view file requires a reported email. The local CLI owns all provider credentials and configuration.
- `client/Library.cs` requests the local index with `useStateDbOnly`, paginates history independently of resume and keeps separate view instances. A slot is keyed by thread ID. Recently used views remain warm up to eight. Six seats are visible. A busy, pending, unsent or selected seat cannot be passively reassigned. An unavailable saved ID is never matched by its title.
- `client/Transcript.cs` virtualizes rows around the viewport. It stores the top item ID plus a logical pixel offset or an explicit follow-end marker. History is fetched in descending pages of five turns, then displayed in chronological order within a page. Startup attempts up to six pages to locate saved positions. Further manual paging can resolve more distant anchors. No script content, HTML, shell commands or remote images execute in the renderer.
- `client/FileReferences.cs` turns file citations and local Markdown links in assistant replies into explicit buttons. A click checks the target with `client/LocalDisk.cs` on a worker thread and invokes the local association for supported types. Other types open the parent folder. Tests intercept the launch request.
- `client/Live.cs` creates or resumes a thread only on a confirmed first send. It does not provide custom system prompts, change configuration or override the user's approval policy. It routes streams by thread and turn, keeps approvals keyed by the request ID and rejects unsupported server requests. Explicit answers are sent to the server without storing them. New requests do not automatically select their thread.
- `client/Models.cs` and `client/Effort.cs` share the same resolution path for the dial and the outgoing turn. An explicit per-conversation, per-model choice takes precedence over supported local settings and the model default. Submitting locks the dial until the server acknowledges the turn. Changes during generation affect subsequent turns. The configured model must be present in the catalog or the user must choose another available model. Studio leaves global settings untouched. The neutral dial shows a 1-based position and one segment per supported choice. Segments, lamp and Send share one color. At ultra and higher levels a non-interactive border and an indicator in the existing status row warn about quota use. The send label only includes a high-effort warning when starting a new turn. Queue labels use the saved request.
- `client/Quota.cs` reads `account/rateLimits/read` for ChatGPT logins. It prefers the Codex bucket, supports the legacy snapshot, displays only supplied windows and converts Unix reset times to local time. Update events schedule a full read to avoid dropping other windows. A failed refresh marks the last snapshot as stale. Disconnecting clears it.
- The office precomputes frozen 66-pixel-high BGR frames for visible seats. A single background-priority dispatcher timer updates busy seats at four frames per second and sleeping seats at one. Requests and completion signs stay still. Minimizing the window, hiding the office or removing all animated seats stops the timer. Window width determines the available wall space. Scaling is uniform, with nearest-neighbor sampling and a separate hit target for each seat.
- `client/Studio.xaml`, `Studio.cs` and `Main.cs` implement the desktop shell and a separate offline preview. A background client cannot reliably know whether a different client is executing in the same thread. Check for active work before continuing. No automatic resume or automatic retry of a turn after a timeout.

## Test levels

```powershell
.\build-studio.ps1 -Test -Preview
node .\tests\LocalLoopback.cjs --run --client (Get-Command codex.exe).Source
node .\tests\LocalLoopback.cjs --run --project-client (Get-Command codex.exe).Source
```

The build needs Windows .NET Framework 4.8. The routine suite uses synthetic data. It checks row geometry over 5,000 items, seat switches, stale events, draft isolation, encrypted preferences and a standalone stdio test child. Timing is local off-screen UI layout only. Each optional loopback command needs Node 20+ and the official CLI. It uses a disposable home, a loopback-only synthetic model and two separate app-server sessions. It checks that a resumed turn sees the first reply and both history pages match. It uses no subscription or live conversation. The project variant creates two projects with the same directory inside the disposable home and checks that only the requested project receives the synthetic conversation.

An additional explicit local diagnostic can be compiled with `-ProbeBuild`. With a specific UUID set in the process environment as `DESKREWIND_TEST_THREAD`, run `build\Studio.Tests.exe --read-probe`. This starts Codex with real local configuration, reads the account type and index and lays out recent history from that one thread in memory. No model turn or transcript file is created. Never include user identifiers or live content in CI or reports.

The official protocol is experimental. The optional `build\Studio.Tests.exe --catalog-probe` diagnostic reads the signed-in model catalog and account rate limits, then checks each effort in an unsent request. It prints usage percentages and reset times. Run it privately. It does not create or read conversations. In-app ChatGPT transcripts, managed desktop-only tools, embedded browsers, cloud environments, full cross-client synchronization and external notification delivery require separate compatibility work.
