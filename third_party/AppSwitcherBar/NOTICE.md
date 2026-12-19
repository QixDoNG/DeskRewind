# AppSwitcherBar

DeskRewind adapts the activation sequence in Radek Adamec's [AppSwitcherBar](https://github.com/adamecr/AppSwitcherBar), version 2.1.0, commit [1a2a9a234cdef75d59630f5f25a999073da16e7a](https://github.com/adamecr/AppSwitcherBar/commit/1a2a9a234cdef75d59630f5f25a999073da16e7a).

Copyright (c) 2022 Radek Adamec. Distributed under the MIT License. The adjoining [LICENSE](LICENSE) is a byte-for-byte copy of the [upstream license](https://github.com/adamecr/AppSwitcherBar/blob/1a2a9a234cdef75d59630f5f25a999073da16e7a/LICENSE), Git blob `39c52d381899e1be52af2eac16a1624f4db3da72`. Keep this notice and the license with source and binary distributions.

## Scope of adaptation

The upstream [WndAndApp.ActivateWindow method](https://github.com/adamecr/AppSwitcherBar/blob/1a2a9a234cdef75d59630f5f25a999073da16e7a/net.adamec.ui.AppSwitcherBar/Win32/Services/WndAndApp.cs#L341-L369) supplies the sequence used in `WindowBridge.Activate` in `src/WindowBridge.cs`. It checks the minimized style, shows the target without moving or resizing it, restores a minimized window, and requests foreground activation.

DeskRewind uses local .NET Framework 4.8 P/Invoke declarations, checks the target before switching and skips hidden or unresponsive windows. It preserves the Z order during preparation, restores the target if necessary, and makes at most one foreground request per user action. Windows may deny focus. The application does not retry or emulate keyboard input.

DeskRewind implements its own desktop enumeration, process identity checks and two-window placement. It does not distribute the upstream executable.
