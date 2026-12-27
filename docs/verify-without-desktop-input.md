# Verify without desktop input

Run `mise x -- just verify` on Windows x64.
The command restores locked dependencies with [NuGet auditing](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages) for direct and transitive packages.
Build warnings fail the check.
The command builds the app and test tools, runs the background tests, [checks source formatting](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-format), and [scans files for secrets](https://github.com/gitleaks/gitleaks/blob/v8.30.1/README.md).

The default build excludes tests that reserve a global shortcut.
The test runner also excludes the `InteractiveDesktop` category.
Tests use synthetic event sequences and an in-memory input destination.
The Windows packet tests inspect the data before the transport layer.
No desktop session, keyboard hook, or IME is necessary for the default checks.

The [issue form check](../tools/Check-IssueForms.ps1) reads both [GitHub forms](https://docs.github.com/en/communities/using-templates-to-encourage-useful-issues-and-pull-requests/syntax-for-githubs-form-schema) with [yq](https://mikefarah.gitbook.io/yq/usage/convert).
It checks for [visible labels](https://www.w3.org/WAI/tutorials/forms/labels/), required fields, and a link to private reporting before the first field.
It also rejects invalid copies in memory without opening an issue.

## Read the results

The timing tests cover 0, 59, 60, and 61 ms between events.
For each interval, the test enumerates all six-event sequences of presses and releases on **K**, **A**, and **Q**.
It releases any remaining keys and checks that each physical press contributes to exactly one output.
Repeats count as part of the original press.

The latency test measures 10,000 immediate decisions per run with [high-resolution timestamps](https://learn.microsoft.com/en-us/windows/win32/sysinfo/acquiring-high-resolution-time-stamps).
A second run starts a separate worker with a bounded number of decisions.
At least 99% of decisions must take less than 1 ms.
The measurement excludes the chord window, Windows delivery, and rendering.

## Compare decisions with independent models

The [input model](../tests/KeyLayout.Tests/InputModelTests.cs) uses a small layout with single keys, a chord, a Shift override, and ordered sequences.
It checks all 1,048,576 traces of five events from a set of 16 with a 2 ms chord window.
At each step, it compares the output, event handling, decision reason, pending state, and sequence position.
A second check reaches 1,176 model states by tracking held keys and the time left to complete a chord.
Of those states, 576 have a pending chord and 384 have a sequence prefix.
The other 216 have neither.
The test applies 28 events to each state, for 32,928 transitions.
It replays one path to each state, checks the next decision, releases all keys, and interrupts any remaining sequence.

Longer tests generate 128 events per seed for seeds 0 through 511 and windows of 1, 60, and 500 ms.
A failure reports the case and the event prefix that reproduced it.

The [trial model](../tests/KeyLayout.Tests/TrialModelTests.cs) explores 22 reachable states with two profiles and 16 commands.
Each path ends with a restore to check the saved profile.
Separate checks cover every trial duration from 60 through 600 seconds and the 3,000 ms heartbeat deadline.
The models establish agreement within their stated bounds.
The [input decision record](adr/check-input-decisions-without-affecting-the-desktop.md) explains the limits.

The [packet tests](../tests/KeyLayout.Tests/WindowsTests.cs) use a simulated [character lookup](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-vkkeyscanexw) and transport.
They try every possible return count for four batches, including a full 64-packet batch.
An odd partial count requires one release for the outstanding key.
The tests reject a second attempt to send the text.

The [dispatcher tests](../tests/KeyLayout.Dispatch.Tests/DispatchTests.cs) compile the worker and focus checks with an in-memory message queue.
The [isolation decision](adr/isolate-dispatch-tests-from-system-input.md) explains how the test assembly replaces native calls.
The tests reject a reference to the Windows integration assembly or a native import.
They check concurrent requests, failure during startup or cleanup, focus changes, suspension, and shutdown.
An older heartbeat must never replace a newer reading.
A delayed heartbeat must leave an interrupted session stopped.
The worker discards earlier requests on suspension or an [emergency shortcut](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-hotkey).
A manual stop blocks input even if [posting the message](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-postthreadmessagew) fails.
Starting or ending a trial clears pending keystrokes even when the profile stays the same.
Windows callback timing and IME behavior still require an isolated desktop test.

## Check the catalog

The catalog tests compare names, geometry, binding tables, and representative key rows.
They check every built-in keyboard for duplicate input codes, invalid dimensions, and overlapping rotated keycaps.
They export and import each diagram and exercise edits on copies.
The tests also check navigation across staggered rows, split halves, and thumb clusters.
The [layout decision](adr/separate-key-positions-from-text-output.md) describes the relationship between positions and text.

For each layout, the tests find a diagram with every required key.
The tests compare the filter results with individual assignments for every keyboard and character layout.
They replay each assignment in practice and compare the result with a synthetic trial destination.
The [delivery test](../tests/KeyLayout.Dispatch.Tests/CatalogDeliveryTests.cs) also runs each binding on every diagram with all the required positions.
It checks the text before encoding and requires exactly one batch with a matching release for each press.
The test uses an in-memory mapping for digits and punctuation based on [Windows virtual-key codes](https://learn.microsoft.com/en-us/windows/win32/inputdev/virtual-key-codes).
The diagram tests check that each explicit gesture has a visible layer.
Comparison tests count changes for the three Minimak variants.
The Japanese catalog tests look for all 46 basic hiragana in each entry.
Tests for firmware layouts reject mismatched keymaps and duplicate matrix positions.
Rejecting examples include duplicate JSON properties, malformed text, unsupported commands, and invalid sequence prefixes.
The [catalog notes](catalog-sources.md) identify approximations and unsupported features.

The [geometry tests](../tests/KeyLayout.Tests/GeometryTests.cs) compare rotated keycaps with polygon clipping for seeds 0 through 2,047.
Mirroring both keys, rotating them together, or reversing their order must preserve the overlap decision.
The [file tests](../tests/KeyLayout.Tests/FilePropertyTests.cs) damage seven sample documents using seeds 0 through 511.
Each reader must report an input error or produce data that passes the applicable round trip.
The [editor tests](../tests/KeyLayout.Tests/EditingPropertyTests.cs) compare 320 operations per seed with a separate history for seeds 0 through 23.

## Check whether tests detect changes

Run `mise x -- just mutate-input` on demand from the repository root.
The command copies the working files into a separate directory under `artifacts/mutations`.
It restores the [pinned tool](../.config/dotnet-tools.json) and runs [Stryker](https://stryker-mutator.io/docs/stryker-net/configuration/) with the standard mutation level, one worker, and the Release configuration.
The [scope](../tools/KeyLayout.Mutations/MutationPlan.cs) covers input decisions, routing, trial recovery, practice, and packet generation.
The default tests check the scope when source files change.

The runner applies each excluded change to the copy and runs the tests with that change alone.
The runner distinguishes a compiler or analyzer rejection from a test failure.
A surviving change, missing coverage, a timeout, or an unreadable report fails the command.
Inspect the native reports in the directory printed at startup.
The catalog and editors use generated inputs and round trips.
The desktop integrations and probes stay outside mutation testing to prevent interaction with the active session.

## Check the interface

The practice area follows Windows [keyboard navigation](https://learn.microsoft.com/en-us/windows/apps/develop/input/keyboard-interactions) for leaving a control with **Tab**.
[Text boxes](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/text-box) accept a lookup or assignment.
A [single-selection list](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/listview-and-gridview) shows search results.
[Combo boxes](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/combo-box) select categories and layers.
[Dialogs](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/dialogs-and-flyouts/dialogs) default to cancellation.
A [canvas](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.canvas) positions the keycaps.
The [responsive layout](https://learn.microsoft.com/en-us/windows/apps/design/layout/screen-sizes-and-breakpoints-for-responsive-design) moves the sidebar below wide keyboards.
[Number boxes](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/number-box) expose the timing and geometry settings.
A [toggle button](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/buttons) switches the preview to a comparison.
[Theme resources](https://learn.microsoft.com/en-us/windows/apps/develop/platform/xaml/xaml-styles#lightweight-styling) distinguish checked buttons and selected rows in both light and dark mode.
Thick borders and labels distinguish changes without relying on color.
The [stop button](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/buttons) remains available during an active trial.
The [request tests](../tests/KeyLayout.Dispatch.Tests/TrialRequestTests.cs) check when the app can [enable the controls](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.control.isenabled) again.
They complete a trial request and a stop in both orders and check recovery after a rejected request.
The source checks cover control names, automation identifiers, and [text wrapping](https://learn.microsoft.com/en-us/windows/apps/develop/input/text-scaling).
The app uses black and white by design and follows [system colors](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/high-contrast-themes) in contrast themes.

## Keep desktop trials separate

Reserve an isolated Windows test session for [accessibility testing](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/accessibility-testing), simulated typing, and IME tests.
The desktop script requires `-Interactive`.
The probe requires `--interactive`.
The shortcut tests require a build with `EnableDesktopTests=true`.
Keep all three options out of default checks and continuous integration.
Follow the [desktop test guide](verify-desktop-input.md) to check the packaged app, native dialogs, and Microsoft IME.

The IME probe uses a temporary text field.
Physical switches and input in other applications need separate tests.
Before distribution, test `JIS`, `ANSI`, `ISO`, `ABNT2`, and programmable keyboards and use disposable documents in Notepad, Microsoft Edge, and Visual Studio Code.
Check composition, cancellation, focus changes, emergency stop, and recovery after sleep.
Stop a trial immediately if a key reaches the wrong field, stays down, or continues to change after a stop.
See the [focus decision](adr/bind-pending-chords-to-keyboard-focus.md) and the [practice guide](using-key-layout-studio.md).
