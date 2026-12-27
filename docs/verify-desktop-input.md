# Verify keyboard input on Windows

Use an unlocked Windows x64 test desktop with default Studio settings.
Close other copies of Studio and keep personal documents out of the session.
The checks use the real desktop and can move focus.
Run the [background checks](verify-without-desktop-input.md) first.

## Check the packaged app

Run the commands in [PowerShell 7](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_character_encoding) from the repository root with the [Windows App Development CLI](https://learn.microsoft.com/en-us/windows/apps/dev-tools/winapp-cli/) on the path.
Start a fresh instance for each run and close it afterward.

```powershell
$studio = mise x -- winapp run src/KeyLayoutStudio --arch x64 -c Release --detach --json | ConvertFrom-Json
if ($LASTEXITCODE -or !$studio.ProcessId) { throw "Studio did not start." }
$folder = Join-Path "artifacts/screens" ([guid]::NewGuid().ToString("N"))
./tools/Check-Desktop.ps1 -AppPid $studio.ProcessId -Interactive -Screenshots $folder
```

The [desktop script](../tools/Check-Desktop.ps1) checks the practice example, lookup, editing, undo and redo, trial duration, keyboard geometry, and layout comparisons in both themes.
Inspect the screenshots for cut-off text, selection markers, and changes in contrast.
The [accessibility scan](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/accessibility-testing) checks each captured view.
The script also checks that the [UI Automation tree](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/basic-accessibility-information#influencing-the-ui-automation-tree-views) exposes one named element for each key.
Editable keys remain buttons.

Append `-FilePickers` to the script command to test the native file dialogs.
The script creates fixtures in the output folder.
It opens incomplete JSON and then imports a two-key layout and keymap for [Quantum Mechanical Keyboard (QMK) Firmware](https://docs.qmk.fm/).
After reopening the practice layout, the script exports the draft and checks all 149 bindings.
Only the draft name may change.
Check that the editor shows only **A** and **B** and that the [notification](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/infobar#updating-the-infobar) describes the open draft.
Canceling a search must keep the draft selected when the catalog reopens.
A delayed [text change](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.textbox.textchanging#remarks) must preserve the current selection.

Use `-Compact` in a separate run at 100% display scaling.
The script creates a three-row draft, [resizes the window](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.transformpattern.resize) to 510 by 740 pixels, scrolls the Corne preview, and restores the original size.
The scan waits for the scroll position to settle at the edge.
All 42 keys must remain in the tree.
The [WinUI implementation](https://github.com/microsoft/microsoft-ui-xaml/blob/8463f45162149de0ec3ad7df752596893fe3e13e/dxaml/xcp/core/core/elements/FrameworkElementAutomationPeer.cpp#L175-L198) can report a key with zero height as visible.
The [automation peer](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/custom-automation-peers) reports a static key as [offscreen](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-automation-element-propids#UIA_IsOffscreenPropertyId) when clipping leaves less than one pixel on either axis.

## Check typing and recovery

Use a fresh instance for the practice probe.
After starting the command block, select the practice area within five seconds.
The probe checks separate presses with virtual keys and scan codes, then overlaps **K** and **A** in both orders.
Expect `いの` for separate presses and `ほ` for each chord.

```powershell
$probe = "./tools/KeyLayout.Probe/bin/Release/net10.0-windows/KeyLayout.Probe.exe"
Start-Sleep -Seconds 5
& $probe --interactive keys $studio.ProcessId
```

Close Studio before running `& $probe --interactive ime`.
Use Microsoft IME for Japanese with romaji input and focus the temporary test field within 30 seconds.
The probe routes test events to the field, cancels `ほ`, and commits `いの`.
The keyboard hook ignores [injected input](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-kbdllhookstruct).
Physical key capture still needs a [hardware test](verify-without-desktop-input.md#keep-desktop-trials-separate).

Use a disposable document when checking another editor.
If the input control exposes no text to UI Automation, verify the saved file before judging the result.
In Visual Studio Code, check that the focused field belongs to the document editor before typing.
The chat input can expose the same control type.

With Studio closed, test shortcut contention and recovery after the interface stops responding.
Review any runtime-specific lockfile changes from the launch before restoring the solution.
Rebuild without the desktop tests before running the background checks.

```powershell
mise x -- dotnet restore KeyLayout.slnx --force -p:RestoreLockedMode=false
mise x -- dotnet test tests/KeyLayout.Tests/KeyLayout.Tests.csproj -c Release -p:Platform=x64 -p:EnableDesktopTests=true --no-restore --filter "TestCategory=InteractiveDesktop"
mise x -- dotnet build tests/KeyLayout.Tests/KeyLayout.Tests.csproj -c Release -p:Platform=x64 -p:EnableDesktopTests=false --no-restore
mise x -- just verify
```
