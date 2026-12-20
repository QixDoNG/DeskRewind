# Checking a Windows build

Run PowerShell from the repository root. No package restore is needed.

## Studio / 工作台

LanguageTests checks Windows defaults, preference persistence in a temporary file, a live change in both directions, reading anchors, draft selection, pending requests, queue identity, model effort and English captions. Use --render-demo or --render-demo-en with a new PNG path to render the app with fictional data. The test runner also accepts --render-progress-en, --render-wall-en and --render-exit-en with a new PNG path.

Run this suite first for changes to the current client. Use a Windows checkout with .NET Framework 4.8. The tests use fictional projects and do not open a real Codex account.

```powershell
.\build-studio.ps1 -Test -Preview
.\tools\Package-Studio.ps1 -UseBuilt
```

The package step takes only the Studio executable and seven allowlisted documents including the acknowledgments, checks contents after extraction, and compares hidden Chinese and English offline renders with the local build. If the first PNGs differ, it renders the original and extracted programs again with the same working directory, requiring matching dimensions and every decoded pixel to agree. It leaves a Windows ZIP and checksum in `release/`. To keep an earlier build, give the next run a fresh `-OutputDirectory`. Without `-UseBuilt` it compiles and tests first. This checks startup in demo mode, not sign-in on another PC.

The routine suite checks message routing, history anchors, drafts, local file controls, switching, queueing, project identity, manual progress, gallery entries and other UI state. Its local timing covers cached synthetic views and layout. Timing varies by machine. It excludes history fetches, model responses and visible input latency. See [test levels](../docs/studio.md#test-levels) for optional isolated client tests.

## Switching demo / 切换演示

The demo invokes the real tab buttons in a disconnected WPF visual tree. It checks that the active conversation, draft and reading anchor are restored. The frames are scripted for readability. The app and tests do not require FFmpeg. Only encoding the GIF needs a separate FFmpeg installation.

```powershell
$frames = Join-Path (Resolve-Path build) ('switch-' + [guid]::NewGuid().ToString('N'))
.\build\Studio.Tests.exe --render-switch $frames
ffmpeg -nostdin -n -framerate 4 -i "$frames/%02d.png" -filter_complex "crop=936:776:264:0,split[a][b];[a]palettegen=stats_mode=full[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle" -loop 0 "$frames/switch.gif"
```

The switch sequence is 1 → 3 → 4 → 1. Only the workspace is shown in [the README GIF](../docs/switch.gif). For static examples use `--render-progress`, `--render-wall` or `--render-exit` with a new output PNG path.

## Legacy window strip / 旧版窗口条

```powershell
.\build.ps1 -Test -Preview
.\tests\Run-ForegroundProbe.ps1 -CompileOnly
```

The suite exercises workspace invariants, ordering, XML round trips, stale alert rejection, click targets, rendering and editors. The feed tests create synthetic date folders and append split, duplicate, unrelated and rotated log records. The preview is the actual strip drawn off-screen with fictional seat data. This path does not test OS-wide shortcut registration, real notifications, visible focus or client rendering latency.

### Native window fixtures

```powershell
.\tests\Run-WindowTests.ps1
```

This integration test needs permission to create a private non-input Windows desktop. Test windows belong to temporary fixture processes on that desktop. The harness verifies matching titles, stale identities, minimized restore, a synthetic hotkey message, the editor and native window rectangles. It also binds a fictional thread, appends a synthetic question record, checks that neither target restores automatically and invokes the banner button. Only the linked window should restore. It never switches the human user's desktop or registers global shortcuts. A locked-down runner can deny desktop creation.

A position or restore check is independent of foreground ownership. The harness reports foreground counts separately. Zero is expected on many non-input desktops. Timing measures local calls or geometry only.

### Optional manual verification

On a test computer, open two disposable windows with identical captions. Bind each via the upper number row. Confirm switching by clicking each label once and checking the actual foreground. Repeat with a minimized target. Add a pair and check both rectangles. Try removing and rebinding a seat with an alert outstanding. The old alert must not navigate any window.

For a real notification check, use disposable Codex conversations in separate windows. Bind the link in B, work in A, and wait for an actual question in B. Confirm that A stays unchanged and a **DeskRewind** click returns to B. Repeat after closing B. Avoid sharing private links or logs in reports.

The separate foreground probe is off by default. Running it with `-UserExplicitlyApproved` briefly takes foreground focus on a consenting user's interactive desktop. Do this only with fresh, explicit consent on an idle test machine. It is excluded from CI. Interruption or focus refusal must be reported separately from successful checks.
