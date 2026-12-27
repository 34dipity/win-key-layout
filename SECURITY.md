# Report a security issue

Use [private vulnerability reporting](https://github.com/34dipity/win-key-layout/security/advisories/new) if a problem could expose input or change where keystrokes go.
You can also use the private form for other suspected vulnerabilities.
Keep the details out of public issues and pull requests.

Include the affected commit and Windows version if known.
Describe the expected result, what happened, and the impact.
Use a short example with fictional text.
For a focus change, describe which window had focus before and after the change.

Keep passwords, personal text, and input logs out of reports.
The local settings file `layouts.json` can contain executable paths.
Omit the file and check any attachment for identifying details.

## Stop unexpected input

Press **Ctrl + Alt + F10** or select `停止` in Studio.
Stopping remapping leaves text already entered in place.
Use a disposable document if you need to reproduce a [trial](docs/using-key-layout-studio.md#try-a-layout-in-one-app).
A trial can affect other windows and password fields in the selected app.
