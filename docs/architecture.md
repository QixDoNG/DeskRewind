# How DeskRewind returns to a window

DeskRewind is a Windows Forms process with a single UI thread. It has no server, browser wrapper, API session, task scheduler or privileged service. The labels Chat, Codex, Preview and Other are assigned by the user. Opening a slot requests an existing native window.

## From a seat to a window

1. `DeskBar` handles a slot click or a registered hotkey. The bind shortcut captures the foreground window before opening the editor.
2. `Workspace` owns the ordered seats and saved pairs. Each seat has one optional live `WindowRef`. The editor rejects attempts to bind one handle twice. Pairs follow seats when reordered.
3. `WindowBridge` checks the handle, process ID, process creation time, owning thread and window class. A confirmed identity change retires a reference. A hidden or cloaked window can keep its seat but cannot be activated while unavailable. Windows could reuse the same handle within one process, class and thread between checks. This is a best-effort identity check.
4. Activation restores a minimized target as needed and makes at most one explicit foreground request. Windows can decline. No retry, synthetic input, title matching or URI fallback is used. Pairing first adjusts both rectangles without activation. After requesting the right window, a delayed check can place the left window just below it only if the right window still owns the foreground.
5. `LocalStore` writes XML via a temporary file. It saves aliases, role labels, color indices, pairs, user-entered notes and UI preferences. Handles, captions, events and thread IDs stay in memory.

## Clicking an alert

The default strip has no log reader. The user copies a [Codex thread link](https://learn.chatgpt.com/docs/app/commands#deep-links) and explicitly associates its UUID with one seat. The value is parsed locally. The application never executes the link or changes the operating system's protocol handlers.

`NoticeFeed` starts at the end of the present log files. It polls on a worker every 1.5 seconds while at least one link exists. It bounds reads to the latest 128 KiB per file per poll, ignores oversized lines, handles rotation and deduplicates events briefly. It accepts only the recognized desktop notification marker, UTC timestamps, UUIDs and the question and turn-complete event types. This diagnostic format is unofficial. Missing logs, file rotation, clock differences, duplicate suppression or heavy bursts can drop events. See [data handling](../SECURITY.md).

The UI dispatcher rejects stale readers and events predating the link. An `AlertTicket` holds the seat object, its exact window reference and the thread ID. A newer ticket supersedes the old one. The strip marks its seat and can display one temporary, non-activating banner. The click handler revalidates all three references and the current ticket before raising the window. It never asks a client to display a thread. The app cannot see navigation within a target window. A user who changes that window's conversation must update the link.

## Independent views and future reading position

`Ribbon` maps each color label and optional pixel seat to the same slot. `StudioArt` draws the room, characters and icon procedurally. Lit seats indicate bindings. A process being open by itself cannot establish agent activity.

The current bookmark is a short, manual note. A future renderer could persist a message identifier, view offset and an explicit follow-latest setting per thread. Its own view would restore the anchor after image layout settles. That would require a supported conversation data source and a new consent boundary. This version cannot prevent official reloads, restore the official scroll position or redirect official notifications.
