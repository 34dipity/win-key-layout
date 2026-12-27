set windows-shell := ["pwsh", "-NoLogo", "-NoProfile", "-NonInteractive", "-Command"]

default:
    @just --list

restore:
    dotnet restore KeyLayout.slnx --locked-mode

build: restore
    dotnet build KeyLayout.slnx -c Release -p:Platform=x64 --no-restore --nologo "-m:2"

test: build
    dotnet test KeyLayout.slnx -c Release -p:Platform=x64 --no-build --nologo --filter "TestCategory!=InteractiveDesktop"

format-check:
    $files = @(git ls-files --cached --others --exclude-standard -- '*.cs'); if ($LASTEXITCODE -or !$files.Count) { throw 'Missing C# sources.' }; dotnet format whitespace . --folder --include $files --verify-no-changes

secrets:
    gitleaks dir . --redact --no-banner

issue-forms:
    ./tools/Check-IssueForms.ps1

verify: issue-forms test format-check secrets

mutate-input:
    dotnet restore tools/KeyLayout.Mutations/KeyLayout.Mutations.csproj --locked-mode
    dotnet run --project tools/KeyLayout.Mutations -c Release --no-restore --no-launch-profile

run:
    winapp run src/KeyLayoutStudio --arch x64 -c Release --detach
