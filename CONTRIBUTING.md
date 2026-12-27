# How to contribute

## Report a problem

[Search existing issues](https://github.com/34dipity/win-key-layout/issues) before opening a report.
Use the [bug report](https://github.com/34dipity/win-key-layout/issues/new?template=bug.yml) for a reproducible problem.
Describe the smallest example that shows the difference between the expected and actual results.

Use fictional text and a disposable document.
Keep settings files, input logs, and local paths out of public reports.
For a possible security issue, use the [private reporting process](SECURITY.md).

## Suggest a keyboard or layout

Use the [layout request](https://github.com/34dipity/win-key-layout/issues/new?template=layout.yml) to name the variant and show one key position or character assignment.
A physical diagram describes where the keys sit.
A character layout describes what they produce.
A correction can affect either one independently.

Check the [catalog sources](docs/catalog-sources.md) for the same layout under another name.
When you contribute data, include its source, revision, and license.
Keep the applicable [third-party notices](src/KeyLayout.Core/Catalog/Notices/) with the data.
The [project license terms](README.md#license) cover contributions to the project.

## Check a change

Follow the [Windows setup guide](docs/README.md#start-from-source).
Keep each pull request focused on one issue.
For a behavior change, add a test that reproduces the problem before you fix it.

Run the same [background checks](docs/verify-without-desktop-input.md) as the Windows build.

```powershell
mise x -- just verify
```

Use the [desktop test guide](docs/verify-desktop-input.md) for changes to focus, shortcuts, or input delivery.
Use a dedicated Windows test desktop.
They can move focus and type into another app.

Describe the change and the checks you ran in the pull request.
Link the issue and explain any remaining limitations.
Review screenshots for personal text before attaching them.

## Publish a release

Merging a pull request doesn't publish a release.
For an approved release, follow the [GitHub procedure for immutable releases](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository).
Create a draft for the tested commit.
Attach the complete set of files and verification results.
Verify the downloads before publishing the draft once.
Use a different version for any correction to a published file.
