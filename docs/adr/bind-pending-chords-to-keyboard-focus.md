---
date: 2026-12-26
status: proposed
---

# Bind each pending chord to the focused control

## Context

A user can move between editors while a chord waits for its second key.
[Windows](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getguithreadinfo) can report invalid focus during a transition.

## Decision

Use local events for practice.
Run a [keyboard hook](https://learn.microsoft.com/windows/win32/winmsg/lowlevelkeyboardproc) on a separate thread only during an explicit session.
Bind each pending press to the selected app, window, focused control, and layout.
Check focus again before sending.
Discard pending output on a change.
Stop on a failed send or missed heartbeat.

## Alternatives

Keeping the current tools avoids migration but gives practice and typing different rules.
[Raw Input](https://learn.microsoft.com/windows/win32/inputdev/about-raw-input) identifies devices but needs another mechanism to suppress keys.

## Consequences

The user may need to repeat a key after switching windows.
[SendInput](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-sendinput) has no destination argument.
Focus can still change after validation.

## Confirmation

Switch fields during a pending chord and verify that only the next press reaches the destination.
Revisit [Text Services Framework](https://learn.microsoft.com/windows/win32/api/msctf/nn-msctf-itfkeyeventsink) if a trial sends a key to the wrong field or leaves a key down.
