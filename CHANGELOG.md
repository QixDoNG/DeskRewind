# Changelog

## 0.6.2 · 2026-12-27 · Public preview

This release brings the local builds below to GitHub for the first time.

- Find local and linked cloud conversations together under Projects and Recent. Colored bars mark local desks. Blue clouds open the original ChatGPT page without replacing a desk.
- Refresh the current account’s local index without reloading drafts or transcripts. Keep the latest cached cloud page separate and show its age.
- Hide cloud titles when account or original ID checks fail. Add local linking, unlinking, bilingual guidance, offline regression tests and a bundled MIT-licensed Brotli decoder.

### 0.6.1 · Included in 0.6.2

- Restore recent reading positions with text excerpts, on-demand images and expandable work logs. Manual scrolling takes priority over automatic recovery.
- Put Skydive beside Dot and collapse all project groups without losing track of pending requests.
- Match unconfirmed messages by client ID and pause delivery when the destination, permissions, model or effort need review. Edit a paused message without overwriting another draft.
- Show live tool progress and distinguish automatic reviews, requests, waits, failures and completed turns in the office. Show existing goals on demand without changing project notes.
- Refresh the model catalog after change notifications, distinguish browser host availability from plugin discovery and check isolated project handoff. CLI previews have an advisory role only.

### 0.5.3 · Included in 0.6.2

- Choose a Codex project above the message box, or switch back to **No project** before the first send. Changing projects keeps the title, text and attachments in place.
- Keep projects and folder groups above individual chats. Open **More Codex projects** to find projects that have no visible conversations. Existing chats keep their original assignments.

### 0.5.2 · Included in 0.6.2

- Drop files into a chat, paste a selection from File Explorer or choose **+ Files**. Mix documents, images and clipboard screenshots in one draft.
- Inspect each path on hover, remove one attachment at a time and keep each tab’s selection separate. Queued messages pause if a file is missing.

### 0.5.1 · Included in 0.6.2

- Keep Codex release news in the compatibility report. A newer CLI or a change in the desktop version no longer triggers a sidebar warning on its own.
- Show green for passing checks, amber for published API differences and red for local failures. Pending and incomplete checks stay gray.

## 0.5.0 · 2026-12-20 · Public preview

- Switch between English and Simplified Chinese from the top left. Studio follows the Windows display language until you choose a preference.
- Change languages while a task runs. Your reading position, draft, selection, queue, model and effort stay with the tab.
- In English, Send becomes Steer during a task. Queue saves a follow-up for the next turn.
- Render both language previews offline and verify them again after unpacking the portable ZIP.

## 0.4.14 · 2026-12-20 · Public preview

- Demonstrate returning to a loaded chat, reading position and draft with a scripted offline GIF. Use a fictional model label in examples.
- Package Studio separately for Windows with a bilingual first-run guide, license, data notes and SHA-256 checksum.
- Add bilingual reporting paths for switching issues, compatibility, feature ideas and original pixel-office contributions.

## 0.4.13 · 2026-12-20

- Show existing Codex projects by default, prioritize selected projects and support reversible removal from the overview.
- Record user-confirmed achievements with optional local artwork and durable thumbnails. Choose a daily cover and export the selected day as a standalone HTML journal.
- Preserve existing progress notes, dates, paused projects and conversation stars.

## 0.4.12 · 2026-12-20

- Start with an empty focus list. Users pick their own projects, record progress and a next action, and choose optional in-app reminder dates.
- Mark due projects in the sidebar. Snooze for a day, pause and resume without losing notes. Keep conversation status and stars in a separate view.
- Save project notes locally per account, independently of Codex project data and conversation activity.

## 0.4.11 · 2026-12-20

- Open the project progress list below New chat or with Ctrl + G. Use Esc to return to the same workspace.
- Filter by active work, pending attention, drafts or local stars. Open the matching conversation from its title.
- Show reported steps and a recent reply excerpt. Read older turns on demand. Add offline UI regression tests and a fictional preview.

## 0.4.10 · 2026-12-20

- Identify each affected seat by number, color, project and conversation in the exit dialog. Show tasks, requests, queues, drafts and images together without revealing their contents.
- Select a row to cancel closing and return to that conversation. The list updates while open. An idle workspace still closes directly.
- Coalesce duplicate workspace-folder requests during the same input dispatch even when the directory check returns immediately.

## 0.4.9 · 2026-12-19

- Show live progress in compact rows. Collapse the work on successful completion, keeping the answer, steering messages and actionable warnings visible. Apply the same grouping to paginated history.
- Filter browser control lines from assistant output, including streamed fragments. Preserve user text, code samples and file controls.
- Keep folded steps out of the WPF visual tree. Restore old reading positions inside a folded group to its disclosure.

## 0.4.8 · 2026-12-19

