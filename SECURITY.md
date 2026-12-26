# Data and security

## Studio 0.6.2

### Optional cloud titles

Studio reads a linked Windows desktop app's most recent cached conversation list locally. It does not request a cloud history export, inspect individual chat responses, use browser cookies or forward your private URLs to a separate service. Cloud titles and IDs are visible in memory. The sidebar, tooltips and screenshots can expose private titles.

Link only with two private chats you own in the same account. Avoid chats in shared projects. A DPAPI-protected `*.dat.cloud` record under `%LOCALAPPDATA%\DeskRewind\Studio` stores scoped fingerprints and a timestamp or an opt-out flag. The latest page must match two distinct originally confirmed IDs. This is a local continuity check. The cache has no reliable account label. Shared chat IDs, stale sessions and an independently signed-in browser can defeat assumptions about ownership. Use separate Windows profiles for separate users. Unlink before switching on shared machines. Missing evidence, unsupported caches and unreadable records hide cloud titles. Use **Cloud → Hide cloud chats and unlink** to remove saved matches.

Selecting a cloud result hands its private `https://chatgpt.com/c/<id>` address to the default browser, which may retain it in history. Check the browser account before continuing. Studio neither sends a message nor grants access through that URL. It cannot verify which account is active in the browser.

### Local Studio data

Skydive activation requires a click. Studio asks the Windows shell to open the registered app without passing prompt text, files, directory paths or credentials. The registration probe does not launch it.

Recent text excerpts, queue entries and unconfirmed delivery IDs stay in memory in Studio. The Codex runtime may retain client message IDs with its own history. Delivery checks use those IDs and never infer receipt from matching text. Save important unsent work before exiting.

The interface preference lives in `%LOCALAPPDATA%\DeskRewind\Studio\ui-language.txt` for the current Windows user. This plain text file contains only `en`, `zh-CN` or `auto`. Changing the interface language runs locally and sends no prompt.

The optional achievement wall stores user-confirmed text, project keys, local paths and thumbnails in a per-account DPAPI-protected `.dat.wall` file. Only selected local images are decoded to create thumbnails. Opening an original file requires a user click and uses the existing local file checks. A day export is a separate, unencrypted HTML document with embedded previews. Original file paths and unrelated days are excluded.

User-entered project notes, next actions, reminder dates and project identifiers are saved separately in the current account's local `.dat.focus` file with Windows DPAPI. Pausing tracking keeps these notes. When the file cannot be read the app blocks updates to protect existing data. Reminders appear inside Studio and never send messages.

Progress stars are thread IDs saved with existing per-account preferences under Windows DPAPI. Step text and last-reply excerpts are held in memory only. The progress index uses local list calls. Opening a history detail reads one turn and does not send a prompt.

