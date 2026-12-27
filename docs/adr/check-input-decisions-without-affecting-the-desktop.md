---
date: 2026-12-27
status: proposed
---

# Check input decisions without affecting the desktop

## Context

Practice and trials share the same engine.
Matching output alone can miss an error in both paths.
[Windows input](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) affects the active desktop.

## Decision

Compare the production engine with an independent state machine under bounded event traces.
Check full decisions, outstanding keys, and cancellation.
Use reproducible generated inputs for longer histories and file boundaries.
Keep the fast checks in the [test project](../../tests/KeyLayout.Tests/KeyLayout.Tests.csproj).
Run [mutation tests](https://stryker-mutator.io/docs/stryker-net/configuration/) on demand in isolation.

## Alternatives

Counting presses detects loss and duplication but misses wrong characters and timing.
A proof in another language would also need a correspondence check with the C# implementation.

## Consequences

Failure reports identify a reproducible input.
The model covers its specified alphabet and bounds.
Packet tests leave focus races and actual input method behavior to interactive validation.

## Confirmation

Check each decision and replay failures as regressions.
Verify that changes to timing, destination checks, and trial recovery cause test failures.
Revisit the event alphabet when the supported gestures change.
