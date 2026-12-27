---
date: 2026-12-27
status: proposed
---

# Isolate dispatch tests from system input

## Context

The worker owns the shortcut, timer, and hooks used during a trial.
Trial tests alone miss leaks after partial setup.
A [Windows hook](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc) can intercept input on the active desktop.

## Decision

Compile the dispatcher, focus checks, message types, and packet encoder into a separate test assembly.
Link the production source.
Replace the Windows imports, process lookup, clock, and output transport with in-memory implementations.
Keep tests of the real structure sizes in the [Windows contract tests](../../tests/KeyLayout.Tests/DesktopTests.cs).

## Alternatives

A second implementation of the worker could miss a production regression.
Injecting a wrapper for every native function would change the runtime path and still require a simulated event queue.

## Consequences

The tests exercise transitions and cleanup on a worker thread.
Windows scheduling, native return values, and behavior in a target app still require an isolated desktop test.

## Confirmation

Simulate setup failures, focus changes, stale activity, and shutdown.
Check that [message retrieval errors](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getmessagew) stop the worker and release resources.
Reject a test build that imports a native function or references the Windows integration assembly.