The optional compatibility worker runs only on request or via an explicitly registered Windows task under the current interactive account. It reads the [official changelog](https://learn.chatgpt.com/docs/changelog), stable and preview openai/codex releases on api.github.com and versioned JSON schemas on raw.githubusercontent.com over HTTPS. Only fixed public endpoints and validated release tags are used. No account, path, chat or project data is sent to these feeds. No remote code is run. Local CLI probes use a disposable home with an empty account and no real projects. The plain-text report and local cache contain versions, dates and diagnostic labels in `%LOCALAPPDATA%\DeskRewind\Compatibility`. Use a trusted local executable for the scheduled task.

Independent conversations create a directory after confirmation. Its name comes from the local title or a short excerpt of the first prompt. Pick a neutral title before sending sensitive content. The default location is `%LOCALAPPDATA%\DeskRewind\Chats`. Choosing a synced parent may share file names and contents through that provider. Existing directories are never reused for automatic names. The view settings store the default parent and independent thread IDs.

The Chrome menu checks for the bundled plugin. Browser access depends on the official runtime, the active task and browser permissions. Studio checks live browser-tool results for a specific unavailable-host error and shows a local hint. It does not open a site or switch clients in response to an error. An explicit handoff opens a new-chat link with the selected local workspace path, if present, or a link to the existing thread ID through the Windows codex protocol handler. Draft text goes to the system clipboard only with the labeled copy action. Attachments and queued turns stay in Studio.

The project view reads a bounded local Codex desktop state file in memory and retains project names, roots, order and thread mappings. It never edits that file. Explicit project creation of a chat passes the verified server project ID at thread start. Resuming a thread never assigns a project. A mismatch can prevent a pending turn from being sent. The Studio view file also stores local project choices and visual tool preferences. These desktop metadata fields can change between releases. The folder action passes an existing drive directory to Windows only on request. Dot opens a fixed HTTPS address with no local data appended.

The @ menu requests the skill inventory and installed app and plugin snapshots from Codex. File lookup searches names under the current working directory. Inserting a path does not copy the file or request a model turn. A submitted prompt may authorize the agent to use named resources under its normal policy.

Studio checks clipboard content when you press Ctrl + V or Shift + Insert in the composer. Pasted screenshots use temporary PNGs in the Paste directory under the Studio view folder. Removing the attachment, finishing a turn or closing normally releases these temporary files. A crash can leave files behind. Files added through Explorer or the picker stay in place. PNG, JPEG and WebP are sent as local images. For other files, the message contains the full local path. The local agent may read the file under its existing permissions. Queued attachments refer to the file at the time of use. Queues are held in memory. Queued turns can use account credits and execute with the existing local policy while you view other seats.

For a ChatGPT login, Studio requests rate limits through the local app server on connection, on refresh, periodically and after usage updates. The sidebar displays remaining percentages and reset times. The details view may include credit balances. Redact these before sharing screenshots. Studio keeps quota snapshots and dial overrides in memory. The selected model and reasoning effort accompany the next turn and may appear in official Codex history.

Studio launches the official local Codex executable as a child with redirected standard streams. The installed CLI handles credentials, policy, local history and network connections. It may initialize configured integrations at startup. Studio queries the account type and login state, conversation index, effective configuration, skills and MCP status. It requests no token refresh. After selecting a conversation it reads turn pages, including tool details, into process memory. It does not tail desktop logs. Studio does not send telemetry. Codex and its integrations have their own policies.

The local view file under `%LOCALAPPDATA%\DeskRewind\Studio` is protected with Windows DPAPI for the current user. Its filename is derived from the account email when available. It contains thread IDs, seat aliases, colors, office preference, tab order and reading anchors. No saved transcripts, access tokens, passwords or draft text. Other processes operating as your Windows user may still access it. Delete this view file with Studio closed to reset. This does not clear Codex history.

Sending text or a chosen local image invokes the configured Codex agent. It may execute commands and make file or network changes according to your local policy. Studio asks before the first send per seat. It does not implement an independent sandbox. Use trusted folders. The user can accept a one-time warning for stale or concurrent history. Clients cannot reliably detect cross-process writes. Concurrent turns may duplicate work or overwrite changes. Approval prompts are scoped to the thread and request. Unsupported server requests are declined or rejected. Some desktop capabilities are unavailable. Do not include private identifiers, messages or logs when reporting bugs.

Local PNG and JPEG previews require a click, with path and size restrictions. The transcript does no file lookup on render. File buttons show the actual file name. An explicit click opens an allowlisted local document with its Windows default application, or its parent directory for other file types. Check the full path on hover and open only files you trust. The launcher validates fixed local drives and rejects reparse points, network locations and alternate streams. It passes no command line arguments. The release is unsigned. Preview images use fictional data.

## Original window strip 0.1

DeskRewind runs as the current Windows user. It does not install a service, launch at login, contact a server, inspect the clipboard, read agent configuration or record keystrokes. Shortcuts use RegisterHotKey and are released on exit. Disable the shortcut option in the menu if a combination conflicts with another application.

The window picker enumerates visible top-level windows on your desktop. It reads captions and process names to help you choose. Live references (handle, process ID, creation time, class, thread and caption) stay in memory. A click or a registered shortcut can raise a chosen window. Applying a pair also moves and resizes its two members. A title that changes inside the same window does not invalidate the binding.

Settings are plain XML at `%LOCALAPPDATA%\DeskRewind\workspace.xml`. This includes user-entered labels, role labels, colors, bookmarks, pairs, strip location and preferences. Do not put secrets in aliases or notes. Notes can appear on hover. Close the application before removing this file to reset the workspace. No account or chat history is deleted.

## Optional conversation alerts

Saving a conversation link enables a read-only tail of `codex-desktop-*.log` under the current UTC and local date folders of `%LOCALAPPDATA%\Packages\OpenAI.Codex_2p2nqsd0c76g0\LocalCache\Local\Codex\Logs`. Initial files start at the end. New bytes may include unrelated sensitive diagnostics. The parser extracts timestamps, conversation IDs and event kinds from selected notification records. Short-lived deduplication includes IDs for unbound events. No logs, IDs or notices are written to the workspace or sent anywhere. Only a manually linked slot can show an alert. Banners may be visible during screen sharing.

The link field accepts a UUID or a Codex thread URI. The program never opens it. DeskRewind cannot verify which conversation is currently displayed inside the chosen window. Rebind when you navigate manually. Clear the link and save, disable all alerts from the menu, or quit to stop monitoring. There is no system notification listener or change to protocol handlers. A local process capable of writing these files could create misleading reminders. Treat them as prompts to check the original window.

## Development and reporting

The build and test tools use local compiler output and temporary fixtures. The optional foreground probe changes focus briefly and is excluded from routine checks. Release executables are currently unsigned. Build from reviewed source if binary provenance is uncertain.

For a possible security issue, use the repository's private reporting channel if available. Otherwise request a private contact from the maintainer without sharing sensitive details. Avoid real window titles, chat logs, personal paths and credentials in public reports.
