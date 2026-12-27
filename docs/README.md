# Key Layout Studio on Windows

Practice a different way to type before you change how a key works in another app.
Studio starts with remapping off.
Press **Ctrl + Alt + F10** or select `停止` to stop remapping.

## Start from source

Use Windows 11 version 25H2 or later on x64.
The interface is in Japanese.
The examples below use the labels you see in Studio.

Install Git, PowerShell 7, and [mise](https://mise.jdx.dev/getting-started.html).
To start the app, install the [Windows App Development CLI](https://learn.microsoft.com/en-us/windows/apps/dev-tools/winapp-cli/) and check that PowerShell can find `winapp`.

[Clone the repository](https://docs.github.com/en/repositories/creating-and-managing-repositories/cloning-a-repository) and open PowerShell in the repository root.
Review [mise.toml](../mise.toml) before you trust the tool configuration.
Follow the [installation and usage commands](../README.md#installation).
The build leaves the desktop alone.
The run command registers and opens a development build.

## Try a chord in practice

Open `試し打ち` and choose `新下駄配列の練習` under `キー配列`.
Select the practice area.
Press and release **K**, then press **A** to type `いの`.
To type `ほ`, hold **K** and press **A** less than 60 ms later.

![Studio highlights K and A beside the timing bars for both presses.](images/practice-chord.png)

Select `入力例を再生` to [compare timings](using-key-layout-studio.md#try-a-chord).

The sample presses start 80 ms apart and overlap for 20 ms.
A 60 ms window treats them as separate presses.
A 100 ms window combines them.

## Match a layout to your keyboard

Choose key positions under `物理配列` and character assignments under `キー配列`.
For example, search for `Corne` to preview a split keyboard without changing the character layout.
Check the missing positions under the diagram before you try a compact keyboard.

![A Corne preview shows two groups of staggered columns and angled thumb keys.](images/corne-preview.png)

The [catalog](catalog-sources.md) describes 173 physical diagrams and 1,003 character layouts.
Use the [practice and editing guide](using-key-layout-studio.md) to compare assignments, edit a copy, or import a keyboard.
The guide also describes which DvorakJ files Studio can read.

## Try a layout outside Studio

Start with a disposable document.
A [trial](using-key-layout-studio.md#try-a-layout-in-one-app) can affect other windows and password fields in the selected app.
Keep sensitive text out of the trial.
Stopping leaves the text you typed in place.

## Check a change or report a problem

Run the [background checks](verify-without-desktop-input.md) before any [desktop tests](verify-desktop-input.md).
The desktop tests can move focus and send keystrokes.

Read the [contribution guide](../CONTRIBUTING.md) to report a bug or suggest a keyboard.
[Report a security issue privately](../SECURITY.md).