- Add an optional per-user compatibility check at Windows sign-in and a daily catch-up. Show local engine checks, OpenAI release news and public protocol differences separately in the sidebar. No automatic installation or model requests.
- Leave a small margin around a conversation revealed from an office strip at fractional display scaling.

## 0.4.7 · 2026-12-19

- Verify desktop and server project identities before starting a conversation from a project. Keep inferred directory groups local and preserve thread IDs and existing project assignments on resume.
- Hold queued messages after a project or working directory change. Show local grouping hints and pass the selected workspace to official new-chat links.
- Add an isolated two-project test with a shared directory, a server restart, scoped history and synthetic replies.

## 0.4.6 · 2026-12-19

- Show unassigned conversations under dated workspace folders directly by title, even if the folder name comes from a topic or abbreviation. Keep original paths, explicit project membership and team grouping for recognized roots.

## 0.4.5 · 2026-12-19

- Open supported local documents from reply citations and Markdown links, including restored history. Show the actual file name, with folder and copy-path actions on right-click.
- Match Send to the selected effort across conversations and models. Ultra and higher settings add a colored composer outline and a persistent quota reminder without additional prompts or delay. Queue stays pale.

## 0.4.4 · 2026-12-19

- Show older conversations with unassigned default folders such as `new-chat` and `new-chat-2` directly by title in Projects. Conversations sharing a default folder keep separate seats.
- Keep project assignments, project roots, working directories and the five-row project preview. An independent seat's strip now shows its title and locates its row in Projects.

## 0.4.3 · 2026-12-19

- Use a graphite dial and muted colors on the scale and indicator light. Keep the panel gray and the Send button blue across all levels.
- Keep the selected number and high-effort Send labels visible. Use the same muted colors in the menu and queue.

## 0.4.2 · 2026-12-19

- Color the dial cap, label and lit segments by effort. Display the selected position inside the dial.
- Highlight ultra and persistent on the panel and the idle Send button. Show each queued message's saved setting.
- Recognize a missing browser access host in live tool results. Point to the official handoff without opening it automatically.

## 0.4.1 · 2026-12-19

- Start a draft immediately. Pick a default parent or an existing folder and optionally name the conversation.
- Show five conversations per expanded project. Clear idle seats from a team's context menu without changing project history.
- Animate working and sleeping pixel characters, raise a help sign for requests and pause playback while minimized or collapsed.
- Restyle the effort dial and light an amber or orange indicator for ultra and higher settings.
- Add an explicit Chrome plugin mention and an opt-in link to continue in the official desktop client.

## 0.4.0 · 2026-12-19

- Use @ to reference workspace paths, skills, installed apps and plugins.
- Open the selected working folder, launch Dot and paste screenshots or single local image files.
- Browse projects and seat teammates together on a 90s desktop. Choose visual desk tools and see a completion pose.
- Separate sending, queueing and stopping. Steer a running turn directly, or queue follow-ups per seat. Review potential concurrent writes before continuing.
- Reuse controls on cached seat switches and keep original portraits through regrouping.

## 0.3.0 · 2026-12-19

- Set reasoning effort per conversation and model using a dial, a menu or the keyboard. Changes during generation apply on the next send.
- See remaining account usage, local reset times and a refresh timestamp in the sidebar. Inspect additional limits and credits when provided.
- Give each office a separate clickable room, preserve sprite proportions and highlight the current seat below its matching tab.
- Explain how to switch versions if an older instance is running.

## 0.2.1 · 2026-12-19

- Discover the registered Windows desktop Codex engine even when launched by Explorer. Keep the standalone installer as fallback.
- Show the engine source, page through the model catalog and display the configured model when available. Restore its supported reasoning effort after a per-seat change. No writes to Codex configuration.

## 0.2.0 · 2026-12-19

Studio is a separate Windows WPF client for the Codex app server. The original 0.1 strip remains available.

- Recent local conversations, search, history paging and six automatic seats with aliases, colors and an optional pixel office.
- Session drafts, encrypted user-specific reading positions and virtualized transcripts.
- Start or resume on explicit send, image attachment, streamed output, interruption, in-app approval and input requests.
- Synthetic UI tests, a private child-process transport fixture and optional two-process loopback integration with the installed Codex executable.

This preview has a Chinese UI. Ordinary ChatGPT conversation history, external desktop notifications and some host-specific tools remain outside the client.

## 0.1.0 · 2026-12-19

Initial Windows preview.

- One to nine slots, local names, color labels, window identity checks and keyboard switching.
- Saved two-window layouts for simultaneous Chat, Codex and preview work.
- Optional session-only conversation links, question and completion alerts, with click-to-return and no URI launch. Original desktop notifications are unchanged.
- Optional original pixel office, tray recovery, reorder controls, English and Simplified Chinese.
- Manual reading notes, local-only workspace XML and an opt-in test suite.

Known limits include re-binding after restart, Windows foreground restrictions and no control of the official application's scroll position.
